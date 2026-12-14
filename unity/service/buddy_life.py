"""A small, revisioned life book inside the active companion's existing SQLite transaction."""
from io import BytesIO
import base64
import hashlib
import json
import re

from PIL import Image
import atelier_life as life
import village_affinity
from buddy_locale import language

FAILURES = {
    "step": ("이미 찾았거나 순서가 바뀌었어. 다시 확인해 줘.", "The trail changed. Check the next step."),
    "festival": ("오늘의 초대장과 할 일을 확인해 줘.", "Check today’s invitation and errand."),
    "crop": ("텃밭을 다시 살펴보자.", "Let’s check on our garden again."),
    "photo": ("일기 사진을 담지 못했어. 글은 그대로 있어.", "The snapshot was not saved. Your writing is safe."),
    "day": ("오늘 날짜를 다시 확인했어.", "The day changed. Take a look at today’s page."),
    "stale": ("일상 수첩의 최신 기록을 펼쳤어. 다시 눌러 줘.", "I opened the latest page. Try that action again."),
    "version": ("새 버전의 일상 수첩이야.", "This journal needs a newer version."),
}


def thumbnail(data):
    """Decode only a bounded JPEG and strip metadata before saving it in a notebook."""
    if not isinstance(data, str) or not 0 < len(data) <= 45000:
        return ""
    try:
        with Image.open(BytesIO(base64.b64decode(data, validate=True)), formats=("JPEG",)) as img:
            if img.size != (320, 180):
                return ""
            output = BytesIO()
            img.convert("RGB").save(output, "JPEG", quality=78)
        encoded = base64.b64encode(output.getvalue()).decode("ascii")
        return encoded if len(encoded) <= 45000 else ""
    except (OSError, ValueError, Image.DecompressionBombError):
        return ""


def snapshot(core, context):
    return dict(life.view(core, context.now, language()), residents=village_affinity.residents_view(core, language()))


def interact(db, req, current_core, context):
    action = req.get("action")
    if action not in ("status", "page", "read", "gaze", "find", "festival",
                      "sow", "water", "harvest", "photo"):
        raise ValueError("Unknown life journal action")
    writing = action not in ("status", "page")
    db.execute("BEGIN IMMEDIATE" if writing else "BEGIN")
    core = current_core()
    book = life.state(core)
    result = dict(ok=True, accepted=True, awardedCoins=0, line="")
    if action == "page":
        row = life.page(book, req.get("day"))
        result["image"] = thumbnail(row.get("photo")) if row else ""
    if writing:
        rid = req.get("requestId")
        if not isinstance(rid, str) or not re.fullmatch(r"[A-Za-z0-9:_-]{1,100}", rid):
            raise ValueError("Invalid journal request ID")
        args = [req.get(k) for k in ("action", "day", "revision", "themeId", "step", "cropId", "image", "automatic")]
        signature = hashlib.sha256(json.dumps(args, ensure_ascii=True).encode("ascii")).hexdigest()
        prior = next((key for name, key in book["receipts"] if name == rid), None)
        if prior and signature != prior:
            raise ValueError("Journal request ID already used for another action")
        if not prior:
            try:
                if req.get("day") != life.date_key(context.now):
                    raise life.Invalid("day")
                if type(req.get("revision")) is not int or req["revision"] != book["revision"]:
                    raise life.Invalid("stale")
                if action == "photo" and req.get("automatic") and (life.page(book, req["day"]) or {}).get("photo"):
                    raise life.Invalid("photo")
                coins = life.perform(core, context.now, action, theme=req.get("themeId"), step=req.get("step"),
                                     crop=req.get("cropId"), photo=thumbnail(req.get("image")) if action == "photo" else "")
            except life.Invalid as exc:
                result.update(accepted=False, line=FAILURES[str(exc)][language() == "en"])
            else:
                receipts = core["atelierLife"]["receipts"]
                receipts.append([rid, signature])
                del receipts[:-32]
                db.execute("UPDATE companion SET core=? WHERE slot=1",
                           (json.dumps(core, ensure_ascii=False, allow_nan=False),))
                result["awardedCoins"] = coins
    result["life"] = snapshot(core, context)
    db.commit()
    return result
