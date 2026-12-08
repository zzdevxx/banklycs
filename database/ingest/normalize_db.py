#!/usr/bin/env python3
"""Normalize banklycs.db without changing song identity.

What it fixes:
  1. Section markers scraped in mixed shapes ("Chorus:", "[Verse 2]", "(Pre-Chorus)",
     "Verse2", "TAG 1", Spanish "Verso/Puente/Coro") become the canonical uppercase
     form the engine expects.
  2. Every song starts with a BLANK title slide (missing titles are prepended).
  3. Notation lines that must never be projected are removed: wholesale bracket
     annotations, chord-only lines, number-only notation and bare cue tokens.
  4. Section headers with no lyric lines following them are removed.
  5. Every blank-line-separated block is at most 2 lyric lines (a blank line is
     inserted after every second consecutive lyric line), and every section is
     at most 2 lyric lines by repeating its header.
  6. Stray HTML tags from scrapers are removed from lyric bodies.
  6. Recoverable empty artists are filled from the filename suffix.
  7. SQLite hygiene: journal_mode=DELETE, ANALYZE, VACUUM, application_id.

Lyric wording, titles, filenames and song count are never changed other than the
structured removals above. Run with --dry first; apply writes a .bak copy.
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
    r'^(?:(BLANK|INTRO|VERSE|PRE[\s\-]*CHORUS|CHORUS|BRIDGE|TAG|INTERLUDE|ENDING|OUTRO|BAIT|REFF)'
    r'|(VERSO|CORO|PUENTE|ESTRIBILLO))'
    r'(?:\s*(\d+))?$',
    re.IGNORECASE,
)
# Numbered markers only where the projection template and the color map expect them.
NUMBERED = {"VERSE", "PRE-CHORUS", "CHORUS", "BRIDGE", "TAG"}
# Hymnal and localized names are stored under the English kind the engine projects.
KIND_ALIASES = {
    "BAIT": "VERSE",
    "REFF": "CHORUS",
    "VERSO": "VERSE",
    "CORO": "CHORUS",
    "ESTRIBILLO": "CHORUS",
    "PUENTE": "BRIDGE",
}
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
    raw_kind = m.group(1) or m.group(2)
    kind = re.sub(r'[\s\-]+', '-', raw_kind.upper())
    if kind == 'PRECHORUS':
        kind = 'PRE-CHORUS'
    # Store the same canonical kind the engine projects (BAIT -> VERSE, REFF -> CHORUS).
    kind = KIND_ALIASES.get(kind, kind)
    number = f" {int(m.group(3))}" if m.group(3) and kind in NUMBERED else ""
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
    if '<' not in content and '>' not in content:
        return content, 0
    count = content.count('<>')
    if count:
        content = content.replace('<>', '')
    # Scraped stage arrows wrap lyrics like "]=>Syncope<=[ lyric ...". Drop the
    # wrapper only, keeping the lyric text that follows it.
    content, arrows = re.subn(r'\]\s*=>[^<>\n]{0,48}<=\s*\[', ' ', content)
    cleaned, tags = HTML_TAG_RE.subn('', content)
    return cleaned, count + arrows + tags


_CHORD_LOOSE = re.compile(
    r'^[A-Ga-g](?:#|b)?(?:(?i:m|maj|min|dim|aug|sus|add))?\d*(?:b\d+)?(?:/[A-Ga-g](?:#|b)?)?$'
)
_CUE_TOKEN = re.compile(r'^(?:[Vv]\d+|[xX]\d+|\d+[xX]?)$')


def _is_strong_chord(token: str) -> bool:
    """A chord token with a digit, sharp, slash, or a bare uppercase note letter.

    Plain lowercase words that merely start with A-G ("Amin" = A + min) are
    lyrics, not chords, so they never qualify on their own.
    """
    if not _CHORD_LOOSE.match(token):
        return False
    return (
        any(ch.isdigit() for ch in token)
        or '#' in token
        or '/' in token
        or (len(token) == 1 and token.isupper())
    )


def is_junk_line(line: str) -> bool:
    """Notation/annotation lines that must not be projected as lyrics.

    Headers are never junk (callers test them first). Chords-only lines need at
    least one strong chord token so real words survive.
    """
    s = line.strip()
    if not s:
        return False
    # Punctuation-only scraps (" , . ?) carry no lyric content.
    if not any(ch.isalnum() for ch in s):
        return True
    # Stage arrows and direction markers ("=>Syncope<=", ">tutti<") are cues.
    if ('=>' in s or '<=' in s) and len(s.split()) <= 3:
        return True
    if s.startswith('>') and len(s.split()) <= 2:
        return True
    if s.startswith('[') and s.endswith(']'):
        return True
    if _CUE_TOKEN.match(s):
        return True
    if re.fullmatch(r'[\d\s\.\|\+\-]+', s) and any(ch.isdigit() for ch in s):
        return True
    tokens = s.split()
    if tokens and all(_CHORD_LOOSE.match(t) for t in tokens) and any(_is_strong_chord(t) for t in tokens):
        return True
    return False


def _is_storage_header(line: str) -> bool:
    s = line.strip()
    return bool(s) and normalize_header(s) is not None and s == normalize_header(s)[0]


def chunk_blocks(content: str) -> tuple[str, int]:
    """Insert a blank line after every 2 consecutive lyric lines within a block.

    A block is a run of lyric lines between headers or blank lines; the engine
    projects one block as one or more slides. After this pass no block exceeds
    2 lines, which is exactly the slide rule. The pass is idempotent.
    """
    out: list[str] = []
    run = 0
    added = 0
    for line in content.split('\n'):
        s = line.strip()
        if _is_storage_header(s) or not s:
            run = 0
            out.append(line)
            continue
        if run == 2:
            out.append('')
            added += 1
            run = 0
        out.append(line)
        run += 1
    return '\n'.join(out), added


def split_long_sections(content: str) -> tuple[str, int]:
    """Repeat the section header every 2 lyric lines so no section exceeds 2.

    Blank-line chunking already bounds projected slides; this pass bounds the
    stored sections themselves, which is how the catalog is inspected in tools.
    BLANK is exempt: splitting a title slide would manufacture extra titles.
    """
    segments: list[tuple[str | None, list[str]]] = []
    cur_header: str | None = None
    cur_body: list[str] = []
    for line in content.split('\n'):
        if _is_storage_header(line):
            segments.append((cur_header, cur_body))
            cur_header, cur_body = line.strip(), []
        else:
            cur_body.append(line)
    segments.append((cur_header, cur_body))

    out: list[str] = []
    added = 0
    for header, body in segments:
        if header is None:
            out.extend(body)
            continue
        lyric = [l for l in body if l.strip()]
        if out and out[-1].strip():
            out.append('')
        if header == 'BLANK' or len(lyric) <= 2:
            out.append(header)
            out.extend(body)
            continue
        for start in range(0, len(lyric), 2):
            if start:
                out.append('')
                out.append(header)
                added += 1
            else:
                out.append(header)
            out.extend(lyric[start:start + 2])
    result = '\n'.join(out)
    if content.endswith('\n') and not result.endswith('\n'):
        result += '\n'
    return result, added


def clean_content(content: str, title: str) -> tuple[str, dict[str, int]]:
    """Apply markers, junk removal, empty-section removal, and the title slide.

    Returns (new_content, counts). Falls back to the untouched content when
    cleaning would leave a song without any lyric line.
    """
    normalized, marker_count = normalize_content(content)
    stats = {'markers': marker_count, 'junk': 0, 'empty_headers': 0, 'titles': 0, 'chunks': 0, 'splits': 0}

    lines = normalized.split('\n')
    kept: list[str] = []
    for line in lines:
        if not _is_storage_header(line) and is_junk_line(line):
            stats['junk'] += 1
            continue
        kept.append(line)

    # Drop headers that own no lyric lines (scrape placeholders).
    out: list[str] = []
    i = 0
    while i < len(kept):
        line = kept[i]
        if _is_storage_header(line):
            has_body = False
            for j in range(i + 1, len(kept)):
                if _is_storage_header(kept[j]):
                    break
                if kept[j].strip():
                    has_body = True
                    break
            if not has_body:
                stats['empty_headers'] += 1
                i += 1
                continue
        out.append(line)
        i += 1

    text = '\n'.join(out).strip('\n')
    text, chunk_count = chunk_blocks(text)
    stats['chunks'] = chunk_count
    if not any(l.strip() and not _is_storage_header(l) for l in text.split('\n')):
        return content, stats

    first = next((l.strip() for l in text.split('\n') if l.strip()), '')
    if normalize_header(first) is None or normalize_header(first)[0] != 'BLANK':
        text = f'BLANK\n{title.strip()}\n\n{text}'
        stats['titles'] += 1
    text, split_count = split_long_sections(text)
    stats['splits'] = split_count
    if not text.endswith('\n'):
        text += '\n'
    return text, stats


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
    junk_lines = 0
    empty_headers = 0
    titles_added = 0
    chunk_insertions = 0
    section_splits = 0

    for row in cur.execute("SELECT id, filename, title, artist, content FROM songs"):
        new_content, cstats = clean_content(row['content'], row['title'])
        new_content, tag_count = strip_html(new_content)
        changed = new_content != row['content'] or tag_count > 0
        if changed:
            content_updates.append((new_content, row['id']))
            marker_lines += cstats['markers']
            junk_lines += cstats['junk']
            empty_headers += cstats['empty_headers']
            titles_added += cstats['titles']
            chunk_insertions += cstats['chunks']
            section_splits += cstats['splits']
            if tag_count:
                html_rows += 1
                html_tags += tag_count
        recovered = recover_artist(row['filename'], row['title'], row['artist'])
        if recovered:
            artists.append((recovered, row['id']))

    print(f"Songs        : {total_before:,}")
    print(f"Rows content : {len(content_updates):,} (markers {marker_lines:,}, junk {junk_lines:,}, empty headers {empty_headers:,}, titles added {titles_added:,}, chunk blanks {chunk_insertions:,}, section splits {section_splits:,}, HTML tags {html_tags} in {html_rows} rows)")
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
