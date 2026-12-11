"""A local notebook over engine milestones and explicitly bookmarked chat lines."""
import json
import re

import memories


MAX_QUOTES = 20
MAX_QUOTE_CHARS = 3000
MAX_QUOTE_BYTES = 40000


def has_table(db, name):
    return db.execute("SELECT 1 FROM sqlite_master WHERE name=? AND type='table'", (name,)).fetchone()


def quote(turn_id, speaker, text):
    return dict(turnId=turn_id, speaker=speaker, text=text)


def saved_quotes(db, draft_id):
    if not has_table(db, 'memory_quotes'):
        return []
    rows = db.execute('SELECT turn_id,speaker,text FROM memory_quotes WHERE draft_id=? ORDER BY rowid',
                      (draft_id,))
    return [quote(*row) for row in rows]


def recent_quotes(db, draft_id):
    if not has_table(db, 'buddy_interactions'):
        return []
    rows = db.execute("""SELECT request_id,argument,line FROM buddy_interactions WHERE draft_id=?
        AND op='chat' AND accepted=1 ORDER BY rowid DESC LIMIT 12""", (draft_id,))
    return [quote(turn_id, speaker, text) for turn_id, message, reply in rows
            for speaker, text in [('user', message), ('buddy', reply)]]


def save(db, draft_id, turn_id, speaker, quotes):
    if any(entry['turnId'] == turn_id and entry['speaker'] == speaker for entry in quotes):
        return
    row = None
    if has_table(db, 'buddy_interactions'):
        row = db.execute("""SELECT argument,line FROM buddy_interactions WHERE draft_id=? AND request_id=?
            AND op='chat' AND accepted=1""", (draft_id, turn_id)).fetchone()
    if not row:
        raise ValueError('저장이 끝난 대화에서 문장을 선택해 주세요.')
    text = row['argument'] if speaker == 'user' else row['line']
    if not isinstance(text, str) or not text.strip() or len(text) > MAX_QUOTE_CHARS:
        raise ValueError('원문이 비어 있거나 3,000자를 넘어 저장할 수 없어요.')
    document = [*quotes, quote(turn_id, speaker, text)]
    if len(document) > MAX_QUOTES:
        raise ValueError('대사는 20개까지 보관해요. 먼저 다른 대사의 보관을 해제해 주세요.')
    if len(json.dumps(document, ensure_ascii=False, separators=(',', ':')).encode('utf-8')) > MAX_QUOTE_BYTES:
        raise ValueError('보관한 대사의 용량이 가득 찼어요. 먼저 다른 대사의 보관을 해제해 주세요.')
    db.execute("""CREATE TABLE IF NOT EXISTS memory_quotes (
        draft_id TEXT NOT NULL REFERENCES drawings(id) ON DELETE CASCADE,
        turn_id TEXT NOT NULL, speaker TEXT NOT NULL, text TEXT NOT NULL,
        PRIMARY KEY(draft_id,turn_id,speaker))""")
    db.execute('INSERT INTO memory_quotes VALUES(?,?,?,?)', (draft_id, turn_id, speaker, text))


def interact(db, req, current_core):
    action = req.get('action')
    if action not in ('status', 'save', 'remove'):
        raise ValueError('기억 노트의 동작을 확인해 주세요.')
    db.execute('BEGIN' if action == 'status' else 'BEGIN IMMEDIATE')
    core = current_core()
    draft_id = req['draftId']
    if action != 'status':
        turn_id, speaker = req.get('turnId'), req.get('speaker')
        if not isinstance(turn_id, str) or not re.fullmatch(r'[A-Za-z0-9:_-]{1,100}', turn_id) or speaker not in ('user', 'buddy'):
            raise ValueError('기억할 대사의 화자와 대화 번호를 확인해 주세요.')
        if action == 'save':
            save(db, draft_id, turn_id, speaker, saved_quotes(db, draft_id))
        elif has_table(db, 'memory_quotes'):
            db.execute('DELETE FROM memory_quotes WHERE draft_id=? AND turn_id=? AND speaker=?',
                       (draft_id, turn_id, speaker))
    # Legacy evolution/meeting evidence is projected without writing or dating it.
    memories.validate(core)
    events = [dict(kind=m['kind'], stage=m.get('stage', 0), region=m.get('region', ''),
                   hasDate=m['at'] is not None, at=m['at'] or 0) for m in memories.view(core)]
    state = dict(milestones=events, quotes=saved_quotes(db, draft_id), recent=recent_quotes(db, draft_id))
    db.commit()
    return dict(ok=True, memories=state)
