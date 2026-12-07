# Banklycs: audit dan rilis 2.8 (8 Desember 2026)

Audit engine, database, dan portal selesai. Rilis 2.8 menyiapkan installer self-contained, katalog yang dinormalisasi, dan angka portal yang cocok dengan aset aktual. Aset rilis 2.7 lama tidak diubah.

## Temuan utama

1. Installer publik v2.7 di GitHub berukuran 39.884.985 byte dan framework-dependent: folder hasil instalasi berisi `Banklycs.App.exe` 188.416 byte plus DLL, sehingga butuh .NET 10 Desktop Runtime. Klaim README "self-contained, zero dependency" tidak terpenuhi pada aset itu.
2. Build lokal 2.7 di `desktop/dist` berbeda dari aset publik (108.889.264 byte, SHA-256 `e51ff4c7...`) walau versinya sama. Angka di portal dan `ECOSYSTEM.md` menunjuk aset publik 39.884.985 byte, sedangkan `verify_release_sync.py` menuntut ukuran build lokal. Akibatnya verifikasi rilis gagal.
3. Parser engine tidak mengenali marker bagian berhias. `Chorus:`, `[Verse 2]`, `(Pre-Chorus)`, `Verse2`, `TAG 1` dianggap lirik dan ikut tayang. Dampaknya 2.789 lagu, 232 bentuk marker.
4. `GetGroupColor` tidak mengenali BAIT/REFF, sehingga grup himne berwarna abu-abu.
5. Pemeriksaan origin CORS memakai `StartsWith`, sehingga `http://localhost.evil.com` diterima.
6. Endpoint update database tidak memeriksa ukuran unduhan, tidak membatasi URL ke rilis resmi, dan tidak memvalidasi isi SQLite sebelum swap.
7. Database master memakai `journal_mode=wal` untuk berkas yang dibaca read-only. Setiap pembukaan membuat `banklycs.db-shm` di folder repo.
8. Tiga ribu tujuh ratus dua puluh lima lagu tidak punya artis. Hanya 11 yang dapat dipulihkan dari nama berkas. Sisanya memang tidak memiliki data artis, jadi tidak diisi dengan tebakan.

## Perbaikan 2.8

- Parser: `NormalizeHeader` menerima kurung, titik dua, spasi, dan angka tanpa spasi. BAIT/REFF dipetakan ke Verse/Chorus. Grup tanpa lirik dibuang.
- Warna grup: BAIT dan REFF kini memakai warna Verse dan Chorus.
- CORS: origin diurai dengan `Uri` dan host dibandingkan persis (`127.0.0.1`, `localhost`, `::1`). Origin `null` dan host menyerupai loopback ditolak.
- Update database: URL wajib berada di `https://github.com/zzdevxx/banklycs/releases/download/`, ukuran harus sama dengan manifest, kandidat harus lolos `quick_check` dan berisi lagu, lalu swap atomik dengan rollback bila katalog kosong.
- Database: `database/ingest/normalize_db.py` menormalkan 28.118 baris marker, 1 tag HTML, 11 artis, lalu `journal_mode=DELETE`, `application_id=BKLY`, `ANALYZE`, `VACUUM`, dan `songs_fts optimize`.
- Database baru: 54.204 lagu, 109.240.320 byte, SHA-256 `d0c84c929028f5e3673b38bf90f405ac2533763e022330bff15b6bbbc2472f73`, versi `2026-12-07T19:47:33Z`.
- Installer 2.8: self-contained single-file, `Banklycs-Setup-2.8.0.exe`, 104.896.896 byte, SHA-256 `e9e4cc3d680cece69782b26f3a0c35890722b062442c7933541e3139f31b689d`.
- `verify_release_sync.py` kini juga memeriksa journal mode, application_id, sinkronisasi FTS, tag HTML, kategori huruf besar, dan marker berhias.

## Bukti verifikasi

- `dotnet build engine/ProEngine.csproj -c Release`: 0 warning, 0 error.
- `python -m unittest tools.test_normalize_db -v`: 10/10 lulus.
- `python -m unittest tools.test_inject_contract -v`: 6/6 lulus.
- `python -m unittest tools.test_verify_release_sync -v`: 1/1 lulus.
- `python tools/verify_release_sync.py`: PASS (semua angka banklycs-portal cocok).
- `python tools/verify_app_e2e.py`: lulus, termasuk Playwright di 1000/1280/1366/1440 px.
- Instal bersih `Banklycs-Setup-2.8.0.exe` lalu jalankan: 54.204 lagu termuat (1,6 s), versi 2.8, marker kanonik.
- Uji parser langsung: `Kereta Apiku` menampilkan `VERSE`, `CHORUS`, `CHORUS 2`, `ENDING` tanpa kosong.
- Uji CORS: `http://localhost:1234` 200, `http://127.0.0.1:5050` 200, `http://localhost.evil.com` 403, `https://evil.com` 403, `null` 403.
- Tidak ada `banklycs.db-shm` atau `banklycs.db-wal` setelah engine membaca database.

## Rilis

- Tag `v2.8.0` dan GitHub Release `v2.8.0` sudah dibuat dan disalin ke origin, codeberg, dan github. Aset: `Banklycs-Setup-2.8.0.exe` (104.896.896 byte) dan `database_2026-12-07_19-47-33.db` (109.240.320 byte), hash cocok dengan manifest dan `release.js`.

## Langkah setelah rilis

1. Deploy portal ke `zzdree.my.id/banklycs/` karena tautan langsung menunjuk ke aset `v2.8`.
2. Posting Threads dan Telegram menunggu teks final dan kredensial dari pemilik.
3. Jalankan `verify_release_sync.py` lagi setelah deploy untuk memastikan tautan aset hidup.

## Batas

- Installer belum diuji pada mesin tanpa WebView2 Runtime. WebView2 Evergreen Runtime tetap prasyarat Windows 10/11.
- Aktivasi single-instance, pemulihan tray, dan impor oleh ProPresenter nyata tidak diulang pada audit ini.
- Jangan menyentuh data ProPresenter pengguna di `C:\Users\andre\OneDrive\Documents\ProPresenter` tanpa sandbox dan izin.
