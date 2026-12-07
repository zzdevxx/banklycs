#!/usr/bin/env python3
"""Normalize banklycs.db without changing song identity.

What it fixes:
  1. Section markers scraped in mixed shapes ("Chorus:", "[Verse 2]", "(Pre-Chorus)",
     "Verse2", "TAG 1") become the canonical uppercase form the engine expects.
  2. Stray HTML tags from scrapers are removed from lyric bodies.
  3. Recoverable empty artists are filled from the filename suffix.
  4. SQLite hygiene: journal_mode=DELETE, ANALYZE, VACUUM, application_id.

Only marker-shaped whole lines are touched. Lyric lines, titles, filenames and
song count are never changed. Run with --dry first; --apply writes a .bak copy.
"""
from __future__ import annotations

import argparse
import re
import shutil
import sqlite3
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent.parent
DB_PATH = ROOT / "database" / "banklycs.db"

HEADER_RE = re.compile(
    r'^(BLANK|INTRO|VERSE|PRE[\s\-]*CHORUS|CHORUS|BRIDGE|TAG|INTERLUDE|ENDING|OUTRO|BAIT|REFF)'
    r'(?:\s*(\d+))?$',
    re.IGNORECASE,
)
# Numbered markers only where the projection template and the color map expect them.
NUMBERED = {"VERSE", "PRE-CHORUS", "CHORUS", "BRIDGE", "TAG"}
# Indonesian hymnal names are stored under the English kind the engine projects.
KIND_ALIASES = {"BAIT": "VERSE", "REFF": "CHORUS"}
TITLE_CASE = {
    "BLANK": "Blank",
    "INTRO": "Intro",
    "VERSE": "Verse",
    "PRE-CHORUS": "Pre-Chorus",
    "CHORUS": "Chorus",
    "BRIDGE": "Bridge",
    "TAG": "Tag",
    "INTERLUDE": "Interlude",
    "ENDING": "Ending",
    "OUTRO": "Outro",
    "BAIT": "Bait",
    "REFF": "Reff",
}
HTML_TAG_RE = re.compile(r'</?[A-Za-z][A-Za-z0-9]*(?:\s[^<>]{0,60})?/?>')


def normalize_header(line: str) -> tuple[str, str] | None:
    """Return (storage_form, display_name) or None when the line is lyric text."""
    s = line.strip()
    if not s or len(s) > 40:
        return None
    # Scrapers emit unmatched delimiters ("VERSE]", "[Chorus:", "Bridge):") and
    # emphasis markers ("*(Bridge)*:"), so each wrapper is peeled independently
    # instead of requiring a balanced pair. Lyric lines fail the regex below, so
    # peeling cannot damage real lyric text.
    for _ in range(3):
        before = s
        s = s.lstrip('[(*').rstrip('])*').rstrip(':').strip()
        if s == before:
            break
    s = re.sub(r'\s*-\s*', '-', s)
    m = HEADER_RE.match(s)
    if not m:
        return None
    kind = re.sub(r'[\s\-]+', '-', m.group(1).upper())
    if kind == 'PRECHORUS':
        kind = 'PRE-CHORUS'
    # Store the same canonical kind the engine projects (BAIT -> VERSE, REFF -> CHORUS).
    kind = KIND_ALIASES.get(kind, kind)
    number = f" {int(m.group(2))}" if m.group(2) and kind in NUMBERED else ""
    storage = kind + number
    display = TITLE_CASE[kind] + number
    return storage, display


def normalize_content(content: str) -> tuple[str, int]:
    """Rewrite only full-line markers; return (new_content, changed_line_count)."""
    out: list[str] = []
    changed = 0
    for line in content.split('\n'):
        marker = normalize_header(line)
        if marker is not None and line.strip() != marker[0]:
            out.append(marker[0])
            changed += 1
        else:
            out.append(line)
    return '\n'.join(out), changed


def strip_html(content: str) -> tuple[str, int]:
    if '<' not in content or '>' not in content:
        return content, 0
    count = content.count('<>')
    if count:
        content = content.replace('<>', '')
    cleaned, tags = HTML_TAG_RE.subn('', content)
    return cleaned, count + tags


def recover_artist(filename: str, title: str, artist: str | None) -> str | None:
    if artist and artist.strip():
        return None
    base = filename[:-4] if filename.lower().endswith('.txt') else filename
    if ' - ' in base:
        candidate = base.rsplit(' - ', 1)[1].strip()
        if candidate and candidate.lower() != title.strip().lower():
            return candidate
    return None


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--dry', action='store_true', help='report only, no write')
    args = parser.parse_args()

    if not DB_PATH.is_file():
        print(f"[FAIL] Missing database: {DB_PATH}")
        return 1

    print(f"DB          : {DB_PATH} ({DB_PATH.stat().st_size:,} B)")
    print(f"journal_mode: {sqlite3.connect(DB_PATH).execute('PRAGMA journal_mode').fetchone()[0]}")

    conn = sqlite3.connect(DB_PATH)
    conn.row_factory = sqlite3.Row
    cur = conn.cursor()

    total_before = cur.execute("SELECT COUNT(*) FROM songs").fetchone()[0]

    content_updates: list[tuple[str, int]] = []
    artists: list[tuple[str, int]] = []
    marker_lines = 0
    html_rows = 0
    html_tags = 0

    for row in cur.execute("SELECT id, filename, title, artist, content FROM songs"):
        new_content, marker_count = normalize_content(row['content'])
        new_content, tag_count = strip_html(new_content)
        if marker_count or tag_count:
            content_updates.append((new_content, row['id']))
            marker_lines += marker_count
            if tag_count:
                html_rows += 1
                html_tags += tag_count
        recovered = recover_artist(row['filename'], row['title'], row['artist'])
        if recovered:
            artists.append((recovered, row['id']))

    print(f"Songs        : {total_before:,}")
    print(f"Rows content : {len(content_updates):,} ({marker_lines:,} marker lines, {html_tags} HTML tags in {html_rows} rows)")
    print(f"Rows artist  : {len(artists):,}")

    samples = cur.execute(
        "SELECT id, title FROM songs WHERE id IN (%s) LIMIT 5"
        % ",".join("?" for _ in content_updates[:5]),
        [row[1] for row in content_updates[:5]],
    ).fetchall() if content_updates else []
    for row in samples:
        print(f"  sample: [{row['id']}] {row['title']}")

    if args.dry:
        print("[DRY] no changes written")
        conn.close()
        return 0

    backup = DB_PATH.with_suffix('.db.bak-normalize')
    if not backup.exists():
        shutil.copy2(DB_PATH, backup)
        print(f"Backup       : {backup}")
    else:
        print(f"Backup       : {backup} (kept)")

    try:
        if content_updates:
            cur.executemany("UPDATE songs SET content=? WHERE id=?", content_updates)
        if artists:
            cur.executemany("UPDATE songs SET artist=? WHERE id=?", artists)
        conn.commit()

        integrity = conn.execute("PRAGMA integrity_check").fetchone()[0]
        if integrity != 'ok':
            raise RuntimeError(f"integrity_check failed: {integrity}")

        fts_rows = conn.execute("SELECT COUNT(*) FROM songs_fts").fetchone()[0]
        songs_rows = conn.execute("SELECT COUNT(*) FROM songs").fetchone()[0]
        if fts_rows != songs_rows:
            raise RuntimeError(f"FTS drift: songs_fts={fts_rows} songs={songs_rows}")

        # A read-only distributed file must not depend on a sidecar WAL/SHM pair.
        # DELETE journal mode keeps the single-file contract intact.
        cur.execute("PRAGMA journal_mode=DELETE")
        cur.execute("PRAGMA application_id=1112231001")  # "BKLY"
        cur.execute("PRAGMA user_version=1")
        cur.execute("ANALYZE")
        conn.commit()
        conn.execute("VACUUM")
        conn.commit()
    except Exception as exc:
        conn.rollback()
        shutil.copy2(backup, DB_PATH)
        print(f"[FAIL] {exc}; database restored from backup")
        conn.close()
        return 1
    finally:
        conn.close()

    print(f"After        : {DB_PATH.stat().st_size:,} B, journal_mode=DELETE, integrity=ok, fts={songs_rows:,}")
    print("[OK] normalization applied")
    return 0


if __name__ == '__main__':
    sys.exit(main())
