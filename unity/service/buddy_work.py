"""Durable task results, player ratings and Mayor Oliver's tips for one notebook."""
import json
import re
from time import monotonic

import buddy_adventure
import buddy_care
import buddy_collection
import buddy_housing
from buddy_locale import feedback, language
from vision_cli import CliUnavailable
import work_rewards
import atelier_life
import village_affinity as village
from functools import lru_cache
from pathlib import Path
import sys


@lru_cache(maxsize=1)
def commissions():
    root = Path(sys._MEIPASS) if getattr(sys, 'frozen', False) else Path(__file__).resolve().parents[2]
    return json.loads((root / 'data/offline_work.json').read_text('utf-8'))



class UnconfirmedWork(ValueError):
    """A model request started but has no confirmed result in the notebook."""


def local(ko, en):
    return en if language() == 'en' else ko


def check_id(value):
    if not isinstance(value, str) or not re.fullmatch(r'[A-Za-z0-9:_-]{1,100}', value):
        raise ValueError(local('작업 요청 번호를 확인해 주세요.', 'Check the work request ID.'))
    return value


def valid_text(value, limit):
    return (isinstance(value, str) and 0 < len(value) <= limit and bool(value.strip())
            and all(c in '\n\r\t' or ord(c) >= 32 and ord(c) != 127 and not 0xD800 <= ord(c) <= 0xDFFF for c in value))


def prompt(message, mode):
    instructions = ('Produce a concise, immediately usable answer.' if mode == 'quick' else
                    'Work through the request carefully. Deliver a well-developed answer and check it for completeness.')
    output_language = 'English' if language() == 'en' else 'Korean'
    return (f'Complete the user’s writing, summarizing, translation or planning task. Use {output_language} '
            f'unless the task requests a different output language. {instructions} '
            'Work only with the supplied text. Return just the finished text, within 6000 characters. '
            'You cannot perform external actions, use tools, open files or change game state.\n'
            + json.dumps({'task': message}, ensure_ascii=False))


def ensure_table(db):
    db.execute("""CREATE TABLE IF NOT EXISTS buddy_work (
        draft_id TEXT NOT NULL REFERENCES drawings(id) ON DELETE CASCADE, work_id TEXT NOT NULL,
        mode TEXT NOT NULL, message TEXT NOT NULL, language TEXT NOT NULL, result TEXT,
        elapsed_seconds INTEGER NOT NULL DEFAULT 0, rating TEXT, reward_coins INTEGER NOT NULL DEFAULT 0,
        reward_xp INTEGER NOT NULL DEFAULT 0, rate_id TEXT, tip_id TEXT,
        PRIMARY KEY(draft_id, work_id), UNIQUE(draft_id, rate_id), UNIQUE(draft_id, tip_id))""")
    existing = {r[1] for r in db.execute('PRAGMA table_info(buddy_work)')}
    for column in ('job_id', 'feedback'):
        if column not in existing:
            db.execute(f"ALTER TABLE buddy_work ADD COLUMN {column} TEXT NOT NULL DEFAULT ''")
    db.execute("""CREATE TABLE IF NOT EXISTS buddy_work_refusals (
        draft_id TEXT NOT NULL REFERENCES drawings(id) ON DELETE CASCADE,
        request_id TEXT NOT NULL, arguments TEXT NOT NULL, reason TEXT NOT NULL,
        PRIMARY KEY(draft_id, request_id))""")


def latest(db, draft_id):
    return db.execute('SELECT * FROM buddy_work WHERE draft_id=? ORDER BY rowid DESC LIMIT 1', (draft_id,)).fetchone()


def view(db, draft_id, status, row=None):
    result = dict(workId='', jobId='', feedback='', mode='', message='', result='', state='none', rating='', elapsedSeconds=0,
                  rewardCoins=0, rewardXp=0, tipWorkId='', tipCount=0, tipCoins=0, coins=status['dungeons']['coins'],
                  level=status['level'], xp=status['xp'], xpNext=status['xp_next'])
    result['commissions'] = [dict(id=k, title=v[language()][0], brief=v[language()][1]) for k,v in commissions().items()]
    if not db.execute("SELECT 1 FROM sqlite_master WHERE type='table' AND name='buddy_work'").fetchone():
        return result
    row = row or latest(db, draft_id)
    if row:
        result.update(jobId=row['job_id'] if 'job_id' in row.keys() else '', feedback=row['feedback'] if 'feedback' in row.keys() else '', workId=row['work_id'], mode=row['mode'], message=row['message'], result=row['result'] or '',
                      state='rated' if row['rating'] else 'ready' if row['result'] else 'unconfirmed',
                      rating=row['rating'] or '', elapsedSeconds=row['elapsed_seconds'],
                      rewardCoins=row['reward_coins'], rewardXp=row['reward_xp'])
    tips = db.execute("""SELECT work_id, count(*) OVER() AS remaining FROM buddy_work
        WHERE draft_id=? AND rating='positive' AND tip_id IS NULL ORDER BY rowid LIMIT 1""", (draft_id,)).fetchone()
    if tips:
        result.update(tipWorkId=tips['work_id'], tipCount=tips['remaining'], tipCoins=work_rewards.TIP_COINS)
    return result


def reply(db, draft_id, core, context, *, row=None, accepted=True, line='', awarded_coins=0, awarded_xp=0):
    status = buddy_adventure.saved_status(core, context)
    return dict(ok=True, error='', accepted=accepted, line=line, awardedNow=awarded_coins > 0,
                awardedCoins=awarded_coins, awardedXp=awarded_xp, work=view(db, draft_id, status, row),
                care=buddy_care.view(db, core, draft_id, context, status), housing=buddy_housing.view(core),
                adventure=buddy_adventure.view(core, context, status, buddy_collection.recipe_for(db, draft_id)))


REFUSALS = {
    'awaiting_rating': ('완료된 작업을 먼저 평가해 주세요.', 'Rate the finished task before starting another.'),
    'no_result': ('평가할 수 있는 작업 결과가 없어요.', 'This task has no result available to rate.'),
    'no_tip': ('이 작업에 받을 수 있는 팁이 없어요.', 'There is no tip to collect for this task.'),
}


def arguments(req):
    if req['action'] == 'run':
        fields = [req.get('mode'), req.get('message')]
    elif req['action'] == 'rate':
        fields = [req.get('workId'), req.get('rating')]
    else:
        fields = [req.get('workId')]
    if req['action'] == 'run' and req.get('jobId'):
        fields.append(req['jobId'])
    if req['action'] == 'rate' and req.get('feedback'):
        fields.append(req['feedback'])
    return json.dumps([req['action'], *fields], ensure_ascii=False)


def refuse(db, req, core, context, reason):
    # A delayed retry of a refused dispatch or tip must not become a new AI call or a later payout.
    db.execute('INSERT INTO buddy_work_refusals VALUES(?,?,?,?)',
               (req['draftId'], req['requestId'], arguments(req), reason))
    return reply(db, req['draftId'], core, context, accepted=False, line=local(*REFUSALS[reason]))


def run(db, req, current_core, settings, perform, core, context, previous):
    draft_id, work_id = req['draftId'], req['requestId']
    message, mode = req.get('message'), req.get('mode')
    job_id = req.get('jobId') or ''
    job = commissions().get(job_id) if isinstance(job_id, str) else None
    if job_id and not job:
        raise ValueError(local('마을 의뢰를 다시 골라 주세요.', 'Choose a village commission.'))
    if job:
        mode = 'quick'
        message = job[previous['language'] if previous else language()][1]
    if not valid_text(message, 4000) or mode not in ('quick', 'thorough'):
        raise ValueError(local('실행 방식을 고르고 작업 내용을 1~4000자로 입력해 주세요.',
                               'Choose a mode and enter a task between 1 and 4000 characters.'))
    message = message.strip()
    if previous:
        if previous['job_id'] != job_id or (previous['work_id'], previous['message'], previous['mode']) != (work_id, message, mode):
            raise ValueError(local('이미 다른 내용으로 사용한 요청 번호예요.', 'This request ID was used for a different action.'))
        if previous['result'] is None:
            raise UnconfirmedWork(local('이미 시작한 작업에 저장된 결과가 없어요. 새 작업으로 다시 요청할 수 있어요.',
                                        'This task started but has no saved result. You can explicitly start a new task.'))
        return reply(db, draft_id, core, context, row=previous)
    prior = latest(db, draft_id)
    if prior and prior['result'] and not prior['rating']:
        return refuse(db, req, core, context, 'awaiting_rating')
    if job:
        db.execute('''INSERT INTO buddy_work(draft_id,work_id,mode,message,language,result,job_id)
                      VALUES(?,?,?,?,?,?,?)''', (draft_id, work_id, mode, message, language(), job[language()][2], job_id))
        return reply(db, draft_id, core, context)
    profiles = settings()
    if profiles['mode'] == 'basic':
        raise ValueError(local('자유 입력 업무는 설정에서 AI를 연결한 뒤 시작할 수 있어요.',
                               'Connect an AI in Settings to start a free-text task.'))
    provider = profiles['active']
    profile = profiles[provider]
    db.execute('INSERT INTO buddy_work(draft_id, work_id, mode, message, language) VALUES(?,?,?,?,?)',
               (draft_id, work_id, mode, message, language()))
    # Commit admission before starting the CLI. No SQLite lock is held while the model works.
    db.commit()
    started = monotonic()
    try:
        answer = perform(provider, prompt(message, mode), profile['path'], profile['model'], mode)
        elapsed = max(0, int(monotonic() - started))
        if not valid_text(answer, 8000):
            raise ValueError(local('작업 결과가 비어 있거나 너무 길어요.', 'The work result is empty or too long.'))
    except CliUnavailable:
        # Command discovery and sign-in checks failed before any model process started.
        db.execute('DELETE FROM buddy_work WHERE draft_id=? AND work_id=? AND result IS NULL', (draft_id, work_id))
        raise
    except (OSError, ValueError) as exc:
        raise UnconfirmedWork(feedback(str(exc))) from exc
    db.execute('BEGIN IMMEDIATE')
    core = current_core()  # Includes any care or purchases while working; also rejects a reset or rebirth.
    db.execute('UPDATE buddy_work SET result=?,elapsed_seconds=? WHERE draft_id=? AND work_id=?',
               (answer.strip(), elapsed, draft_id, work_id))
    return reply(db, draft_id, core, context)


def settle(db, req, core, context, previous):
    draft_id, action, receipt = req['draftId'], req['action'], req['requestId']
    work_id = check_id(req.get('workId'))
    rating = req.get('rating')
    if action == 'rate' and rating not in ('positive', 'negative'):
        raise ValueError(local('작업 결과에 대한 평가를 골라 주세요.', 'Choose a rating for the work result.'))
    focus = req.get('feedback') or ''
    if action == 'rate' and focus and focus not in village.TRAITS:
        raise ValueError(local('피드백 항목을 골라 주세요.', 'Choose a feedback category.'))
    key = (draft_id, work_id)
    if previous:
        match = (previous['rate_id'] == receipt and previous['rating'] == rating and previous['feedback'] == focus
                 if action == 'rate' else previous['tip_id'] == receipt)
        if work_id != previous['work_id'] or not match:
            raise ValueError(local('이미 다른 내용으로 사용한 요청 번호예요.', 'This request ID was used for a different action.'))
        return reply(db, draft_id, core, context)
    row = db.execute('SELECT * FROM buddy_work WHERE draft_id=? AND work_id=?', key).fetchone()
    if action == 'rate':
        eligible = row and row['result'] and not row['rating']
    else:
        eligible = row and row['rating'] == 'positive' and not row['tip_id']
    if not eligible:
        return refuse(db, req, core, context, 'no_result' if action == 'rate' else 'no_tip')
    tip = action == 'tip'
    core, coins, xp = work_rewards.grant(core, context, mode=row['mode'], elapsed=row['elapsed_seconds'],
                                         rating=row['rating'] if tip else rating, tip=tip)
    if not tip:
        trait = focus or commissions().get(row['job_id'], {}).get('trait', 'insight')
        village.record_rating(core, trait, rating)
        atelier_life.record(core, context.now, 'work')
    db.execute('UPDATE companion SET core=? WHERE slot=1', (json.dumps(core, ensure_ascii=False, allow_nan=False),))
    if tip:
        db.execute('UPDATE buddy_work SET tip_id=? WHERE draft_id=? AND work_id=?', (receipt, *key))
    else:
        db.execute('UPDATE buddy_work SET rating=?, reward_coins=?, reward_xp=?, rate_id=?, feedback=? WHERE draft_id=? AND work_id=?',
                   (rating, coins, xp, receipt, focus, *key))
    return reply(db, draft_id, core, context, awarded_coins=coins, awarded_xp=xp)


def interact(db, req, current_core, context, settings, perform):
    action = req.get('action')
    if action not in ('status', 'run', 'rate', 'tip'):
        raise ValueError(local('지원하지 않는 작업 요청이에요.', 'Unknown work action.'))
    db.execute('BEGIN' if action == 'status' else 'BEGIN IMMEDIATE')
    core = current_core()
    draft_id = req['draftId']
    if action == 'status':
        return reply(db, draft_id, core, context)
    receipt = check_id(req.get('requestId'))
    ensure_table(db)
    declined = db.execute('SELECT arguments,reason FROM buddy_work_refusals WHERE draft_id=? AND request_id=?',
                          (draft_id, receipt)).fetchone()
    if declined:
        if declined['arguments'] != arguments(req):
            raise ValueError(local('이미 다른 내용으로 사용한 요청 번호예요.', 'This request ID was used for a different action.'))
        return reply(db, draft_id, core, context, accepted=False, line=local(*REFUSALS[declined['reason']]))
    previous = db.execute('''SELECT * FROM buddy_work WHERE draft_id=?
        AND (work_id=? OR rate_id=? OR tip_id=?)''', (draft_id, receipt, receipt, receipt)).fetchone()
    if action == 'run':
        result = run(db, req, current_core, settings, perform, core, context, previous)
    else:
        result = settle(db, req, core, context, previous)
    db.commit()
    return result
