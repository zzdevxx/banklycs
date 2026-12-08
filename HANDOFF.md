# Banklycs: audit isi massal dan rilis 2.10 (8 Desember 2026)

Sidak isi database selesai untuk seluruh tabel tanpa sampel. Rilis 2.10 menerapkan semua aturan isi ke database secara massal, memperketat engine, dan menyelaraskan portal. Aset rilis 2.9 tetap ada dan tidak diubah.

## Aturan isi yang ditegakkan (semua lagu, tanpa kecuali)

1. Slide pertama selalu slide judul (grup BLANK berisi judul lagu).
2. Tiap slide berisi maksimal 2 baris lirik (1 baris boleh). Blok data pun dipecah per 2 baris, bukan hanya saat kompilasi.
3. Grup tanpa lirik dibuang, baik di data maupun saat kompilasi.
4. Baris notasi tidak ditayangkan: anotasi kurung penuh, chord saja, angka saja, token cue (`V1`, `x4`), panah panggung (`=>Syncope<=`, `>tutti<`), dan tanda baca sendirian.
5. Marker Bahasa Spanyol (Verso, Coro, Puente, Estribillo) dan himne (BAIT, REFF) dipetakan ke kind Verse/Chorus/Bridge.

## Temuan sidak

- 30.959 lagu (EN dan JAWA) tidak punya slide judul; sekarang semuanya dimulai dengan BLANK berisi judul.
- 33.452 bagian kosong dari header placeholder; sekarang nol.
- Baris sampah: 1.178 anotasi kurung, 458 baris angka, 76 baris chord, 401 baris tanda baca/cue tambahan pada migrasi kedua.
- 32 lagu berbahasa Spanyol seluruh liriknya masuk ke slide judul karena Verso/Coro/Puente tidak dikenali; sekarang dinormalisasi.
- 157.294 blok berisi lebih dari 2 baris di 27.341 lagu (terpanjang 492 baris); sekarang nol, blok terpanjang 2 baris.
- Bagian lagu lazim berisi 4 baris (bait himne). Blok data kini dipecah menjadi blok 2 baris, sehingga aturan maksimal 2 baris per slide terpenuhi di data dan saat tayang.

## Perbaikan 2.10

- Engine: sinonim Spanyol dan himne, filter baris sampah, sintesis slide judul bila katalog lama tidak memilikinya, grup kosong dibuang.
- Database: `database/ingest/normalize_db.py` diterapkan ke seluruh tabel dalam dua gelombang, menormalkan sekitar 28.800 baris marker, 2.856 baris sampah, 30.959 penambahan judul, 34.754 penghapusan header kosong, dan 348.470 pemisah blok; FTS sinkron.
- Database baru: 54.204 lagu, 110.575.616 byte, SHA-256 `4cd02867481d44d91ab141a30237a31186330075306fe10b97c639e36fa4e423`, versi `2026-12-08T04:20:53Z`.
- Installer 2.10: self-contained single-file, `Banklycs-Setup-2.10.0.exe`, 104.887.715 byte, SHA-256 `e4ed1bb162eca869d344a957287932ecd61e936c856014f90b9978b94c40b8a9`.
- `verify_release_sync.py` memeriksa aturan isi tambahan: tidak ada bagian kosong, semua lagu mulai dengan judul, tanpa anotasi kurung, chord, atau baris angka, dan tidak ada blok lebih dari 2 baris.

## Bukti verifikasi

- `dotnet build engine/ProEngine.csproj -c Release`: 0 warning, 0 error.
- `python -m unittest tools.test_normalize_db -v`: 20/20 lulus (termasuk junk, slide judul, dan chunking).
- `python -m unittest tools.test_inject_contract -v`: 6/6 lulus.
- `python -m unittest tools.test_verify_release_sync -v`: 1/1 lulus.
- `python tools/verify_app_e2e.py`: lulus, termasuk Playwright di 1000/1280/1366/1440 px.
- `python tools/verify_release_sync.py`: PASS (semua angka banklycs-portal cocok).
- Audit penuh 54.204 lagu setelah migrasi: judul hilang 0, bagian kosong 0, baris sampah 0, marker berhias 0, blok lebih dari 2 baris 0.
- Instal bersih `Banklycs-Setup-2.10.0.exe` lalu jalankan: 54.204 lagu termuat, versi 2.10, semua lagu mulai dengan slide judul.

## Rilis

- Tag `v2.10.0` dan GitHub Release `v2.10.0`, disalin ke origin, codeberg, dan github.
- Aset: `Banklycs-Setup-2.10.0.exe` (104.887.715 byte) dan `database_2026-12-08_04-20-53.db` (110.575.616 byte), hash cocok dengan manifest dan `release.js`.

## Langkah setelah rilis

1. Deploy portal ke `zzdree.my.id/banklycs/` karena tautan langsung menunjuk ke aset `v2.10`.
2. Posting Threads dan Telegram menunggu teks final dan kredensial dari pemilik.
3. Jalankan `verify_release_sync.py` lagi setelah deploy untuk memastikan tautan aset hidup.

## Batas

- Installer belum diuji pada mesin tanpa WebView2 Runtime. WebView2 Evergreen Runtime tetap prasyarat Windows 10/11.
- Aktivasi single-instance, pemulihan tray, dan impor oleh ProPresenter nyata tidak diulang pada audit ini.
- Jangan menyentuh data ProPresenter pengguna di `C:\Users\andre\OneDrive\Documents\ProPresenter` tanpa sandbox dan izin.
