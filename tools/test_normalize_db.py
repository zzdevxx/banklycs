#!/usr/bin/env python3
"""Regression tests for the lyric section-marker normalizer.

The engine (C#) and the database migration (Python) must agree on the same
canonical marker set, otherwise a scraped "Chorus:" line would be projected as
lyric text. This suite pins the Python half and the shared vocabulary.
"""
from __future__ import annotations

import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "database" / "ingest"))

from normalize_db import chunk_blocks, clean_content, is_junk_line, normalize_content, normalize_header, split_long_sections, strip_html  # noqa: E402


class NormalizeHeaderTests(unittest.TestCase):
    def test_canonical_markers_pass_through(self) -> None:
        for marker in ("VERSE 1", "CHORUS", "PRE-CHORUS 2", "BRIDGE", "TAG 3", "BLANK", "INTRO", "OUTRO", "ENDING"):
            result = normalize_header(marker)
            self.assertIsNotNone(result, marker)
            self.assertEqual(result[0], marker)

    def test_decorated_markers_are_recognized(self) -> None:
        cases = {
            "Chorus:": "CHORUS",
            "[Verse 2]": "VERSE 2",
            "(Pre-Chorus)": "PRE-CHORUS",
            "Verse2": "VERSE 2",
            "TAG 1": "TAG 1",
            "*(Bridge)*:": "BRIDGE",
            "VERSE]": "VERSE",
            "[Chorus:": "CHORUS",
            "Saving Me": None,
        }
        for raw, expected in cases.items():
            result = normalize_header(raw)
            self.assertEqual(None if result is None else result[0], expected, raw)

    def test_indonesian_hymnal_names_map_to_english_kinds(self) -> None:
        self.assertEqual(normalize_header("BAIT 2")[0], "VERSE 2")
        self.assertEqual(normalize_header("REFF")[0], "CHORUS")

    def test_number_is_dropped_where_template_has_no_numbered_variant(self) -> None:
        self.assertEqual(normalize_header("INTRO 2")[0], "INTRO")
        self.assertEqual(normalize_header("INTERLUDE 1")[0], "INTERLUDE")

    def test_lyric_lines_are_never_rewritten(self) -> None:
        for lyric in ("Holy, holy, holy", "Verse one of my life", "A chorus of praise", "Chorus of angels sing"):
            self.assertIsNone(normalize_header(lyric), lyric)

    def test_long_line_is_not_a_marker(self) -> None:
        self.assertIsNone(normalize_header("Chorus" + "x" * 60))


class NormalizeContentTests(unittest.TestCase):
    def test_only_marker_lines_change(self) -> None:
        original = "BLANK\nTitle - Artist\n\nChorus:\nSing it\n\n[Verse 2]\nAgain\n"
        updated, changed = normalize_content(original)
        self.assertEqual(changed, 2)
        self.assertEqual(updated, "BLANK\nTitle - Artist\n\nCHORUS\nSing it\n\nVERSE 2\nAgain\n")

    def test_idempotent(self) -> None:
        original = "Chorus:\nSing it\n"
        once, _ = normalize_content(original)
        twice, changed = normalize_content(once)
        self.assertEqual(once, twice)
        self.assertEqual(changed, 0)


class StripHtmlTests(unittest.TestCase):
    def test_removes_scraper_tags_and_stray_brackets(self) -> None:
        self.assertEqual(strip_html("<Drum only>x sing")[0], "x sing")
        self.assertEqual(strip_html("good\n<>x good")[0], "good\nx good")

    def test_plain_text_untouched(self) -> None:
        self.assertEqual(strip_html("no tags here")[1], 0)


class JunkLineTests(unittest.TestCase):
    def test_notation_is_junk(self) -> None:
        for junk in ("[x2]", "[Refrain]", "[]", "G d/f#", "EbM7", "1 5. 1 5 5", "V1", "x4", "5 4 3 .", '"', "?"):
            self.assertTrue(is_junk_line(junk), junk)

    def test_real_lyrics_are_not_junk(self) -> None:
        for lyric in ("Amin", "Amazing grace how sweet the sound", "Holy, holy, holy", "I will sing of the mercies", "Chorus of angels"):
            self.assertFalse(is_junk_line(lyric), lyric)


class CleanContentTests(unittest.TestCase):
    def test_title_slide_prepended_when_missing(self) -> None:
        cleaned, stats = clean_content("VERSE 1\nline one\n", "My Title")
        self.assertEqual(stats['titles'], 1)
        self.assertTrue(cleaned.startswith("BLANK\nMy Title\n"))

    def test_existing_title_slide_kept(self) -> None:
        original = "BLANK\nMy Title - Artist\n\nVERSE 1\nline one\n"
        cleaned, stats = clean_content(original, "My Title")
        self.assertEqual(stats['titles'], 0)
        self.assertEqual(cleaned, original)

    def test_empty_header_removed(self) -> None:
        cleaned, stats = clean_content("BLANK\nT\n\nVERSE 4\nCHORUS\nsing\n", "T")
        self.assertEqual(stats['empty_headers'], 1)
        self.assertNotIn("VERSE 4", cleaned)

    def test_spanish_headers_normalize(self) -> None:
        cleaned, stats = clean_content("BLANK\nCancion\n\nVerso 1\nuna linea\n\nCoro\ndos lineas\n\nPuente 1\ntres\n", "Cancion")
        self.assertIn("VERSE 1", cleaned)
        self.assertIn("CHORUS", cleaned)
        self.assertIn("BRIDGE 1", cleaned)

    def test_cleaning_never_empties_a_song(self) -> None:
        original = "[x2]\nG d/f#\n"
        _cleaned, stats = clean_content(original, "T")
        # Falls back to untouched content rather than an empty song.
        self.assertEqual(original, _cleaned)


class SplitSectionTests(unittest.TestCase):
    def test_long_section_repeats_header_every_two_lines(self) -> None:
        text = "BLANK\nT\n\nVERSE 1\na\nb\nc\nd\ne\n"
        updated, added = split_long_sections(text)
        self.assertEqual(added, 2)
        self.assertEqual(updated, "BLANK\nT\n\nVERSE 1\na\nb\n\nVERSE 1\nc\nd\n\nVERSE 1\ne\n")

    def test_blank_title_slide_is_exempt(self) -> None:
        text = "BLANK\na\nb\nc\nd\n"
        updated, added = split_long_sections(text)
        self.assertEqual(added, 0)
        self.assertEqual(updated, text)

    def test_idempotent(self) -> None:
        once, _ = split_long_sections("VERSE 1\na\nb\nc\nd\ne\n")
        twice, added = split_long_sections(once)
        self.assertEqual(once, twice)
        self.assertEqual(added, 0)


class ChunkBlockTests(unittest.TestCase):
    def test_long_block_is_split_every_two_lines(self) -> None:
        text = "VERSE 1\na\nb\nc\nd\ne\n"
        updated, added = chunk_blocks(text)
        self.assertEqual(added, 2)
        self.assertEqual(updated, "VERSE 1\na\nb\n\nc\nd\n\ne\n")

    def test_existing_blanks_are_respected(self) -> None:
        text = "VERSE 1\na\nb\n\nc\n"
        updated, added = chunk_blocks(text)
        self.assertEqual(added, 0)
        self.assertEqual(updated, text)

    def test_idempotent(self) -> None:
        once, _ = chunk_blocks("VERSE 1\na\nb\nc\nd\ne\n")
        twice, added = chunk_blocks(once)
        self.assertEqual(once, twice)
        self.assertEqual(added, 0)


if __name__ == "__main__":
    unittest.main()
