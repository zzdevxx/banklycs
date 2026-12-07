# Banklycs: audit isi dan rilis 2.9 (8 Desember 2026)

Sidak isi database selesai. Rilis 2.9 membersihkan katalog, memperketat engine, dan menyelaraskan portal. Aset rilis 2.8 tetap ada dan tidak diubah.

## Aturan isi yang ditegakkan

1. Slide pertama selalu slide judul (grup BLANK berisi judul lagu).
2. Tiap slide berisi maksimal 2 baris lirik (1 baris boleh). Engine memecah bagian yang lebih panjang.
3. Grup tanpa lirik dibuang, baik di data maupun saat kompilasi.
4. Baris notasi tidak ditayangkan: anotasi kurung penuh, chord saja, angka saja, token cue (`V1`, `x4`), dan tanda baca sendirian.
5. Marker Bahasa Spanyol (Verso, Coro, Puente, Estribillo) dan himne (BAIT, REFF) dipetakan ke kind Verse/Chorus/Bridge.

## Temuan sidak

- 30.959 lagu (EN dan JAWA) tidak punya slide judul; sekarang semuanya dimulai dengan BLANK berisi judul.
- 33.452 bagian kosong dari header placeholder; sekarang nol.
- Baris sampah: 1.178 anotasi kurung, 458 baris angka, 76 baris chord, 401 baris tanda baca/cue tambahan pada migrasi kedua.
- 32 lagu berbahasa Spanyol seluruh liriknya masuk ke slide judul karena Verso/Coro/Puente tidak dikenali; sekarang dinormalisasi.
- Bagian lagu lazim berisi 4 baris (bait himne). Engine membaginya menjadi slide 2 baris, sehingga aturan maksimal 2 baris per slide selalu terpenuhi saat tayang.

## Perbaikan 2.9

- Engine: sinonim Spanyol dan himne, filter baris sampah, sintesis slide judul bila katalog lama tidak memilikinya, grup kosong dibuang.
- Database: `database/ingest/normalize_db.py` menormalkan 28.118 baris marker, 678 marker bahasa Spanyol tambahan, 2.786 baris sampah, 30.959 penambahan judul, dan 34.754 penghapusan header kosong pada dua kali jalan; FTS sinkron.
- Database baru: 54.204 lagu, 110.043.136 byte, SHA-256 `97244659bf83d15f8971d182178f050c1b9c9e2e6aa0a9e97fb82678f1d27740`, versi `2026-12-07T20:35:15Z`.
- Installer 2.9: self-contained single-file, `Banklycs-Setup-2.9.0.exe`, 104.770.272 byte, SHA-256 `07fa4bb8cbc5abc34e5833ff97fa2f2a500232b687afb558c164f04decdd2990`.
- `verify_release_sync.py` memeriksa aturan isi tambahan: tidak ada bagian kosong, semua lagu mulai dengan judul, tanpa anotasi kurung, chord, atau baris angka.

## Bukti verifikasi

- `dotnet build engine/ProEngine.csproj -c Release`: 0 warning, 0 error.
- `python -m unittest tools.test_normalize_db -v`: 17/17 lulus (termasuk junk dan slide judul).
- `python -m unittest tools.test_inject_contract -v`: 6/6 lulus.
- `python -m unittest tools.test_verify_release_sync -v`: 1/1 lulus.
- `python tools/verify_app_e2e.py`: lulus, termasuk Playwright di 1000/1280/1366/1440 px.
- `python tools/verify_release_sync.py`: PASS (semua angka banklycs-portal cocok).
- Instal bersih `Banklycs-Setup-2.9.0.exe` lalu jalankan: 54.204 lagu termuat, versi 2.9, semua lagu mulai dengan slide judul.

## Rilis

- Tag `v2.9.0` dan GitHub Release `v2.9.0`, disalin ke origin, codeberg, dan github.
- Aset: `Banklycs-Setup-2.9.0.exe` (104.770.272 byte) dan `database_2026-12-07_20-35-15.db` (110.043.136 byte), hash cocok dengan manifest dan `release.js`.

## Langkah setelah rilis

1. Deploy portal ke `zzdree.my.id/banklycs/` karena tautan langsung menunjuk ke aset `v2.9`.
2. Posting Threads dan Telegram menunggu teks final dan kredensial dari pemilik.
3. Jalankan `verify_release_sync.py` lagi setelah deploy untuk memastikan tautan aset hidup.

## Batas

- Installer belum diuji pada mesin tanpa WebView2 Runtime. WebView2 Evergreen Runtime tetap prasyarat Windows 10/11.
- Aktivasi single-instance, pemulihan tray, dan impor oleh ProPresenter nyata tidak diulang pada audit ini.
- Jangan menyentuh data ProPresenter pengguna di `C:\Users\andre\OneDrive\Documents\ProPresenter` tanpa sandbox dan izin.
