"""Read one user-selected document from memory, without following external links."""
import base64
import csv
from decimal import Decimal, InvalidOperation
from io import BytesIO, StringIO
from itertools import islice
import re
from zipfile import ZipFile

from buddy_work import local

LIMIT = 16000
MAX_BYTES = 8 * 1024 * 1024


def decode(raw):
    if raw.startswith((b'\xff\xfe', b'\xfe\xff')):
        return raw.decode('utf-16')
    try:
        return raw.decode('utf-8-sig')
    except UnicodeDecodeError:
        return raw.decode('cp949')


def number(value):
    if re.fullmatch(r'[+-]?(?:\d{1,3}(?:,\d{3})+|\d{1,20})(?:\.\d{1,8})?', value):
        try:
            result = Decimal(value.replace(',', ''))
            if len(result.as_tuple().digits) <= 28:
                return result
        except InvalidOperation:
            pass
    return None


def table(rows, capture, name=''):
    # Only summarize complete numeric columns of the displayed sample. Never
    # evaluate formulas, currency conversions or infer missing values.
    data = []
    shortened = False
    for row in islice(rows, 201):
        values = ['' if v is None else str(v).strip().replace('\n',' ') for v in islice(row, 41)]
        if len(data) == 200 or len(values) > 40 or any(len(v)>500 for v in values):
            shortened = True
        if len(data) == 200:
            break
        data.append([v[:500] for v in values[:40]])
    if not data:
        return
    capture['short'] |= shortened
    if capture.get('tables') is not None and not capture['short']:
        capture['tables'].append((name, data))
    yield local(f'표 미리보기 · {len(data)}행', f'Table preview · {len(data)} rows')
    if shortened:
        yield local('일부 행, 열 또는 긴 값이 생략됐어요.', 'Some rows, columns or long values were omitted.')
    if len(data) > 1 and not shortened:
        for i, name in enumerate(data[0]):
            if not name or name.replace('.','').isdigit():
                continue
            column = [row[i] if len(row)>i else '' for row in data[1:]]
            values = [number(value) for value in column]
            if None not in values:
                total = sum(values)
                yield f"{name} " + local('단순 합계', 'raw total') + f" = {total:,}"
    for row in data:
        yield '  |  '.join(row)


def office(raw, ext, capture):
    from defusedxml.ElementTree import fromstring
    with ZipFile(BytesIO(raw)) as z:
        parts = z.infolist()
        if len(parts)>1500 or sum(i.file_size for i in parts)>32*1024*1024 or any(i.flag_bits & 1 for i in parts):
            raise ValueError
        if ext == 'xlsx':
            from openpyxl import load_workbook
            book = load_workbook(BytesIO(raw),read_only=True,data_only=True,keep_links=False)
            try:
                for sheet in book.worksheets:
                    if sheet.sheet_state != 'visible':
                        continue
                    yield '[' + sheet.title + ']'
                    yield from table(sheet.iter_rows(max_col=min(sheet.max_column or 41,41), values_only=True), capture, sheet.title)
            finally:
                book.close()
            return
        names = ['word/document.xml'] if ext == 'docx' else sorted(
            (n for n in z.namelist() if re.fullmatch(r'ppt/slides/slide\d+\.xml',n)),
            key=lambda n:int(re.search(r'\d+',n)[0]))
        for name in names:
            root = fromstring(z.read(name), forbid_dtd=True)
            if ext == 'pptx' and root.get('show') == '0':
                continue
            for para in root.iter():
                if para.tag.endswith('}p'):
                    yield ''.join(t.text or '' for t in para.iter() if t.tag.endswith('}t'))


def lines(raw, ext, capture):
    if ext in ('txt','md'):
        yield decode(raw)
    elif ext == 'csv':
        text = decode(raw)
        separator = max(',;\t', key=lambda c:text.partition('\n')[0].count(c))
        yield from table(csv.reader(StringIO(text),delimiter=separator), capture)
    elif ext in ('xlsx','docx','pptx'):
        yield from office(raw,ext,capture)
    elif ext == 'pdf':
        from pypdf import PdfReader
        reader = PdfReader(BytesIO(raw), strict=True)
        if reader.is_encrypted:
            raise ValueError
        for page in islice(reader.pages,30):
            yield page.extract_text() or ''
        if len(reader.pages)>30:
            capture['short'] = True
            yield local('30쪽 이후 생략', 'Pages after 30 omitted')
    else:
        raise ValueError


def preview(req, tables=None):
    try:
        data = req.get('fileData')
        if not isinstance(data,str) or len(data)>4*((MAX_BYTES+2)//3):
            raise ValueError
        raw = base64.b64decode(data,validate=True)
        if not raw or len(raw)>MAX_BYTES:
            raise ValueError
        output, size = [], 0
        capture = dict(tables=tables, short=False)
        for piece in lines(raw, req.get('extension'), capture):
            piece = re.sub(r'[\x00-\x08\x0b\x0c\x0e-\x1f\x7f\ud800-\udfff]', '', piece).strip()
            if not piece:
                continue
            size += len(piece) + bool(output)
            output.append(piece[:LIMIT])
            if size>LIMIT:
                break
        text = '\n'.join(output)[:LIMIT]
        if not text:
            raise ValueError
        return dict(ok=True,officeText=text,officeTruncated=capture['short'] or size>LIMIT)
    except Exception:
        raise ValueError(local('내용을 읽지 못했어요. 암호나 스캔이 없는 8MB 이하 문서를 선택해 주세요.',
                               'Choose a readable document up to 8 MB, without a password or scanned pages.')) from None
