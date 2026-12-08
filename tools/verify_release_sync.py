#!/usr/bin/env python3
"""Verify release parity between banklycs (DB, manifest, app, installer) and banklycs-download."""

from __future__ import annotations

import hashlib
import json
import re
import sqlite3
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DB_PATH = ROOT / "database" / "banklycs.db"
MANIFEST_PATH = ROOT / "database" / "db_manifest.json"
CSPROJ_PATH = ROOT / "desktop" / "Banklycs.App.csproj"
SERVER_PATH = ROOT / "engine" / "StudioServer.cs"
ISS_PATH = ROOT / "desktop" / "installer" / "banklycs.iss"
DIST_DIR = ROOT / "desktop" / "dist"
PORTAL_HTML = ROOT.parent / "banklycs-download" / "index.html"


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def format_id_number(value: int) -> str:
    return f"{value:,}".replace(",", ".")


def format_en_number(value: int) -> str:
    return f"{value:,}"


def contains_any(text: str, candidates: tuple[str, ...]) -> bool:
    return any(candidate in text for candidate in candidates)


def main() -> int:
    errors: list[str] = []

    if not DB_PATH.exists():
        print(f"[FAIL] Missing database: {DB_PATH}")
        return 1

    conn = sqlite3.connect(f"file:{DB_PATH}?mode=ro", uri=True)
    try:
        integrity = conn.execute("PRAGMA integrity_check").fetchone()[0]
        total_songs = conn.execute("SELECT COUNT(*) FROM songs").fetchone()[0]
        cats = dict(conn.execute("SELECT category, COUNT(*) FROM songs GROUP BY category ORDER BY COUNT(*) DESC").fetchall())
        journal_mode = conn.execute("PRAGMA journal_mode").fetchone()[0]
        application_id = conn.execute("PRAGMA application_id").fetchone()[0]
        fts_rows = conn.execute("SELECT COUNT(*) FROM songs_fts").fetchone()[0]
        html_like = conn.execute("SELECT COUNT(*) FROM songs WHERE content LIKE '%<%>%'").fetchone()[0]
        non_upper_cats = conn.execute("SELECT COUNT(*) FROM songs WHERE category <> UPPER(category)").fetchone()[0]
        decorated_markers = 0
        marker_re = re.compile(
            r'^\s*[\[\(]?\s*(verse|chorus|pre[\s\-]?chorus|bridge|intro|outro|ending|tag|interlude|reff|bait|blank|verso|coro|puente|estribillo)'
            r'(\s*\d+)?\s*[\]\)]?\s*:?\s*$',
            re.IGNORECASE,
        )
        canonical_re = re.compile(
            r'^(BLANK|INTRO|VERSE( \d+)?|PRE-CHORUS( \d+)?|CHORUS( \d+)?|BRIDGE( \d+)?|TAG( \d+)?|'
            r'INTERLUDE|ENDING|OUTRO)$'
        )
        chord_loose = re.compile(
            r'^[A-Ga-g](?:#|b)?(?:(?i:m|maj|min|dim|aug|sus|add))?\d*(?:b\d+)?(?:/[A-Ga-g](?:#|b)?)?$'
        )
        cue_re = re.compile(r'^(?:[Vv]\d+|[xX]\d+|\d+[xX]?)$')
        numbers_re = re.compile(r'^[\d\s\.\|\+\-]+$')
        missing_title = 0
        empty_sections = 0
        junk_lines = 0
        blocks_over_two = 0
        sections_over_two = 0

        def is_header(text: str) -> bool:
            return bool(canonical_re.match(text))

        def is_junk(text: str) -> bool:
            if not text:
                return False
            if not any(ch.isalnum() for ch in text):
                return True
            if text.startswith("[") and text.endswith("]"):
                return True
            if cue_re.match(text):
                return True
            if numbers_re.match(text) and any(ch.isdigit() for ch in text):
                return True
            tokens = text.split()
            if tokens and all(chord_loose.match(t) for t in tokens):
                def strong(tok: str) -> bool:
                    return (
                        any(ch.isdigit() for ch in tok)
                        or "#" in tok
                        or "/" in tok
                        or (len(tok) == 1 and tok.isupper())
                    )
                return any(strong(t) for t in tokens)
            return False

        for (content,) in conn.execute("SELECT content FROM songs"):
            rows = content.split("\n")
            first = next((l.strip() for l in rows if l.strip()), "")
            if first != "BLANK":
                missing_title += 1
            headers = [i for i, l in enumerate(rows) if is_header(l.strip())]
            # Title-slide body lines are display text, not markers or notation:
            # legitimate titles such as "1974", "[DASH]" or "Chorus" must pass.
            title_body = set()
            if headers and rows[headers[0]].strip() == "BLANK":
                end0 = headers[1] if len(headers) > 1 else len(rows)
                title_body = set(range(headers[0] + 1, end0))
            for idx, line in enumerate(rows):
                if idx in title_body:
                    continue
                text = line.strip()
                if not text:
                    continue
                if marker_re.match(text) and not canonical_re.match(text):
                    decorated_markers += 1
                    break
            for pos, start in enumerate(headers):
                end = headers[pos + 1] if pos + 1 < len(headers) else len(rows)
                body_lines = sum(1 for j in range(start + 1, end) if rows[j].strip())
                if body_lines == 0:
                    empty_sections += 1
                # Section rule mirrors normalize_db: every section except the
                # BLANK title slide holds at most 2 lyric lines.
                elif rows[start].strip() != "BLANK" and body_lines > 2:
                    sections_over_two += 1
            for idx, line in enumerate(rows):
                if idx in title_body:
                    continue
                text = line.strip()
                if text and not is_header(text) and is_junk(text):
                    junk_lines += 1
            # Slide rule: a blank-line-separated block holds at most 2 lines.
            run = 0
            for line in rows:
                text = line.strip()
                if not text or is_header(text):
                    if run > 2:
                        blocks_over_two += 1
                    run = 0
                    continue
                run += 1
            if run > 2:
                blocks_over_two += 1
    finally:
        conn.close()

    if integrity != "ok":
        errors.append(f"SQLite integrity_check failed: {integrity}")
    if journal_mode != "delete":
        errors.append(f"Database journal_mode is {journal_mode!r}; a distributed single-file DB must use 'delete'")
    if application_id != 1112231001:
        errors.append(f"Database application_id is {application_id}, expected 1112231001 (BKLY)")
    if fts_rows != total_songs:
        errors.append(f"FTS drift: songs_fts={fts_rows} songs={total_songs}")
    if html_like:
        errors.append(f"{html_like} songs still contain HTML-like tags")
    if non_upper_cats:
        errors.append(f"{non_upper_cats} songs have a non-uppercase category")
    if decorated_markers:
        errors.append(f"{decorated_markers} songs still use decorated section markers (run database/ingest/normalize_db.py)")
    if missing_title:
        errors.append(f"{missing_title} songs do not start with a BLANK title slide")
    if empty_sections:
        errors.append(f"{empty_sections} empty sections (headers without lyric lines)")
    if junk_lines:
        errors.append(f"{junk_lines} notation lines still present (chords, figures, annotations)")
    if blocks_over_two:
        errors.append(f"{blocks_over_two} slide blocks still exceed 2 lines (run database/ingest/normalize_db.py)")
    if sections_over_two:
        errors.append(f"{sections_over_two} sections (excluding BLANK title slides) still exceed 2 lines (run database/ingest/normalize_db.py)")

    db_bytes = DB_PATH.stat().st_size
    db_sha256 = sha256_file(DB_PATH)
    db_mib = round(db_bytes / (1024 * 1024))

    manifest = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
    if manifest.get("size") != db_bytes:
        errors.append(f"db_manifest.json size {manifest.get('size')} != actual {db_bytes}")
    if manifest.get("sha256") != db_sha256:
        errors.append(f"db_manifest.json sha256 {manifest.get('sha256')} != actual {db_sha256}")

    csproj_text = CSPROJ_PATH.read_text(encoding="utf-8")
    server_text = SERVER_PATH.read_text(encoding="utf-8")
    iss_text = ISS_PATH.read_text(encoding="utf-8")

    m_csproj = re.search(r"<Version>([^<]+)</Version>", csproj_text)
    m_server = re.search(r'AppVersion\s*=\s*"([^"]+)"', server_text)
    m_iss = re.search(r'#define\s+MyAppVersion\s+"([^"]+)"', iss_text)

    v_csproj = m_csproj.group(1) if m_csproj else ""
    v_server = m_server.group(1) if m_server else ""
    v_iss = m_iss.group(1) if m_iss else ""

    if not (v_csproj and v_iss and v_csproj == v_iss):
        errors.append(f"Version mismatch: csproj={v_csproj} vs iss={v_iss}")
    if not v_csproj.startswith(v_server):
        errors.append(f"Version mismatch: csproj={v_csproj} vs StudioServer AppVersion={v_server}")

    installer_path = DIST_DIR / f"Banklycs-Setup-{v_csproj}.exe"
    installer_mb = None
    if installer_path.exists():
        installer_mb = round(installer_path.stat().st_size / 1_000_000)

    print(f"Database      : {total_songs:,} songs ({db_bytes:,} B / {db_mib} MiB), integrity={integrity}")
    print(f"Categories    : {cats}")
    print(f"Manifest      : version={manifest.get('version')}, sha256={db_sha256[:16]}...")
    print(f"App Version   : csproj={v_csproj}, server={v_server}, iss={v_iss}")
    if installer_mb is not None:
        print(f"Installer     : {installer_path.name} ({installer_path.stat().st_size:,} B / ~{installer_mb} MB)")

    if PORTAL_HTML.exists():
        html = PORTAL_HTML.read_text(encoding="utf-8")
        if not contains_any(html, (format_id_number(total_songs), format_en_number(total_songs))):
            errors.append(
                f"banklycs-download/index.html missing formatted song count {format_en_number(total_songs)}"
            )
        if ".NET 8" in html:
            errors.append("banklycs-download/index.html still references .NET 8")
        if "banklycs.exe" in html:
            errors.append("banklycs-download/index.html still references obsolete banklycs.exe")
        db_size_labels = (f"{format_id_number(db_bytes)} byte", f"{format_en_number(db_bytes)} bytes")
        if not contains_any(html, db_size_labels):
            errors.append(f"banklycs-download/index.html missing exact DB size {db_size_labels[1]}")
        if db_sha256 not in html:
            errors.append("banklycs-download/index.html missing current DB SHA-256")
        if f"Banklycs-Setup-{v_csproj}.exe" not in html:
            errors.append(f"banklycs-download/index.html missing installer filename Banklycs-Setup-{v_csproj}.exe")
        if installer_path.exists():
            installer_bytes = installer_path.stat().st_size
            installer_size_labels = (
                f"{format_id_number(installer_bytes)} byte",
                f"{format_en_number(installer_bytes)} bytes",
            )
            if not contains_any(html, installer_size_labels):
                errors.append(
                    f"banklycs-download/index.html missing exact installer size {installer_size_labels[1]}"
                )
            if sha256_file(installer_path) not in html:
                errors.append("banklycs-download/index.html missing current installer SHA-256")
        print(f"Portal Check  : inspected {PORTAL_HTML}")

    if errors:
        for err in errors:
            print(f"[FAIL] {err}")
        return 1

    print("[PASS] All banklycs <-> banklycs-download release metrics are consistent.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
