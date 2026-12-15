"""Local suggestions from meeting notes. Preview never saves the source or calls AI."""
from datetime import date, timedelta
import re

from buddy_work import local, valid_text

MAX_TASKS = 40
_MARKER = re.compile(r'^(?:[-*+•▪◦]\s*|\d+[.)]\s+|[①-⑳]\s*)')
_OPEN = re.compile(r'^(?:\[\s*\]|☐|□)\s*')
_CLOSED = re.compile(r'^(?:\[[xX✓]\]|☑|✅|완료(?:\s|[:：])|done[:：\s])',re.I)
_TAG = re.compile(
    r'^(?:(?P<reply>회신\s*(?:대기|확인)|답변\s*대기|waiting(?:\s+for)?|awaiting(?:\s+reply)?)|'
    r'(?P<task>할\s*일|해야\s*할\s*일|후속\s*(?:작업|조치|업무)|실행\s*항목|액션\s*아이템|'
    r'to[- ]?dos?|action\s*items?|next\s*steps?|tasks?|follow[- ]?ups?))'
    r'(?:\s*[:：\-–]\s*|\s*$|\s+(?=\S))',re.I)
_END = re.compile(r'^(?:회의록|참석자|회의\s*내용|결정\s*사항|안건|메모|기타|회의\s*일시|일시|'
                  r'decisions?|notes?|agenda|attendees?|minutes|summary|date)(?:\s*[:：]|\s*$)',re.I)
_ACTION = re.compile(r'(?:확인|전달|준비|제출|작성|발송|공유|수정|검토|요청|진행|정리|연락|예약|회신|배포|'
                     r'협의|조사|등록|보고|업데이트)(?:하기|할\s*것|할\s*예정|해주세요|해\s*주세요|한다)?[.!]?$|'
                     r'^(?:send|prepare|share|submit|review|schedule|draft|update|follow up|confirm|check|contact|'
                     r'finalize|create|deliver|complete|call|email|book|publish|assign)\s+',re.I)
_DATES = re.compile(
    r'(?<![\d./-])(?:'
    r'(?P<ymd>\d{4}(?:[-./]\d{1,2}[-./]\d{1,2}|년\s*\d{1,2}월\s*\d{1,2}일))|'
    r'(?P<md>\d{1,2}월\s*\d{1,2}일)|'
    r'(?P<relative>오늘|내일|모레|\btoday\b|\btomorrow\b)|'
    r'(?P<week>이번|다음)\s*주\s*(?P<weekday>[월화수목금토일])요일|'
    r'(?P<english>this|next)\s+(?P<dow>monday|tuesday|wednesday|thursday|friday|saturday|sunday)\b'
    r')(?!\d)',re.I)
_DUE = re.compile(r'(?:\b(?:due(?:\s+by)?|by|deadline)|마감(?:일)?|기한|까지)\s*[:：]?\s*$',re.I)


def _resolve(hit, now):
    if hit['ymd']:
        return date(*map(int,re.findall(r'\d+',hit['ymd'])))
    if hit['md']:
        return date(now.year,*map(int,re.findall(r'\d+',hit['md'])))
    if hit['relative']:
        return now + timedelta(days={'오늘':0,'내일':1,'모레':2,'today':0,'tomorrow':1}[hit['relative'].lower()])
    offset = 7 if (hit['week'] or hit['english']).lower() in ('다음','next') else 0
    day = ('월화수목금토일'.index(hit['weekday']) if hit['weekday'] else
           ('mon','tue','wed','thu','fri','sat','sun').index(hit['dow'].lower()[:3]))
    return now + timedelta(days=offset + day - now.weekday())


def _deadline(line, now):
    hits=list(_DATES.finditer(line))
    if len(hits)!=1:
        return line,''
    hit=hits[0]
    try:
        due=_resolve(hit,now).isoformat()
    except (ValueError,OverflowError):
        return line,''
    before=_DUE.sub('',line[:hit.start()]).rstrip()
    after=re.sub(r'^\s*(?:까지|마감|기한)?\s*','',line[hit.end():])
    if before.endswith(('(','[')) and after.startswith((')',']')):
        before,after=before[:-1],after[1:]
    title=' '.join((before.rstrip(' ·,;|–-'),after.lstrip(' ·,;|–-:：'))).strip()
    return title,due


def key(task):
    return (' '.join(task['title'].split()).casefold(),task['due'],task['state'])


def active_keys(db,draft):
    rows=db.execute("""SELECT title,due,state FROM office_entries e WHERE draft_id=?
        AND state IN ('todo','waiting') AND NOT EXISTS (
            SELECT 1 FROM office_entries newer WHERE newer.draft_id=e.draft_id
            AND newer.entry=e.entry AND newer.revision>e.revision)""",(draft,))
    return {key(row) for row in rows}


def suggest(db,draft,source,now):
    if not valid_text(source,16000):
        raise ValueError(local('회의록을 16,000자 이내로 입력해 주세요.', 'Use up to 16,000 characters of notes.'))
    active=active_keys(db,draft)
    items,seen,section=[],set(),None
    for raw in source.splitlines():
        raw=raw.strip()
        line=' '.join(raw.replace('**','').replace(chr(96),'').split()).lstrip('# ').strip('| ')
        if not line or _END.match(line):
            section=None
            continue
        line=_MARKER.sub('',line)
        if _CLOSED.match(line):
            continue
        checked=bool(_OPEN.match(line))
        line=_OPEN.sub('',line)
        tag=_TAG.match(line)
        kind=section or 'todo'
        if tag:
            kind='waiting' if tag['reply'] else 'todo'
            line=line[tag.end():].strip()
            if not line:
                section=kind
                continue
        elif raw.startswith('#') or line.endswith((':','：')):
            section=None
            continue
        if re.search(r'(?:완료|취소|철회|보류|cancelled|canceled|completed|done)[.!]?\s*$',line,re.I):
            continue
        title,due=_deadline(line,now)
        if not (tag or checked or section or _ACTION.search(title) or
                (due and (re.search(r'까지|\b(?:due|by)\b|기한|마감',line,re.I) or _MARKER.match(raw)))):
            continue
        if not title:
            continue
        item=dict(title=title[:180],due=due,state=kind)
        identity=key(item)
        if identity in seen:
            continue
        if len(items)==MAX_TASKS:
            return dict(ok=True,officeCandidates=items,officeTruncated=True)
        seen.add(identity)
        items.append(dict(item,original=raw,duplicate=identity in active,shortened=len(title)>180))
    return dict(ok=True,officeCandidates=items,officeTruncated=False)
