"""Notebook-scoped schedules. Each checklist line points to its latest ordinary journal task."""
import calendar
from datetime import date, timedelta
import json
from uuid import uuid4

from buddy_work import check_id, local, valid_text

RULES = ('once', 'daily', 'weekdays', 'weekly', 'monthly', 'monthEnd')


def ensure(db):
    db.execute("""CREATE TABLE IF NOT EXISTS office_lists(
        draft_id TEXT NOT NULL REFERENCES drawings(id) ON DELETE CASCADE,
        list_id TEXT NOT NULL, revision INTEGER NOT NULL, title TEXT NOT NULL,
        rule TEXT NOT NULL, anchor TEXT NOT NULL, next_at TEXT NOT NULL,
        paused INTEGER NOT NULL, items TEXT NOT NULL, PRIMARY KEY(draft_id,list_id))""")


def occurrence(rule, anchor, start):
    """First scheduled date on or after start. Never drift after a short month."""
    first = date.fromisoformat(anchor)
    day = max(first, start)
    if rule == 'weekly':
        return day + timedelta(days=(first.weekday() - day.weekday()) % 7)
    if rule == 'weekdays' and day.weekday() >= 5:
        return day + timedelta(days=7-day.weekday())
    if rule in ('monthly', 'monthEnd'):
        while True:
            last = calendar.monthrange(day.year, day.month)[1]
            due = day.replace(day=last if rule == 'monthEnd' else min(last, first.day))
            if due >= day:
                return due
            day = day.replace(day=last) + timedelta(days=1)
    return day


def latest(db, draft, item):
    if not item.get('entry'):
        return None
    return db.execute("""SELECT entry AS itemId,revision,state,title,details,due,day
        FROM office_entries WHERE draft_id=? AND entry=? ORDER BY revision DESC LIMIT 1""",
        (draft, item['entry'])).fetchone()


def issue(db, draft, title, item, now, due):
    row = latest(db, draft, item)
    if row and (row['state'] in ('todo','waiting') or item['issued'] >= now):
        return
    item.update(entry=uuid4().hex, issued=now, due=due)
    db.execute('INSERT INTO office_entries VALUES(?,?,?,?,?,?,?,?,?)',
               (draft, item['entry'], 1, now, now, 'todo', f"[{title}] {item['text']}", due, ''))


def tick(db, draft, now):
    # Called inside the journal's immediate transaction, including for the daily alert.
    # Preserve one missed deadline without creating a backlog for every missed date.
    day = now.isoformat()
    rows = db.execute("""SELECT * FROM office_lists WHERE draft_id=? AND paused=0
                         AND next_at!='' AND next_at<=?""", (draft, day)).fetchall()
    for row in rows:
        items = json.loads(row['items'])
        for item in items:
            issue(db, draft, row['title'], item, day, row['next_at'])
        upcoming = occurrence(row['rule'], row['anchor'], now + timedelta(days=1))
        db.execute('UPDATE office_lists SET next_at=?,items=? WHERE draft_id=? AND list_id=?',
                   (upcoming.isoformat(), json.dumps(items, ensure_ascii=False), draft, row['list_id']))


def snapshot(db, draft):
    result = []
    for row in db.execute('SELECT * FROM office_lists WHERE draft_id=? ORDER BY rowid DESC', (draft,)):
        items = []
        for link in json.loads(row['items']):
            entry = latest(db, draft, link)
            item = dict(entry) if entry else dict(state='removed' if link.get('entry') else 'pending')
            if item['state'] == 'done':
                item['due'] = link['due']
            items.append(dict(item, text=link['text']))
        result.append(dict(itemId=row['list_id'], revision=row['revision'], title=row['title'],
                           repeatRule=row['rule'], day=row['anchor'], nextAt=row['next_at'],
                           paused=bool(row['paused']), items=items))
    return result


def change(db, req, now, claim):
    draft, action = req['draftId'], req['action']
    key, revision = req.get('itemId') or '', req.get('revision', 0)
    title, body = req.get('message'), req.get('details')
    rule, anchor = req.get('repeatRule'), req.get('day') or ''
    if not claim(db, req, [action, key, revision, title, body, rule, anchor]):
        return
    old = db.execute('SELECT * FROM office_lists WHERE draft_id=? AND list_id=?',
                     (draft, check_id(key))).fetchone() if key else None
    if (type(revision) != int or (old and old['revision'] != revision)
            or (not old and (key or revision or action != 'list-save'))):
        raise ValueError(local('목록을 다시 열어 주세요.', 'Reopen the latest checklist.'))
    if action == 'list-remove':
        db.execute('DELETE FROM office_lists WHERE draft_id=? AND list_id=?', (draft,key))
        return
    if action in ('list-pause','list-resume'):
        if old['rule'] == 'once' or bool(old['paused']) != (action == 'list-resume'):
            raise ValueError(local('반복 설정을 확인해 주세요.', 'Check the schedule.'))
        upcoming = '' if action == 'list-pause' else occurrence(old['rule'],old['anchor'],now).isoformat()
        db.execute('UPDATE office_lists SET revision=?,paused=?,next_at=? WHERE draft_id=? AND list_id=?',
                   (revision+1, action=='list-pause', upcoming, draft, key))
        return
    if action != 'list-save' or rule not in RULES or not valid_text(title,48) or not valid_text(body,4000):
        raise ValueError(local('목록 이름과 할 일을 입력해 주세요.', 'Enter a list name and tasks.'))
    title = ' '.join(title.split())
    names = [' '.join(line.split()) for line in body.splitlines() if line.strip()]
    if not 1 <= len(names) <= 30 or len(set(names)) != len(names) or any(len(n)>128 for n in names):
        raise ValueError(local('중복 없이 최대 30개, 한 줄에 128자까지 입력해 주세요.',
                               'Use up to 30 unique lines, each up to 128 characters.'))
    try:
        if anchor or rule != 'once':
            if date.fromisoformat(anchor).isoformat() != anchor or anchor > '9998-12-31':
                raise ValueError
    except (TypeError, ValueError):
        raise ValueError(local('시작일은 2026-12-31 형식으로 입력해 주세요.', 'Use YYYY-MM-DD for the start date.')) from None
    links = {i['text']:i for i in json.loads(old['items'])} if old else {}
    items = [links.get(name, dict(text=name)) for name in names]
    paused = bool(old and old['paused'] and rule != 'once')
    upcoming = ''
    day = now.isoformat()
    if rule != 'once' and not paused:
        if old and old['rule'] == rule and old['anchor'] == anchor:
            upcoming = old['next_at']
        else:
            upcoming = occurrence(rule,anchor,now).isoformat()
    for item in items:
        if 'entry' not in item and (rule == 'once' or (not paused and old and
                any(i.get('issued') == day for i in links.values()) and anchor <= day)):
            issue(db, draft, title, item, day, anchor if rule == 'once' else day)
    db.execute("""INSERT INTO office_lists VALUES(?,?,?,?,?,?,?,?,?)
        ON CONFLICT(draft_id,list_id) DO UPDATE SET revision=excluded.revision,title=excluded.title,
        rule=excluded.rule,anchor=excluded.anchor,next_at=excluded.next_at,paused=excluded.paused,items=excluded.items""",
        (draft,key or uuid4().hex,revision+1,title,rule,anchor,upcoming,paused,json.dumps(items, ensure_ascii=False)))
