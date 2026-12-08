#!/usr/bin/env python3
"""Comprehensive engine scenario tests. Boots one isolated engine, runs many
scenarios, prints a pass/fail ledger. Exits non-zero if any scenario fails.
"""
from __future__ import annotations

import concurrent.futures
import hashlib
import json
import os
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
EXE = ROOT / "desktop" / "bin" / "Release" / "net10.0-windows" / "win-x64" / "banklycs.exe"
INJECT_H = {"X-Banklycs-Inject": "1"}

results: list[tuple[str, bool, str]] = []

def check(name: str, cond: bool, detail: str = "") -> None:
    results.append((name, bool(cond), detail))
    mark = "PASS" if cond else "FAIL"
    print(f"[{mark}] {name}" + (f" :: {detail[:220]}" if detail and not cond else ""))

def http(base: str, path: str, method: str = "GET", payload=None, headers=None, raw: bytes | None = None):
    url = base + path
    data = raw
    if payload is not None:
        data = json.dumps(payload).encode("utf-8")
    req = urllib.request.Request(url, data=data, method=method)
    if data is not None:
        req.add_header("Content-Type", "application/json")
    for k, v in (headers or {}).items():
        req.add_header(k, v)
    try:
        with urllib.request.urlopen(req, timeout=20) as r:
            body = r.read()
            try:
                return r.status, json.loads(body), dict(r.headers)
            except Exception:
                return r.status, body.decode("utf-8", "replace"), dict(r.headers)
    except urllib.error.HTTPError as e:
        body = e.read()
        try:
            return e.code, json.loads(body), dict(e.headers)
        except Exception:
            return e.code, body.decode("utf-8", "replace"), dict(e.headers)

def main() -> int:
    if not EXE.is_file():
        print(f"FAIL engine binary missing: {EXE}")
        return 2

    operator_cfg = Path(os.environ.get("LOCALAPPDATA", str(Path.home() / "AppData" / "Local"))) / "Banklycs"
    def op_hashes():
        out = {}
        for fn in ("config.json", "inject_state.json"):
            p = operator_cfg / fn
            out[fn] = hashlib.sha256(p.read_bytes()).hexdigest() if p.is_file() else None
        return out
    before = op_hashes()

    with tempfile.TemporaryDirectory(prefix="banklycs_scen_") as tmp:
        tmp = Path(tmp)
        pro = tmp / "ProPresenter"
        (pro / "Libraries" / "Banks").mkdir(parents=True)
        (pro / "Playlists").mkdir(parents=True)
        cfg = tmp / "cfg"
        cfg.mkdir()
        env = os.environ.copy()
        env.update({"BANKLYCS_PROPRESENTER_DIR": str(pro), "BANKLYCS_APPDATA_DIR": str(cfg)})
        proc = subprocess.Popen([str(EXE), "serve", "--no-browser"], cwd=str(ROOT), env=env,
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        base = None
        try:
            for _ in range(240):
                for port in range(5050, 5056):
                    try:
                        code, body, _ = http(f"http://127.0.0.1:{port}", "/api/status")
                        if code == 200 and isinstance(body, dict) and body.get("config_dir") == str(cfg):
                            base = f"http://127.0.0.1:{port}"
                            break
                    except Exception:
                        pass
                if base:
                    break
                if proc.poll() is not None:
                    print(proc.stdout.read() if proc.stdout else "")
                    return 2
                time.sleep(0.25)
            if not base:
                print("FAIL engine did not start")
                return 2

            # ---------- status / settings ----------
            code, st, _ = http(base, "/api/status")
            check("status 200 + fields", code == 200 and st.get("total_songs") == 54204 and st.get("app_version") == "3.3", str(st)[:200])
            check("status db_version present", bool(st.get("db_version")), str(st.get("db_version")))
            check("status catalog not stale", st.get("catalog_stale") is False, str(st.get("catalog_stale")))

            code, setg, _ = http(base, "/api/settings")
            check("settings GET defaults", code == 200 and setg.get("app_auto_check") is True and setg.get("protect_user_edits") is True, str(setg))

            code, _, _ = http(base, "/api/settings", "POST", {"app_auto_check": False})
            check("settings POST roundtrip", code == 200)
            code, setg2, _ = http(base, "/api/settings")
            check("settings persisted", setg2.get("app_auto_check") is False, str(setg2))
            code, _, _ = http(base, "/api/settings", "POST", {"app_auto_check": True, "db_auto_check": True, "protect_user_edits": True})
            check("settings restore", code == 200)
            code, body, _ = http(base, "/api/settings", "POST", raw=b"{not json")
            check("settings invalid json 400", code == 400, str(body)[:160])
            code, body, _ = http(base, "/api/settings", "POST", raw=b'{"app_auto_check":' + b"1" * 5000 + b"}")
            check("settings oversized 413", code == 413, str(code))

            # ---------- songs search ----------
            code, d, _ = http(base, "/api/songs?limit=3")
            check("songs default list", code == 200 and d.get("total_matched") == 54204 and len(d.get("songs", [])) == 3, str(code))
            code, d, _ = http(base, "/api/songs?q=kasih&limit=5")
            check("songs q=kasih", code == 200 and d.get("total_matched", 0) >= 1, str(d.get("total_matched")))
            code, d, _ = http(base, "/api/songs?category=KJ&limit=2000")
            check("songs limit clamped to 500", code == 200 and len(d.get("songs", [])) == 500 and d.get("total_matched") == 998, f"len={len(d.get('songs', []))} total={d.get('total_matched')}")
            code, d, _ = http(base, "/api/songs?category=NOPE")
            check("songs unknown category empty", code == 200 and d.get("total_matched") == 0, str(d.get("total_matched")))
            code, d, _ = http(base, "/api/songs?q=kj%20392")
            check("songs q=kj 392 finds catalog song", code == 200 and any(s["filename"] == "Ku Berbahagia - KJ 392.txt" for s in d.get("songs", [])), str([s["filename"] for s in d.get("songs", [])[:3]]))
            code, d, _ = http(base, "/api/songs?limit=-5")
            check("songs negative limit clamped to 1", code == 200 and len(d.get("songs", [])) == 1, str(len(d.get("songs", []))))

            # ---------- lyrics ----------
            code, d, _ = http(base, "/api/lyrics")
            check("lyrics missing file 400", code == 400, str(code))
            code, d, _ = http(base, "/api/lyrics?file=" + urllib.request.quote("Tidak Ada - Xyz.txt"))
            check("lyrics unknown 404", code == 404, str(code))
            code, d, _ = http(base, "/api/lyrics?file=" + urllib.request.quote("Kereta Apiku - Talenta Singers.txt"))
            heads = [g.get("header") for g in d.get("groups", [])] if isinstance(d, dict) else []
            check("lyrics title slide first", code == 200 and heads[:1] == ["BLANK"], str(heads[:3]))
            maxlines = max((len(s) for g in d.get("groups", []) for s in g.get("slides", [])), default=0)
            check("lyrics slides <=2 lines", code == 200 and maxlines <= 2, f"max={maxlines}")
            code, d, _ = http(base, "/api/lyrics?file=" + urllib.request.quote("Aquí Estoy (Available) - Elevation Worship.txt"))
            heads = [g.get("header") for g in d.get("groups", [])] if isinstance(d, dict) else []
            check("lyrics spanish headers normalized", code == 200 and "VERSE 1" in heads and "CHORUS" in heads, str(heads[:6]))
            code, d, _ = http(base, "/api/lyrics?file=" + urllib.request.quote("Allah Iku Mahakwasa - KPJ 001.txt"))
            heads = [g.get("header") for g in d.get("groups", [])] if isinstance(d, dict) else []
            check("lyrics jawa title slide synthesized in DB", code == 200 and heads[:1] == ["BLANK"], str(heads[:3]))

            # ---------- method guards ----------
            for path in ("/api/inject", "/api/banks/clean", "/api/settings", "/api/reload", "/api/update/db/apply"):
                code, _, _ = http(base, path, "GET")
                # /api/settings GET is a real read endpoint (200). Others must be 405.
                expected = 200 if path == "/api/settings" else 405
                check(f"GET guard {path} -> {expected}", code == expected, str(code))
            code, body, _ = http(base, "/api/status", "POST", {"x": 1})
            check("POST on GET-only -> 404", code == 404, str(code))
            code, body, _ = http(base, "/api/does-not-exist")
            check("unknown api -> 404", code == 404, str(code))

            # ---------- CORS ----------
            for origin, want in (("http://localhost:9999", 200), ("http://127.0.0.1:5050", 200),
                                 ("http://localhost.evil.com", 403), ("https://evil.example", 403), ("null", 403)):
                code, _, _ = http(base, "/api/status", headers={"Origin": origin})
                check(f"CORS {origin} -> {want}", code == want, str(code))
            code, _, hdrs = http(base, "/api/status", headers={"Origin": "http://localhost:9999"})
            check("CORS allow-origin echoed for local", hdrs.get("Access-Control-Allow-Origin") == "http://localhost:9999", str(hdrs.get("Access-Control-Allow-Origin")))

            # ---------- static files ----------
            code, body, hdrs = http(base, "/app.js")
            check("static app.js served", code == 200 and "text/javascript" in hdrs.get("Content-Type", "") or "javascript" in hdrs.get("Content-Type", ""), f"{code} {hdrs.get('Content-Type')}")
            check("static has nosniff", hdrs.get("X-Content-Type-Options") == "nosniff", str(hdrs.get("X-Content-Type-Options")))
            code, _, _ = http(base, "/../engine/Program.cs")
            # HttpListener itself answers 403 for dot-segment URLs before our handler;
            # any of these codes means the traversal was blocked, never served.
            check("static traversal blocked", code in (400, 403, 404), str(code))
            code, _, _ = http(base, "/nope.txt")
            check("static missing 404", code == 404, str(code))
            code, _, _ = http(base, "/")
            check("static index 200", code == 200, str(code))

            # ---------- inject guards ----------
            code, body, _ = http(base, "/api/inject", "POST", {"name": "T", "songs": ["Sentuh Hatiku - Maria Shandi.txt"]})
            check("inject without header 428", code == 428, str(code))
            code, body, _ = http(base, "/api/inject", "POST", {"name": "T", "songs": []}, INJECT_H)
            check("inject empty songs 400", code == 400, str(code))
            code, body, _ = http(base, "/api/inject", "POST", raw=b"{bad", headers=INJECT_H)
            check("inject invalid json 400", code == 400, str(code))
            for evil in ("..\\evil.txt", "a/b.txt", "/rooted.txt", "..%2Fevil.txt"):
                code, body, _ = http(base, "/api/inject", "POST", {"name": "T", "songs": [evil]}, INJECT_H)
                check(f"inject traversal {evil!r} 400", code == 400, str(code))
            big = {"name": "T", "songs": ["x" * 100] * 30000}
            code, body, _ = http(base, "/api/inject", "POST", big, INJECT_H)
            check("inject oversized body 413", code == 413, str(code))

            # ---------- inject happy paths ----------
            code, body, _ = http(base, "/api/inject", "POST", {"name": "Skenario A", "songs": ["Ku Berbahagia - KJ 392.txt"]}, INJECT_H)
            check("inject catalog song", code == 200 and body.get("compiled_to_library") == 1, str(body)[:200])
            check("inject created playlist file", (pro / "Libraries" / "Banks" / "Ku Berbahagia - KJ 392.pro").is_file())

            contents = {"Lagu Uji - Skenario.txt": "BLANK\nLagu Uji\n\nChorus:\nPuji Tuhan\n\n[Verse 2]\nHaleluya\n"}
            code, body, _ = http(base, "/api/inject", "POST", {"name": "Skenario B", "songs": ["Lagu Uji - Skenario.txt"], "contents": contents}, INJECT_H)
            check("inject inline decorated content", code == 200 and body.get("compiled_to_library") == 1, str(body)[:200])

            code, body, _ = http(base, "/api/inject", "POST", {"songs": ["Sentuh Hatiku - Maria Shandi.txt"]}, INJECT_H)
            check("inject compile-only (no name)", code == 200 and body.get("compiled_to_library") == 1, str(body)[:200])

            code, body, _ = http(base, "/api/inject", "POST", {"name": "Skenario C", "songs": ["Sentuh Hatiku - Jason.txt"]}, INJECT_H)
            check("inject unknown song 500 + missing", code == 500 and "Sentuh Hatiku - Jason.pro" in body.get("missing_in_pro", []), str(body)[:200])
            check("inject unknown not fuzzy-created", not (pro / "Libraries" / "Banks" / "Sentuh Hatiku - Jason.pro").exists())

            code, body, _ = http(base, "/api/inject", "POST", {"name": "Skenario D", "songs": ["Ku Berbahagia - KJ 392.txt", "Ku Berbahagia - KJ 392.txt"]}, INJECT_H)
            check("inject duplicate songs tolerated", code == 200 and body.get("compiled_to_library") == 2, str(body)[:200])

            # protect-user-edits: tamper then re-inject
            target = pro / "Libraries" / "Banks" / "Ku Berbahagia - KJ 392.pro"
            target.write_bytes(b"tampered-by-user")
            code, body, _ = http(base, "/api/inject", "POST", {"name": "Skenario E", "songs": ["Ku Berbahagia - KJ 392.txt"]}, INJECT_H)
            skipped = body.get("skipped_modified", []) if isinstance(body, dict) else []
            check("protect edits skips tampered file", code == 200 and "Ku Berbahagia - KJ 392.pro" in skipped, str(body)[:240])
            check("tampered bytes preserved", target.read_bytes() == b"tampered-by-user")
            http(base, "/api/settings", "POST", {"protect_user_edits": False})
            code, body, _ = http(base, "/api/inject", "POST", {"name": "Skenario F", "songs": ["Ku Berbahagia - KJ 392.txt"]}, INJECT_H)
            check("protect off overwrites tamper", code == 200 and target.read_bytes() != b"tampered-by-user", str(body)[:200])
            http(base, "/api/settings", "POST", {"protect_user_edits": True})

            # playlist delete
            code, body, _ = http(base, "/api/playlist/delete", "POST", {"name": "Skenario F"})
            check("playlist delete without header 428", code == 428, str(code))
            code, body, _ = http(base, "/api/playlist/delete", "POST", {"name": "Skenario F"}, INJECT_H)
            check("playlist delete ok", code == 200 and body.get("success") is True, str(body)[:200])
            code, body, _ = http(base, "/api/playlist/delete", "POST", {"name": "Skenario F"}, INJECT_H)
            check("playlist delete again 404", code == 404, str(code))
            code, body, _ = http(base, "/api/playlist/delete", "POST", {}, INJECT_H)
            check("playlist delete missing name 400", code == 400, str(code))

            # banks clean guard + effect (sandbox only)
            code, body, _ = http(base, "/api/banks/clean", "POST", {})
            check("banks clean without confirm 428", code == 428, str(code))
            code, body, _ = http(base, "/api/banks/clean", "POST", {}, {"X-Banklycs-Confirm": "clean-banks"})
            banks_left = list((pro / "Libraries" / "Banks").glob("*.pro"))
            check("banks clean empties sandbox banks", code == 200 and len(banks_left) == 0, f"code={code} left={len(banks_left)} {str(body)[:160]}")

            # themes
            code, body, _ = http(base, "/api/themes")
            check("themes list shape", code == 200 and isinstance(body.get("themes"), list), str(code))
            code, body, _ = http(base, "/api/themes/select", "POST", {"slide_name": "Lyric - Praise"})
            check("themes select ok", code == 200 and body.get("active_theme") is not None, str(body)[:160])
            code, body, _ = http(base, "/api/themes/select", "POST", raw=b"{bad")
            check("themes select bad json still 200", code == 200, str(code))

            # reload
            code, body, _ = http(base, "/api/reload", "POST", {})
            check("reload ok", code == 200 and body.get("total_songs") == 54204, str(body)[:160])

            # update endpoints (read-only; do NOT apply)
            code, body, _ = http(base, "/api/update/db")
            check("update db check shape", code == 200 and "update_available" in body and "current_version" in body, str(body)[:200])
            code, body, _ = http(base, "/api/update/app")
            check("update app check shape", code == 200 and "current" in body, str(body)[:200])

            # concurrent injects (InjectLock must serialize safely)
            def one(i):
                return http(base, "/api/inject", "POST", {"name": f"Paralel {i}", "songs": ["Sentuh Hatiku - Maria Shandi.txt"]}, INJECT_H)[0]
            with concurrent.futures.ThreadPoolExecutor(max_workers=3) as ex:
                codes = list(ex.map(one, range(3)))
            check("parallel injects all 200", all(c == 200 for c in codes), str(codes))

            # font install route must not be callable via GET
            code, _, _ = http(base, "/api/font/install", "GET")
            check("font install GET 405", code == 405, str(code))

            # Banks library must be registered or ProPresenter never shows the songs
            meta = pro / "Libraries" / "Library"
            check("banks library registered in metadata", meta.is_file() and b"Banks" in meta.read_bytes(), str(meta))
        finally:
            proc.terminate()
            try:
                proc.wait(timeout=5)
            except subprocess.TimeoutExpired:
                proc.kill()

    check("operator config untouched", op_hashes() == before, str(op_hashes()))

    passed = sum(1 for _, ok, _ in results if ok)
    print(f"\n{passed}/{len(results)} engine scenarios passed")
    for name, ok, detail in results:
        if not ok:
            print(f"  FAIL {name} :: {detail[:300]}")
    return 0 if passed == len(results) else 1

if __name__ == "__main__":
    sys.exit(main())
