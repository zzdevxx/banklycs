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

from normalize_db import normalize_header, normalize_content, strip_html  # noqa: E402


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


if __name__ == "__main__":
    unittest.main()
