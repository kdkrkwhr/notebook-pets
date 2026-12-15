"""Opt-in Windows release checks. No notebook data, identity, AI credentials, or auto execution."""
import hashlib
from http.client import HTTPException
import json
import os
from pathlib import Path
import re
import stat
import tempfile
import time
from urllib.parse import urlsplit
from urllib.request import HTTPRedirectHandler, Request, build_opener

REPO = "kdkrkwhr/notebook-pets"
ENDPOINT = f"https://api.github.com/repos/{REPO}/releases/latest"
PACKAGE = "NoteBuddy-Atelier-Setup.exe"
MAX_SIZE = 512 * 1024 * 1024
VERSION = re.compile(r"(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})")


def permitted(url):
    parsed = urlsplit(url)
    return parsed.scheme == "https" and parsed.netloc.lower() in (
        "api.github.com", "github.com", "release-assets.githubusercontent.com", "objects.githubusercontent.com")


class ReleaseRedirect(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        if not permitted(newurl):
            raise ValueError("Unrecognized release redirect")
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def fetch(url):
    if not permitted(url):
        raise ValueError("Unexpected endpoint")
    request = Request(url, headers={"User-Agent": "NoteBuddy-Atelier-Windows"})
    return build_opener(ReleaseRedirect()).open(request, timeout=10)


def version_key(text):
    match = VERSION.fullmatch(text) if isinstance(text, str) else None
    if not match:
        raise ValueError("Unexpected game version")
    return tuple(map(int, match.groups()))


def release_notes(body, lang):
    # GitHub notes may use a ## heading for each language. Never render external markup.
    text = body[:24000] if isinstance(body, str) else ""
    parts = [p.strip() for p in re.split(r"(?m)^## +", text) if p.strip()]
    matching = [p for p in parts if bool(re.search("[가-힣]", p)) == (lang == "ko")]
    if matching:
        text = "\n\n".join(matching)
    text = re.sub(r"!?\[([^\]]*)\]\([^\n)]*\)", r"\1", text)
    text = re.sub(r"(<[^>\n]+>|[*#\x60]|[\x00-\x09\x0b-\x1f])", "", text)
    return "\n".join(row.strip() for row in text.splitlines() if row.strip() and not row.startswith("|"))[:1400]


def candidate(doc):
    if (not isinstance(doc, dict) or doc.get("draft") is not False or doc.get("prerelease") is not False
            or not isinstance(doc.get("tag_name"), str) or not doc["tag_name"].startswith("v")
            or not isinstance(doc.get("assets"), list)):
        raise ValueError("Not a public release")
    tag = doc["tag_name"]
    version_key(tag[1:])
    selected = []
    for name, limit in ((PACKAGE, MAX_SIZE), (PACKAGE + ".sha256", 1024)):
        items = [a for a in doc["assets"] if isinstance(a, dict) and a.get("name") == name]
        if len(items) != 1:
            raise ValueError("Ambiguous Windows installer")
        asset = items[0]
        url = f"https://github.com/{REPO}/releases/download/{tag}/{name}"
        size = asset.get("size")
        digest = asset.get("digest")
        if (asset.get("state") != "uploaded" or asset.get("browser_download_url") != url
                or type(size) is not int or not 0 < size <= limit or not isinstance(digest, str)
                or not re.fullmatch("sha256:[a-f0-9]{64}", digest)):
            raise ValueError("Unverified Windows installer")
        selected.append((url, size, digest[7:]))
    return tag[1:], *selected


def save_checked(store, version, package, checksum, opener):
    url, size, expected = package
    with opener(checksum[0]) as response:
        raw = response.read(1025)
    if (len(raw) != checksum[1] or hashlib.sha256(raw).hexdigest() != checksum[2]
            or raw.strip() != f"{expected}  {PACKAGE}".encode("ascii")):
        raise ValueError("Bad checksum file")
    folder = Path(store) / "updates"
    folder.mkdir(exist_ok=True, parents=True)
    if (folder.is_symlink() or getattr(folder.lstat(), "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT):
        raise ValueError("Unexpected directory link")
    destination = folder / f"NoteBuddy-Atelier-{version}-Setup.exe"
    end = time.monotonic() + 220
    h, total = hashlib.sha256(), 0
    with tempfile.NamedTemporaryFile(dir=folder, suffix=".part", delete=False) as out:
        tmp = Path(out.name)
    try:
        with opener(url) as response, tmp.open("wb") as f:
            while chunk := response.read(128 * 1024):
                if time.monotonic() > end:
                    raise TimeoutError
                total += len(chunk)
                if total > size:
                    raise ValueError("Oversize")
                h.update(chunk)
                f.write(chunk)
            f.flush()
            os.fsync(f.fileno())
        if total != size or h.hexdigest() != expected:
            raise ValueError("Incomplete or damaged package")
        os.replace(tmp, destination)
    finally:
        tmp.unlink(missing_ok=True)
    return destination.name


def handle(store, req, lang, opener=fetch):
    action = req.get("action")
    if action not in ("check", "download"):
        raise ValueError("Unknown update action")
    info = dict(status="unavailable")
    try:
        local = version_key(req.get("currentVersion"))
        with opener(ENDPOINT) as response:
            raw = response.read(512 * 1024 + 1)
        if len(raw) > 512 * 1024:
            raise ValueError("Release too large")
        doc = json.loads(raw)
        version, package, checksum = candidate(doc)
        latest = version_key(version)
        info.update(version=version, size=package[1], sha256=package[2], notes=release_notes(doc.get("body"), lang))
        if latest <= local:
            info["status"] = "current" if latest == local else "development"
        elif action == "check":
            info["status"] = "available"
        elif req.get("updateVersion") != version or req.get("updateHash") != package[2]:
            info["status"] = "changed"
        else:
            info["status"] = "invalid"
            info["filename"] = save_checked(store, version, package, checksum, opener)
            info["status"] = "saved"
    except (OSError, HTTPException):
        info["status"] = "offline"
    except (ValueError, RecursionError):
        pass
    return dict(ok=True, update=info)
