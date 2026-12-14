"""Optional, per-buddy life journal. No system clock, network, file or random access."""
from datetime import datetime
import math

from domain import KST
import village_affinity


class Invalid(ValueError):
    """A rejected transition; callers localize the short reason code."""


# Display order follows the seven authored notebook covers. Persist identifiers only.
THEMES = {
    "notebook": ("색종이로 작은 배를 접었어.", "I folded a tiny paper boat."),
    "night": ("별똥별 세 개에 소원을 빌었어.", "I wished on three shooting stars."),
    "hellgate": ("따뜻한 불씨를 모아 등불을 밝혔어.", "I lit a lantern with the embers I found."),
    "icekingdom": ("눈사람에게 동그란 단추를 달아 줬어.", "I put round buttons on our snowman."),
    "dreamforest": ("나비를 따라 꽃숲을 한 바퀴 돌았어.", "I followed the butterflies through the flowers."),
    "sunkenpalace": ("조개 속에 숨은 진주를 찾았어.", "I found pearls tucked inside shells."),
    "clockworkcity": ("멈춘 시계에 톱니바퀴를 끼웠어.", "I got the little clock ticking again."),
}
CROPS = ("carrot", "berry", "sunflower")
HOSTS = (("oliver", "read"), ("luna", "pastime"), ("tori", "garden"), ("bram", "gaze"))
NAMES = {"oliver": ("올리버", "Oliver"), "luna": ("루나", "Luna"),
         "tori": ("토리", "Tori"), "bram": ("브람", "Bram")}
LINES = {
    "pet": ("쓰다듬어 준 손이 참 따뜻했어.", "I loved being petted today."),
    "feed": ("같이 먹으니 밥이 더 맛있었어.", "My meal tasted better with you there."),
    "snack": ("간식은 한 입 더 먹고 싶었어.", "I wanted one more bite of my snack."),
    "sleep": ("푹 자고 나니 눈이 번쩍 떠졌어.", "I woke up bright-eyed after a nap."),
    "play": ("같이 뛰어놀다 보니 시간이 훌쩍 갔어.", "Time flew while we played."),
    "chat": ("네 얘기를 들을 수 있어서 좋았어.", "I liked hearing about your day."),
    "walk": ("산책길의 바람 냄새를 기억해 둘래.", "I want to remember the breeze on our walk."),
    "dungeon": ("던전 안에서 내 발소리가 울렸어.", "I heard my footsteps echo in the dungeon."),
    "train": ("오늘도 한 걸음 더 연습했어.", "I practiced another step today."),
    "evolve": ("내 모습이 달라진 날이야!", "Today I grew into a new shape!"),
    "quest": ("오늘 할 일을 해냈어.", "I finished a daily quest."),
    "work": ("내가 한 일을 같이 돌아봤어.", "We looked back at my work together."),
    "buy": ("마을에서 마음에 드는 물건을 골랐어.", "I picked out a new treasure in the village."),
    "decorate": ("우리 집에 새 자리를 만들었어.", "I found a new place for our things."),
    "read": ("서재에서 마음에 드는 구절을 찾았어.", "I found a favorite line in the library."),
    "gaze": ("다락 창에 기대 별을 세었어.", "I counted stars at the attic window."),
    "sow": ("정원 흙에 씨앗을 살짝 덮어 줬어.", "I tucked a seed under the soil."),
    "water": ("새싹에 물을 주니 흙냄새가 났어.", "I could smell the soil as I watered the sprout."),
    "harvest": ("우리가 기른 작물을 거뒀어!", "I picked the crop we grew together!"),
    "festival": ("마을 축제를 도와서 뿌듯했어.", "I helped with the village festival!"),
}
for _who, (_ko, _en) in NAMES.items():
    LINES["visit_" + _who] = (f"마을에서 {_ko}에게 인사했어.", f"I said hello to {_en} in the village.")

MAX_DAYS, PHOTO_DAYS = 28, 7
GROW_SECONDS = 45


def clock(now):
    return datetime.fromtimestamp(now, KST)


def date_key(now):
    return clock(now).date().isoformat()


def state(core):
    book = core.get("atelierLife")
    if book is None:
        return dict(version=1, revision=0, days=[], seals=[], garden={}, receipts=[])
    if not isinstance(book, dict) or book.get("version") != 1:
        raise Invalid("version")
    return book


def page(book, day):
    return next((row for row in book["days"] if row["day"] == day), None)


def writable(core, now):
    book = state(core)
    day = date_key(now)
    days = book["days"]
    if days and days[0]["day"] > day:
        raise Invalid("day")
    if not days or days[0]["day"] != day:
        days.insert(0, dict(day=day, events={}, progress={}))
        del days[MAX_DAYS:]
        for old in days[PHOTO_DAYS:]:
            old.pop("photo", None)
    core["atelierLife"] = book
    return book, days[0]


def record(core, now, event):
    """Called only inside the accepting transaction. Never record names, prompts or raw text."""
    if event not in LINES:
        raise Invalid("event")
    try:
        _, today = writable(core, now)
    except Invalid:
        # A backwards clock or newer journal must not prevent legacy care actions.
        return
    events = today["events"]
    events[event] = min(999, events.get(event, 0) + 1)


def garden_view(book, now):
    row = book["garden"]
    stage = row.get("stage", "empty")
    wait = max(0, math.ceil(row.get("ready", 0) - now))
    if stage == "sprout" and not wait:
        stage = "ripe"
    if stage == "rest" and row.get("last") != date_key(now):
        stage = "empty"
    return dict(stage=stage, crop=row.get("crop", ""), count=row.get("count", 0), waitSeconds=wait)


def festival(today, now):
    host, task = HOSTS[clock(now).date().toordinal() % len(HOSTS)]
    events = today.get("events", {})
    if task == "garden":
        done = any(k in events for k in ("sow", "water", "harvest"))
    elif task == "pastime":
        done = 3 in today.get("progress", {}).values()
    else:
        done = task in events
    return dict(host=host, task=task, taskDone=done,
                visited="visit_" + host in events, claimed="festival" in events)


def diary(row, lang):
    idx = int(lang == "en")
    sentences = [LINES[k][idx] for k in row["events"] if k in LINES]
    sentences.extend(THEMES[k][idx] for k, n in row["progress"].items() if n == 3 and k in THEMES)
    if not sentences:
        sentences.append(("오늘 우리 모습을 한 장 남겼어.", "I kept a picture of us today.")[idx]
                         if row.get("photo") else ("보물을 찾으러 나섰어.", "I set off on a treasure hunt.")[idx])
    return dict(day=row["day"], line=" ".join(sentences), hasPhoto=bool(row.get("photo")),
                count=sum(row["events"].values()) + sum(v == 3 for v in row["progress"].values()))


def view(core, now, lang="ko"):
    book = state(core)
    day = date_key(now)
    today = page(book, day) or {}
    steps = today.get("progress", {})
    t = clock(now)
    return dict(day=day, minute=t.hour * 60 + t.minute, revision=book["revision"], coins=core.get("coins", 0),
                garden=garden_view(book, now), seals=list(book["seals"]), paid=3 in steps.values(),
                progress=[dict(id=k, count=steps.get(k, 0)) for k in THEMES],
                pages=[diary(row, lang) for row in book["days"]], **festival(today, now))


def perform(core, now, action, *, theme="", step=0, crop="", photo=""):
    """Apply one checked transition. Validation always precedes changes to the notebook."""
    current = state(core)
    today = page(current, date_key(now)) or {}
    farm = garden_view(current, now)
    paid = 0
    if action == "find":
        progress = today.get("progress", {})
        if (not isinstance(theme, str) or theme not in THEMES or type(step) is not int
                or not 1 <= step <= 3 or step != progress.get(theme, 0) + 1):
            raise Invalid("step")
        if step == 3 and 3 not in progress.values():
            paid = 5
    elif action == "festival":
        party = festival(today, now)
        if not party["visited"] or not party["taskDone"] or party["claimed"]:
            raise Invalid("festival")
        paid = 8
    elif action == "sow":
        if crop not in CROPS or farm["stage"] != "empty":
            raise Invalid("crop")
    elif action == "water":
        if farm["stage"] != "seed":
            raise Invalid("crop")
    elif action == "harvest":
        if farm["stage"] != "ripe":
            raise Invalid("crop")
        paid = 3
    elif action == "photo":
        if not photo:
            raise Invalid("photo")
    elif action not in ("read", "gaze"):
        raise Invalid("action")

    book, row = writable(core, now)
    garden = book["garden"]
    if action == "find":
        row["progress"][theme] = step
        if step == 3 and theme not in book["seals"]:
            book["seals"].append(theme)
    elif action == "photo":
        row["photo"] = photo
    else:
        if action == "festival":
            village_affinity.earn(core, party["host"], 2)
        elif action == "sow":
            garden.update(stage="seed", crop=crop, ready=0)
        elif action == "water":
            garden.update(stage="sprout", ready=now + GROW_SECONDS)
        elif action == "harvest":
            garden.update(stage="rest", count=farm["count"] + 1, last=row["day"], ready=0)
        record(core, now, action)
    if paid:
        core["coins"] = core.get("coins", 0) + paid
    book["revision"] += 1
    return paid
