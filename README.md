# Banklycs v3.2

[![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![WPF](https://img.shields.io/badge/WPF-WebView2-0078D7?style=flat-square&logo=windows&logoColor=white)](https://learn.microsoft.com/dotnet/desktop/wpf/)
[![SQLite](https://img.shields.io/badge/SQLite-FTS5-003B57?style=flat-square&logo=sqlite&logoColor=white)](https://sqlite.org/fts5.html)
[![ProPresenter](https://img.shields.io/badge/ProPresenter-7-8B5CF6?style=flat-square)](https://renewedvision.com/propresenter/)
[![Songs](https://img.shields.io/badge/catalog-54%2C204_songs-16a34a?style=flat-square)](#)
[![License](https://img.shields.io/badge/license-MIT-success?style=flat-square)](LICENSE)

Aplikasi desktop native untuk ProPresenter 7: 54.204 lagu rohani siap tayang, satu klik inject. Window native, tray icon, installer sungguhan. Arsitekturnya setara ProPresenter 7: .NET 10 + WPF + WebView2 + SQLite + Protobuf.

> Portal resmi: [zzdree.my.id/banklycs](https://zzdree.my.id/banklycs/) (repo portal: [banklycs-download](https://github.com/zzdevxx/banklycs-download)). Semua versi terarsip di [Releases](https://github.com/zzdevxx/banklycs/releases): v1.0 (legacy START.vbs + Edge), v2.0, v2.1, dst.

## Arsitektur

```
Banklycs.App.exe  (satu proses, self-contained .NET 10, tanpa runtime eksternal)
├── WPF Window (title bar native, tray icon, close-to-tray, single-instance)
├── WebView2 -> UI Studio Console (HTML/CSS/JS, identik dengan v1)
└── Engine C# in-process (StudioServer: HTTP localhost, kompilasi .pro protobuf)
```

Prasyarat mesin pengguna: Windows 10/11 dengan Microsoft Edge WebView2 Evergreen Runtime. Runtime itu sudah terpasang pada Windows 11 dan sebagian besar Windows 10; bila belum ada, installer resmi Microsoft memasangnya. Runtime .NET tidak diperlukan lagi sejak 2.8 karena app dipublikasikan self-contained single-file.

- `desktop/`: shell WPF + WebView2 (`Banklycs.App`), ikon, script installer Inno Setup
- `engine/`: engine C# (.NET 10): HTTP server, katalog SQLite in-memory, kompilasi `.pro` on-demand, auto-inject tema ProPresenter
- `app/`: UI Studio Console (dark mode ProPresenter 7 style)
- `database/banklycs.db`: master SQLite 54.204 lagu (140 MiB, single-file)
- `tools/fonts/`: font panggung CMG Sans
- `tools/verify_release_sync.py`: skrip verifikasi integritas DB, ukuran installer, manifest, dan angka di `banklycs-download`

## Build dari Source

```powershell
# Prasyarat: .NET 10 SDK (Windows)
cd desktop
dotnet publish Banklycs.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o dist/app
```

## Installer

```powershell
# Prasyarat: Inno Setup 6 (ISCC.exe)
# Payload distaging ke desktop/dist/staging/ (Banklycs.App.exe single-file + database + app + ThemeTemplate + tools/fonts)
cd desktop\installer
ISCC.exe banklycs.iss
# Hasil: desktop/dist/Banklycs-Setup-<versi>.exe
```

Payload staging berasal dari `desktop/dist/app/Banklycs.App.exe` hasil `dotnet publish`, bukan dari `desktop/bin`. Build 2.8 dan seterusnya memasukkan runtime .NET ke dalam exe, sehingga satu payload `Banklycs.App.exe` sekitar 79 MB dan installer sekitar 122 MB.

Installer per-user tanpa UAC (`%LOCALAPPDATA%\Programs\Banklycs`), shortcut Desktop + Start Menu, uninstaller resmi.

## Uji Lokal

Saat dijalankan dari checkout proyek (misalnya lewat `desktop\dist\staging\Banklycs.App.exe` atau hasil build source di dalam repo), aplikasi menyimpan konfigurasi, `inject_state.json`, dan profil WebView2 ke `.appdata\` di dalam folder proyek. Saat dijalankan dari instalasi Inno Setup (`%LOCALAPPDATA%\Programs\Banklycs`), data aplikasi disimpan di `%LOCALAPPDATA%\Banklycs`. Lokasi ProPresenter di folder Dokumen/OneDrive tetap terpisah dan tetap diakses untuk membaca serta menginjeksi library, playlist, dan tema.

Set `BANKLYCS_APPDATA_DIR` ke path absolut untuk memisahkan konfigurasi dan data WebView2 ke direktori khusus saat pengujian. Helper pengujian membuat folder sementara dan memverifikasi `config_dir` dari `/api/status` sebelum menjalankan permintaan yang mengubah data.

## Fitur Shell v2

- Window native (bukan browser) dengan ikon BL custom, DPI-aware
- Tray icon + close-to-tray (klik X = minim ke tray; keluar hanya via tray menu)
- Single-instance: klik exe lagi = buka window yang sudah jalan
- Auto-update check ke GitHub Releases (balon notifikasi → halaman unduhan)
- Context menu & DevTools dimatikan; link eksternal buka di browser sistem

## Sistem Pembaruan (v2.1+)

Dua jalur pembaruan terpisah, keduanya bisa dimatikan/dinyalakan di Settings:

| Jalur | Versi | Sumber | Mekanisme |
|---|---|---|---|
| Aplikasi | `v2.0`, `v2.1`, ... (+0.1) | GitHub Releases `banklycs` | Notifikasi tray + tombol *Periksa Sekarang* di Settings |
| Database | timestamp UTC (mis. `2026-12-08T07:14:09Z`) | `database/db_manifest.json` di repo master | Unduh + verifikasi SHA-256 + swap atomik + reload katalog, tanpa restart |

- Database murni dari maintainer: tidak dapat diedit dari aplikasi. Perbaikan/custom lagu dilakukan langsung di ProPresenter 7.
- Aturan slide (dijamin engine saat kompilasi dan pratinjau, dan ditegakkan di data): slide pertama selalu judul; tiap slide berisi maksimal 2 baris lirik (1 baris boleh) karena blok data pun dipecah per 2 baris; bagian tanpa lirik dibuang; baris notasi (chord, angka, anotasi kurung) tidak ditayangkan; marker bahasa Spanyol dan himne (Verso/Coro/Puente, BAIT/REFF) dipetakan ke kind Inggris.
- Proteksi Editan ProPresenter (default ON): file `.pro` yang sudah disunting operator di ProPresenter tidak akan ditimpa saat inject ulang; lagu yang dilewati tetap masuk playlist dan dilaporkan di dialog inject.
- Instalasi pertama di komputer baru: Banklycs mendaftarkan library `Banks` otomatis saat aplikasi dibuka dan inject. Bila ProPresenter sudah terbuka lebih dulu, restart ProPresenter satu kali agar library baru dan playlist hasil inject terbaca.
- UUID dokumen bersifat permanen: re-inject memakai ulang UUID dari file lama, atau UUIDv5 deterministik dari nama lagu. Playlist ProPresenter tidak putus walau library dikompilasi ulang.
- Alur update database untuk maintainer: perbarui `banklycs.db` → jalankan `python database/ingest/normalize_db.py` → perbarui `db_manifest.json` (versi, ukuran, SHA-256) → commit + attach DB ke release dengan nama `database_<YYYY-MM-DD_HH-MM-SS>.db` (stamp UTC, identik dengan field `version`) → klien mendeteksi otomatis. Field `version` tetap ISO UTC agar kompatibel dengan parser engine.
- Pemeriksaan sebelum rilis: `python tools/verify_release_sync.py` gagal bila ukuran atau SHA-256 manifest tidak cocok, FTS tidak sinkron, journal mode bukan DELETE, atau masih ada marker bagian berhias.

## Lisensi

MIT © 2026 Andreas Restuawanta Christwara ([@zzdevxx](https://github.com/zzdevxx)).
