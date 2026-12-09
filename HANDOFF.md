# Banklycs: audit isi massal dan rilis 3.0 (8 Desember 2026)

Sidak isi database selesai untuk seluruh tabel tanpa sampel. Rilis 3.0 menerapkan semua aturan isi ke database secara massal, memperketat engine, dan menyelaraskan portal. Aset rilis 2.9 tetap ada dan tidak diubah.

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

## Perbaikan 3.0

- Engine: sinonim Spanyol dan himne, filter baris sampah, sintesis slide judul bila katalog lama tidak memilikinya, grup kosong dibuang.
- Database: `database/ingest/normalize_db.py` diterapkan ke seluruh tabel dalam dua gelombang, menormalkan sekitar 28.800 baris marker, 2.856 baris sampah, 30.959 penambahan judul, 34.754 penghapusan header kosong, dan 348.470 pemisah blok; FTS sinkron.
- Database baru: 54.204 lagu, 146.845.696 byte, SHA-256 `758e432498ea251220535620c32aa51d065d3abdfabd0a62db6341d2bd25e91b`, versi `2026-12-08T07:14:09Z`.
- Installer: self-contained single-file. Angka rilis terkini ada di bagian Rilis di bawah dan di `ECOSYSTEM.md`.
- `verify_release_sync.py` memeriksa aturan isi tambahan: tidak ada bagian kosong, semua lagu mulai dengan judul, tanpa anotasi kurung, chord, atau baris angka, dan tidak ada blok lebih dari 2 baris.

## Perbaikan 3.4

- Inject: snapshot `Libraries\Library`, `Libraries\LibraryData`, dan `Playlists\Library` dibuat ke folder `BanklycsBackups` di profil ProPresenter sebelum berkas profil disentuh. Pemulihan tersedia dari Settings bagian Backup ProPresenter setelah ProPresenter ditutup; pemulihan membuat snapshot baru terlebih dulu sehingga dapat dibatalkan.
- Penulisan metadata yang identik dengan isi disk dilewati dan UUID playlist/item deterministik, sehingga inject ulang tidak memicu ProPresenter memuat ulang library atau playlist. Registrasi library mempertahankan semua library lain yang sudah terdaftar secara verbatim.
- Uji nyata dengan ProPresenter 20.0.0.34: inject saat terbuka menghasilkan playlist dan slide yang benar dan ProPresenter tetap responsif; profil uji dikembalikan dari salinan manual dan hashnya cocok.

## Perbaikan 3.5

- Selain snapshot `BanklycsBackups` dari 3.4, setiap berkas profil yang disentuh inject kini punya salinan bergulir di samping berkas aslinya: `Libraries\Library.bak`, `Libraries\LibraryData.bak`, dan `Playlists\Library.bak`. Sebelum inject menimpa berkas lagu di `Libraries\Banks\*.pro`, versi sebelumnya disimpan sebagai `*.pro.bak`. Rollback manual cukup dengan rename: tutup ProPresenter, rename file `.bak` kembali ke nama aslinya (timpa file yang rusak), lalu buka ProPresenter. Bila berkas aslinya belum ada, `.bak` yang basi ikut dihapus agar tidak membangkitkan data lama.
- Penyalinan berkas lagu hasil kompilasi ke Banks kini memakai tulis atomik yang sama dengan metadata, bukan salin langsung.

## Perbaikan 3.6

- Toolbar: label tab kategori diseragamkan ke kode katalog (ALL, ID, EN, KJ, PKJ, NKB, KK, BE, KLIK, NNBT, JAWA) dengan JAWA paling kanan. Sebelumnya tab JAWA terpotong hilang pada jendela 1366px dan di bawahnya karena kotak pencarian se-fixed sidebar dan label Indonesia/English yang panjang. Toolbar kini satu baris di semua lebar: pencarian menyusut, tombol Pengaturan/Tentang menjadi ikon saja di bawah 1240px, tab mengecil di bawah 1240px, dan jendela aplikasi punya ukuran minimum 1024x640 (`MainWindow.xaml`).
- Preview slide: `fitSlideTexts` di `app.js` menyusutkan teks sampai pas di kotak 16:9 (termasuk mengukur strip nomor). Katalog punya baris lirik sangat panjang (satu lagu JAWA berisi baris 661 karakter, maksimum katalog 3.386 karakter); sebelumnya teksnya meluap dan menimpa strip. Perilaku ini meniru auto-fit ProPresenter, data katalog tidak diubah.
- Bahasa antarmuka diseragamkan: Pengaturan, Tentang, Tambah ke Playlist, Salin WA, Bersihkan, Batal, Simpan, judul dan isi modal inject, serta semua toast utama. Tombol hapus pencarian hanya tampil saat ada teks. Tag kategori baris lagu selebar tetap, glow hover tombol dihapus, preview tema Settings diperkecil (lebar 64%) terpusat.
- Uji computer use pada aplikasi desktop staging 3.6: tab JAWA memfilter 752 lagu, pencarian dan tombol bersihkan bekerja, slide lagu baris panjang pas di kotak, inject GUI ke profil nyata membentuk `Library.bak`, `LibraryData.bak`, `Playlists\Library.bak`, berkas Banks, dan snapshot `BanklycsBackups`; profil kemudian dikembalikan dari salinan dan hash cocok. Tampilan 1024x640 juga diverifikasi: semua tab tampil.

## Perbaikan 3.7

- Tampilan lirik: baris yang tersimpan serba huruf besar kini menjadi title case saat proyeksi (`Program.ToDisplayCase` di `engine/Program.cs`, diterapkan pada satu-satunya parser `ParseLyricContent` sehingga preview dan hasil kompilasi `.pro` sama). Baris yang sudah bercampur huruf besar kecil tetap verbatim. Byte database katalog tidak diubah.
- Dua tema lirik bawaan dipertahankan berbeda fontnya: `Lyric - Praise` memakai CMGSans-Bold, `Lyric - Worship` memakai Times, pada preview maupun berkas `.pro`. Teks contoh preview tema di Pengaturan diubah ke title case agar konsisten.
- TDD: suite baru `tools/test_display_case.py` ditulis sebelum kode produksi (RED terkonfirmasi pada preview dan kompilasi ALL CAPS), lalu GREEN 5/5.
- Uji computer use pada aplikasi desktop staging 3.7 dan ProPresenter 20.0.0.34 nyata: lagu ALL CAPS "Above All Else" tampil title case pada preview kedua tema; inject GUI dua kali (Worship lalu Praise) menghasilkan `.pro` CMGSans dan `.pro.bak` Times, keduanya title case; playlist dibuka di ProPresenter nyata dan slide tampil title case dengan benar, ProPresenter tetap responsif; profil kemudian dikembalikan dari salinan manual dan hash cocok, berkas uji Banks dan snapshot dihapus.

## Perbaikan 3.8

- Playlist: checkbox "Buat/ganti playlist" di header daftar playlist. Dimatikan berarti INJECT hanya mengompilasi lagu ke library Banks tanpa membuat atau mengubah playlist. Mesin sudah mendukung mode compile-only lewat nama playlist kosong; 3.8 mengeksposnya di UI, menonaktifkan input nama, menyimpan pilihan antar sesi, dan membedakan teks modal hasil inject (dengan playlist atau tanpa playlist beserta petunjuk drag dari Banks).
- Alur operator lagu dadakan: inject tanpa playlist, lalu drag lagu dari Banks ke playlist manual di ProPresenter. Tidak ada risiko playlist yang sedang dipakai ditulis ulang.
- Teks kosong daftar playlist dan konfirmasi pengosongan playlist kini berbahasa Indonesia.
- TDD: regression test kontrak inject untuk compile-only (tidak membuat atau menulis ulang playlist) dan untuk nama playlist sama (ganti isi, tanpa duplikasi, playlist lain dipertahankan), ditambah assertion Playwright untuk toggle dan modal compile-only.

## Perbaikan 3.9

- Audit antislop mode AFTER (`anti-slop/audit-001-2026-12-09.md`, 13 temuan) dikerjakan seluruhnya atas persetujuan pemilik; tindak lanjut tertulis di `anti-slop/audit-001-tindaklanjut.md`.
- Kontras R-25: hover bahaya memakai `--pro-red-hover: #d92d20` (putih di atasnya 4,83:1 terukur), menggantikan `#ff453a` (3,41:1) pada `.pro-mini-btn-del:hover` dan `.settings-pill-btn-danger:hover`.
- Sentuh R-03: tombol mini rundown, tombol tambah baris, dan tombol bersih pencarian minimum 44px; baris lagu dan playlist minimum 48px.
- Teks R-02: seluruh sisa Inggris yang terlihat pengguna diterjemahkan (tooltip `title=`, loading `Searching Library...` dan `Compiling...`, label `App Scale` dan `Default Theme`, tombol `Install Font`, tag `Auto-Detected`, badge dan peran Tentang, judul tab EN menjadi `Inggris`). Dialog Tentang kehilangan klaim tanpa bukti `< 1 ms` dan label Inggrisnya; statistik kini dua angka dinamis dari `/api/status` (total lagu, ukuran database) plus fakta statis 10 kategori dan Pro7.
- Semantik R-39: h1 `.sr-only` Banklycs di header. Foto penulis dapat width/height 72. Media query `prefers-reduced-motion` mematikan transisi dekoratif.
- Visual: glow thumb slider dan foto penulis dihapus (R-13). Token `--pro-cyan` diganti `--pro-blue-soft: #5eb1ff` (teks kecil 6,81:1 di atas `#242424`); ikon folder dan playlist biru lembut; oranye chrome dekoratif (badge nilai skala, tombol pill, handle Tentang, sakelar, bingkai foto) diganti biru atau netral, oranye dipertahankan hanya untuk badge kategori READY dan status peringatan. Kelas `pro-badge-cyan` diganti `pro-badge-blue`. Panah keluar ditambahkan pada tautan pill Buka Portal Unduhan agar konsisten dengan dua kartu tautan. Hover `.pro-playlist-row` dihapus. Komentar alasan label INJECT kapital ditambahkan di `.pro-btn-primary`.
- Arah desain dicatat di `DESIGN.md` baru (repo aplikasi sebelumnya tidak punya): konsol gelap untuk ruangan proyeksi, dial ENERGY 1 / RHYTHM 1 / MOTION 1, satu aksen chrome biru.

## Perbaikan 4.0

- Loop presisi visual atas 3.9 berdasarkan tangkapan computer use aplikasi nyata pada 1920px dan 1024x640, plus toast. Temuan dan perbaikan: tinggi kontrol toolbar tidak seragam (pencarian 46px lawan tab 26px dan tombol 38px), kini kelimanya terukur tepat 44px (tab memakai flex tengah, pencarian `calc(36px * skala)` minimum 44px).
- Kontrol Pengaturan minimum 44px seluruhnya: `.settings-pill-btn`, `.settings-stepper-btn`, `.settings-select`.
- Judul slide BLANK pada preview: `.slide-text-blank` kini putih tegas sebesar lirik (`4.64cqw`, berat 700, tanpa italic), dan `.pro-slide-card.blank-card` berbatas solid. Sebelumnya kecil miring abu dengan batas putus-putus.
- `--slide-min-width` 280px menjadi 320px (berskala): grid slide 3 kolom pada lebar penuh.
- Catatan Backup dan Proteksi di Pengaturan dipangkas menjadi 1-2 kalimat. Placeholder pencarian menjadi `Cari lagu atau artis` agar muat pada sidebar 1024px. `showSettings` mereset `scrollTop` badan dialog setelah fokus otomatis (fokus ke tombol Simpan menggulung ke bawah; reset kedua setelah `openDialog` memperbaikinya, terverifikasi Playwright scrollTop kembali 0). Padding bawah `.settings-body` 26px menjadi 14px (berskala).

## Bukti verifikasi

- `dotnet build desktop/Banklycs.App.csproj -c Release -r win-x64`: 0 warning, 0 error.
- `python -m unittest tools.test_normalize_db tools.test_verify_release_sync tools.test_inject_contract tools.test_display_case`: 42 test lulus, termasuk test kontrak `.bak` bergulir, test compile-only, test ganti isi playlist, dan suite display-case 3.7.
- `python tools/engine_scenarios.py`: 73/73 lulus. Probe adversarial: 39/39 lulus. Skenario database: 24/24 lulus.
- `python database/ingest/normalize_db.py --dry`: 0 baris berubah (idempoten).
- `python tools/verify_app_e2e.py`: lulus, termasuk Playwright di 1000/1280/1366/1440 px dengan 0 error konsol pada aplikasi staging 4.0. Test ini kini juga menegaskan tab JAWA (tab terakhir) berada penuh di dalam viewport pada setiap lebar uji.
- `python tools/verify_release_sync.py`: PASS (semua angka banklycs-portal cocok, versi csproj, server, dan iss sama-sama 4.0).
- Audit penuh lewat gate rilis: judul hilang 0, bagian kosong 0, baris sampah 0, marker berhias 0, blok lebih dari 2 baris 0, bagian selain BLANK yang lebih dari 2 baris 0.

## Rilis

- Tag `v4.0.0` dan GitHub Release `v4.0.0`, disalin ke origin, codeberg, dan github.
- Aset: `Banklycs-Setup-4.0.0.exe` (121.834.893 byte, SHA-256 `03aaf09019798476709242c9745c29acf95c7ec1445c51d76975b761d5e525dd`) dan `database_2026-12-08_07-14-09.db` (146.845.696 byte), hash cocok dengan manifest dan `release.js`.

## Langkah setelah rilis

1. Deploy portal ke `zzdree.my.id/banklycs/` karena tautan langsung menunjuk ke aset `v4.0.0`.
2. Posting Threads dan Telegram menunggu teks final dan kredensial dari pemilik.
3. Jalankan `verify_release_sync.py` lagi setelah deploy untuk memastikan tautan aset hidup.

## Batas

- Installer belum diuji pada mesin tanpa WebView2 Runtime. WebView2 Evergreen Runtime tetap prasyarat Windows 10/11.
- Aktivasi single-instance, pemulihan tray, dan impor oleh ProPresenter nyata tidak diulang pada audit ini.
- Jangan menyentuh data ProPresenter pengguna di `C:\Users\andre\OneDrive\Documents\ProPresenter` tanpa sandbox dan izin.
