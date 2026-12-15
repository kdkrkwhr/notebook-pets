"""Local, in-memory document comparisons. The service never needs a file path."""
from decimal import localcontext
from difflib import SequenceMatcher
import re

from buddy_work import local
from office_preview import LIMIT, MAX_BYTES, number, preview


def delta(old, new):
    change = new-old
    percent = f' ({change/abs(old):+.2%})' if old else ''
    return f'{old:,} → {new:,}  ({change:+,})' + percent


def align(baseline, other):
    header = baseline[0]
    names = other[0]
    if (not header or not all(header) or len(set(header)) != len(header)
            or len(names) != len(header) or set(names) != set(header)
            or any(len(row) != len(header) for row in baseline + other)):
        return None
    indices = [names.index(field) for field in header]
    return [[row[i] for i in indices] for row in other]


def differences(a, b, label):
    """Use only unique keys. Raw totals require a complete numeric column on both sides."""
    header = a[0]
    old, new = a[1:], b[1:]
    if old and new:
        for i, name in enumerate(header):
            if i == 0 and len(header) > 1:
                continue
            values = [number(row[i]) for row in old+new]
            if None not in values:
                yield name + local(' 단순 합계  ', ' raw total  ') + delta(sum(values[:len(old)]),sum(values[len(old):]))
    left, right = ({row[0]:row for row in rows} for rows in (old,new))
    if '' in left or '' in right or len(left)!=len(old) or len(right)!=len(new):
        yield local('첫 열에 중복 또는 빈 값이 있어 행을 연결하지 않고 줄별로 표시해요.',
                    'Duplicate or empty row keys. Showing line changes instead.')
        yield from changed_lines([' | '.join(r) for r in old],[' | '.join(r) for r in new],label,2)
        return
    if left == right:
        yield local('변경 없음', 'No changes')
        return
    yield local('행 기준  ', 'Row key  ') + header[0]
    for key, row in left.items():
        if key not in right:
            yield '− A  ' + ' | '.join(row)
            continue
        for name, x, y in zip(header, row, right[key]):
            if x != y:
                before, after = number(x), number(y)
                value = delta(before, after) if None not in (before,after) and before != after else f'{x} → {y}'
                yield f'{key} · {name}  {value}'
    for key, row in right.items():
        if key not in left:
            yield f'+ {label}  ' + ' | '.join(row)


def changed_lines(a, b, label, start=1):
    if a == b:
        yield local('변경 없음', 'No changes')
        return
    for op, i, j, k, end in SequenceMatcher(None, a, b).get_opcodes():
        if op == 'equal':
            continue
        for pos in range(i,j):
            yield f'− A {pos+start}  {a[pos]}'
        for pos in range(k,end):
            yield f'+ {label} {pos+start}  {b[pos]}'


def sheet_pairs(first, following):
    if len(first) == len(following) == 1:
        yield first[0], following[0]
        return
    left, right = dict(first), dict(following)
    for name in dict.fromkeys([*left,*right]):
        yield (name,left.get(name)), (name,right.get(name))


def report(docs):
    base = docs[0]
    for other in docs[1:]:
        mark = other['label']
        yield f'A → {mark}'
        if not base['tables'] or not other['tables']:
            yield from changed_lines(base['text'].splitlines(), other['text'].splitlines(), mark)
        else:
            for (source,a),(target,b) in sheet_pairs(base['tables'],other['tables']):
                if source or target:
                    yield '[' + (source if source==target else f'{source or "A"} → {target or mark}') + ']'
                aligned = align(a,b) if a and b else None
                if aligned:
                    yield from differences(a,aligned,mark)
                else:
                    yield local('시트나 열 구성이 달라 줄별로 표시해요.', 'Different sheets or columns. Comparing lines.')
                    yield from changed_lines([' | '.join(r) for r in a or []],[' | '.join(r) for r in b or []],mark)
        yield ''


def safe_cell(value):
    # The tab-separated output is intended for spreadsheet paste, never formula execution.
    value = re.sub(r'[\x00-\x1f\x7f\u0085\u2028\u2029]', ' ', value).strip()
    return "'" + value if value.startswith(('=', '+', '-', '@', '＝', '＋', '－', '＠')) and number(value) is None else value


def combined(docs):
    if all(len(d['tables'])==1 for d in docs):
        first = docs[0]['tables'][0][1]
        tables = [align(first,d['tables'][0][1]) for d in docs]
        if all(tables):
            yield '\t'.join([local('출처','Source'), *map(safe_cell,first[0])])
            for doc, rows in zip(docs,tables):
                for row in rows[1:]:
                    yield '\t'.join([doc['label'], *map(safe_cell,row)])
            return
    for doc in docs:
        yield '[' + doc['label'] + ']'
        yield doc['text']
        yield ''


def bounded(lines):
    result = '\n'.join(lines).strip('\n')
    if len(result) <= LIMIT:
        return result, False
    notice = local('\n… 이후 생략', '\n… remaining content omitted')
    return result[:LIMIT-len(notice)] + notice, True


def compare(req):
    files = req.get('officeFiles')
    if not isinstance(files,list) or not 2 <= len(files) <= 5:
        raise ValueError(local('비교할 파일 2~5개를 선택해 주세요.', 'Select 2–5 files to compare.'))
    total, docs = 0, []
    with localcontext() as context:
        context.prec = 40
        for label, item in zip('ABCDE', files):
            tables = []
            try:
                data = preview(item, tables)
            except ValueError as exc:
                raise ValueError(f'{label} · {exc}') from None
            encoded = item['fileData']
            total += len(encoded)//4*3 - encoded.count('=')
            if total > 2*MAX_BYTES:
                raise ValueError(local('파일 합계는 16MB까지예요.', 'Use at most 16 MB in total.'))
            partial = data['officeTruncated']
            docs.append(dict(label=label,text=data['officeText'],tables=[] if partial else tables,partial=partial))
        partial = any(d['partial'] for d in docs)
        lines = list(report(docs))
        if partial:
            lines.insert(0,local('일부만 읽은 자료가 있어요. 원본을 확인해 주세요.',
                                 'Some files are excerpts. Check the originals.'))
        changes, cut = bounded(lines)
        merged, clipped = bounded(combined(docs))
        return dict(ok=True, officeText=changes, officeCombined=merged, officeTruncated=partial or cut or clipped)
