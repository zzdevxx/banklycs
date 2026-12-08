#!/usr/bin/env python3
"""Display-case and theme-font contracts.

Church projection copy reads better title-cased ("Kau Allah Yang Besar")
than shouted in ALL CAPS. Fully-uppercase lyric lines are title-cased at
display time (preview and compiled .pro share ParseLyricContent); lines
that already mix cases are projected exactly as stored. The two default
themes must keep their distinct fonts: Praise (CMGSans-Bold) and
Worship (Times).
"""
from __future__ import annotations

import unittest
import urllib.parse

from tools.test_inject_contract import INJECT_HEADERS, http_json, isolated_engine

CUSTOM_SONG = "Uji Kapital Lagu - E2E.txt"
CUSTOM_CONTENT = (
    "BLANK\n"
    "UJI KAPITAL LAGU\n"
    "\n"
    "VERSE 1\n"
    "KAU ALLAH YANG BESAR\n"
    "AJAIB PERKASA KAU TUHAN\n"
    "\n"
    "VERSE 2\n"
    "Kau Allah yang besar\n"
    "ajaib perkasa kau Tuhan\n"
)
ALLCAPS_SONG = "Above All Else.txt"
ALLCAPS_LINE = "YOU ARE EXALTED, LORD, ABOVE ALL ELSE"
ALLCAPS_LINE_TITLE = "You Are Exalted, Lord, Above All Else"
TITLE_SONG = '" Gusti Netepi Janji " - KPK 278.txt'
MIXED_SONG = "Ku Berbahagia - KJ 392.txt"
MIXED_LINE = "Yesus aba-di kepunyaanku!"


def all_slide_lines(groups: list) -> list[str]:
    lines: list[str] = []
    for group in groups:
        for slide in group.get("slides") or []:
            lines.extend(slide)
    return lines


class DisplayCaseTests(unittest.TestCase):
    def lyrics(self, base: str, filename: str) -> dict:
        code, body = http_json(f"{base}/api/lyrics?file={urllib.parse.quote(filename)}")
        self.assertEqual(code, 200, body)
        return body

    def inject_custom(self, base: str) -> dict:
        code, result = http_json(
            f"{base}/api/inject",
            "POST",
            {"name": "Uji Kapital", "songs": [CUSTOM_SONG], "contents": {CUSTOM_SONG: CUSTOM_CONTENT}},
            INJECT_HEADERS,
        )
        self.assertEqual(code, 200, result)
        self.assertEqual(result.get("compiled_to_library"), 1, result)
        return result

    def test_preview_title_cases_allcaps_lines(self) -> None:
        with isolated_engine() as (base, _pro_dir, _config_dir):
            body = self.lyrics(base, ALLCAPS_SONG)
            lines = all_slide_lines(body.get("groups") or [])
            self.assertIn(ALLCAPS_LINE_TITLE, lines)
            self.assertNotIn(ALLCAPS_LINE, lines)

    def test_preview_keeps_title_slide_verbatim(self) -> None:
        with isolated_engine() as (base, _pro_dir, _config_dir):
            body = self.lyrics(base, TITLE_SONG)
            lines = all_slide_lines(body.get("groups") or [])
            self.assertIn('" Gusti Netepi Janji "', lines)

    def test_preview_keeps_mixed_case_lines_verbatim(self) -> None:
        with isolated_engine() as (base, _pro_dir, _config_dir):
            body = self.lyrics(base, MIXED_SONG)
            lines = all_slide_lines(body.get("groups") or [])
            self.assertIn(MIXED_LINE, lines)

    def test_compiled_pro_title_cases_and_keeps_mixed_verbatim(self) -> None:
        with isolated_engine() as (base, pro_dir, _config_dir):
            self.inject_custom(base)
            target = pro_dir / "Libraries" / "Banks" / "Uji Kapital Lagu - E2E.pro"
            self.assertTrue(target.is_file(), f"Missing compiled presentation: {target}")
            text = target.read_bytes().decode("utf-8", errors="replace")
            self.assertIn("Kau Allah Yang Besar", text)
            self.assertIn("Ajaib Perkasa Kau Tuhan", text)
            self.assertNotIn("KAU ALLAH YANG BESAR", text)
            self.assertNotIn("AJAIB PERKASA KAU TUHAN", text)
            # Already-mixed lines are projected exactly as written.
            self.assertIn("ajaib perkasa kau Tuhan", text)

    def test_two_default_themes_use_distinct_fonts(self) -> None:
        with isolated_engine() as (base, pro_dir, _config_dir):
            code, _result = http_json(f"{base}/api/settings", "POST", {"protect_user_edits": False})
            self.assertEqual(code, 200, _result)

            code, selected = http_json(
                f"{base}/api/themes/select", "POST", {"slide_name": "Lyric - Praise"}
            )
            self.assertEqual(code, 200, selected)
            self.inject_custom(base)
            target = pro_dir / "Libraries" / "Banks" / "Uji Kapital Lagu - E2E.pro"
            praise_bytes = target.read_bytes()
            self.assertIn(b"CMGSans", praise_bytes)

            code, selected = http_json(
                f"{base}/api/themes/select", "POST", {"slide_name": "Lyric - Worship"}
            )
            self.assertEqual(code, 200, selected)
            self.inject_custom(base)
            worship_bytes = target.read_bytes()
            self.assertIn(b"Times", worship_bytes)
            self.assertNotEqual(praise_bytes, worship_bytes)


if __name__ == "__main__":
    unittest.main()
