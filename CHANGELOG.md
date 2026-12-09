# Changelog

Semua perubahan penting Banklycs dicatat di berkas ini. Format mengikuti [Keep a Changelog](https://keepachangelog.com/) dan proyek memakai semver dengan aturan minor berhenti di x.9, rilis berikutnya menaikkan major (2.9 menjadi 3.0). Tidak ada versi x.10.

## [4.0.0] - 2026-12-09

### Perapihan Presisi UI

- Pass-loop visual atas seluruh layar pada aplikasi nyata (1920px dan 1024px): semua kontrol di toolbar kini tinggi yang sama persis 44px (kotak pencarian, tab kategori, Pengaturan, Tentang, INJECT, dan Tambah ke Playlist), diukur langsung dari layout. Sebelumnya kotak pencarian lebih tinggi dari tombol tetangganya.
- Kontrol Pengaturan diseragamkan ke minimum 44px: tombol pill (Buka Folder, Periksa Sekarang, Pulihkan, Bersihkan Banks), tombol stepper skala A- dan A+, dan dropdown tema.
- Judul slide kosong pada preview kini sebesar teks lirik biasa, putih tegas tanpa italic, dan berbatas solid. Sebelumnya kecil, miring, abu-abu, dan berbatas putus-putus sehingga terbaca seperti sisa.
- Kartu slide diperbesar (lebar minimum 320px berskala): pada lebar penuh kini tampil 3 kolom, teks lebih terbaca.
- Catatan Pengaturan dipangkas menjadi satu sampai dua kalimat pendek. Placeholder pencarian dipersingkat agar tidak terpotong pada jendela 1024px. Dialog Pengaturan kini selalu terbuka dari posisi gulir paling atas.
- Database tidak berubah dari 3.9: 54.204 lagu, 146.845.696 byte, SHA-256 `758e432498ea251220535620c32aa51d065d3abdfabd0a62db6341d2bd25e91b`. Manifest hanya memperbarui tag unduhan ke `v4.0.0`.
- Installer 4.0.0: 121.834.893 byte, SHA-256 `03aaf09019798476709242c9745c29acf95c7ec1445c51d76975b761d5e525dd`.

### Tes

- Pengukuran layout Playwright: tinggi kelima kontrol toolbar sama-sama 44px, dan `scrollTop` badan Pengaturan kembali 0 setelah ditutup dan dibuka lagi.
- `verify_app_e2e.py` lulus pada aplikasi 4.0 (Playwright 1000/1280/1366/1440px, 0 error konsol).
- Verifikasi computer use pada aplikasi terpasang 4.0: layar utama, pencarian dan preview, Pengaturan, Tentang, keadaan kosong, dan ukuran jendela 1024x640.

## [3.9.0] - 2026-12-09

### Audit Antislop UI

- Seluruh 13 temuan audit antislop (`anti-slop/audit-001-2026-12-09.md`) diperbaiki, dengan laporan tindak lanjut di `anti-slop/audit-001-tindaklanjut.md`.
- Kontras: hover merah bahaya (tombol hapus rundown dan tombol Bersihkan Banks) kini memakai `#d92d20`, putih di atasnya terukur 4,83:1 dan lulus AA, sebelumnya `#ff453a` hanya 3,41:1.
- Target sentuh: tombol mini rundown, tombol tambah pada baris lagu, dan tombol bersih pencarian kini minimum 44px, baris lagu dan playlist minimum 48px.
- Teks: sisa bahasa Inggris diterjemahkan ke Bahasa Indonesia (tooltip baris lagu dan rundown, `Mencari di Library...`, `Mengompilasi...`, `Skala Aplikasi`, `Tema Bawaan`, `Pasang Font`, `Terdeteksi Otomatis`, label statistik Tentang). Klaim performa tanpa pengukuran `< 1 ms` pada dialog Tentang dihapus; statistik kini angka nyata dari status engine (total lagu dan ukuran database) ditambah fakta statis 10 kategori dan target Pro7.
- Semantik: ditambahkan h1 khusus pembaca layar.
- Visual: glow dekoratif pada thumb slider dan foto penulis dihapus. Aksen chrome disatukan ke biru (sian lama diganti biru lembut `#5eb1ff`, terukur 6,81:1 untuk teks kecil); oranye kini hanya untuk badge kategori aktif dan status peringatan. Panah keluar konsisten pada semua tautan eksternal, hover baris playlist yang tidak bisa diklik dihapus, foto penulis mendapat atribut dimensi, dan `prefers-reduced-motion` kini dihormati.
- Alasan label `INJECT` yang kapital dicatat di komentar CSS, dan arah desain aplikasi (identitas, palet, dial) dicatat di `DESIGN.md` baru.
- Database tidak berubah dari 3.8: 54.204 lagu, 146.845.696 byte, SHA-256 `758e432498ea251220535620c32aa51d065d3abdfabd0a62db6341d2bd25e91b`. Manifest hanya memperbarui tag unduhan ke `v3.9.0`.
- Installer 3.9.0: 121.834.722 byte, SHA-256 `977ffb0ca3970d28b953c29734449801cad89473f9eeec188d9f49208e87125d`.

### Tes

- `verify_app_e2e.py` lulus pada aplikasi 3.9 (Playwright 1000/1280/1366/1440px, 0 error konsol), termasuk screenshot manual 1920px untuk layar utama, Pengaturan, dan Tentang.
- Pengukuran kontras ulang memakai skrip resmi skill antislop-human untuk pasangan warna yang berubah.

## [3.8.0] - 2026-12-08

### Playlist

- Checkbox baru "Buat/ganti playlist" di header daftar playlist. Bila dimatikan, INJECT hanya mengompilasi lagu ke library Banks dan tidak membuat atau mengubah playlist apa pun. Ini alur aman untuk lagu dadakan: inject, lalu drag lagu dari Banks ke playlist yang sudah dibuat manual di ProPresenter.
- Input nama playlist otomatis nonaktif saat checkbox dimatikan, dan pilihannya tersimpan antar sesi.
- Modal hasil inject membedakan kedua mode: dengan playlist, atau tanpa playlist dengan petunjuk drag dari library Banks.
- Teks kosong daftar playlist dan konfirmasi pengosongan playlist kini berbahasa Indonesia.
- Database tidak berubah dari 3.7: 54.204 lagu, 146.845.696 byte, SHA-256 `758e432498ea251220535620c32aa51d065d3abdfabd0a62db6341d2bd25e91b`. Manifest hanya memperbarui tag unduhan ke `v3.8.0`.
- Installer 3.8.0: 121.836.387 byte, SHA-256 `c3bdef39a2ae770148b65d153b8238907472e9721dc15663bdfcddf2a59879d2`.

### Tes

- Test kontrak inject baru: inject tanpa nama playlist mengompilasi lagu ke Banks tanpa membuat atau menulis ulang playlist.
- Test kontrak inject baru: inject dengan nama playlist yang sama mengganti isi playlist, tidak menduplikasi playlist dan tidak menumpuk item lama; playlist dengan nama lain dipertahankan.
- Playwright: checkbox aktif secara default, menonaktifkan input nama saat dimatikan, dan inject tanpa playlist menampilkan modal dengan petunjuk library Banks.

## [3.7.0] - 2026-12-08

### Tampilan Lirik

- Baris lirik yang tersimpan serba huruf besar kini ditampilkan title case saat proyeksi, misalnya `KAU ALLAH YANG BESAR` menjadi `Kau Allah Yang Besar` dan `AJAIB PERKASA KAU TUHAN` menjadi `Ajaib Perkasa Kau Tuhan`. Baris yang sudah bercampur huruf besar kecil tetap apa adanya. Perubahan ini terjadi pada satu parser yang dipakai bersama oleh preview dan hasil kompilasi ke `.pro`, sehingga tidak ada perbedaan antara preview di Banklycs dan slide di ProPresenter.
- Byte database katalog tidak diubah; 54.204 lagu, 146.845.696 byte, SHA-256 `758e432498ea251220535620c32aa51d065d3abdfabd0a62db6341d2bd25e91b`. Manifest hanya memperbarui tag unduhan ke `v3.7.0`.
- Dua tema lirik bawaan tetap berbeda fontnya: `Lyric - Praise` memakai CMGSans-Bold dan `Lyric - Worship` memakai Times. Contoh teks pada preview tema di Pengaturan kini juga memakai bentuk title case.
- Installer 3.7.0: 121.832.213 byte, SHA-256 `23b101305f8eb18cac33d0d5ce84196c899224a570fea9afc0ea2e24b6cfdccc`.

### Tes

- Suite TDD baru `tools/test_display_case.py` (5 pengujian): preview men-title-case baris ALL CAPS nyata dari katalog, baris campuran tetap verbatim, `.pro` hasil kompilasi men-title-case baris ALL CAPS dan mempertahankan baris campuran, serta kedua tema bawaan memakai font berbeda.
- Uji computer use pada aplikasi desktop nyata dan ProPresenter 20.0.0.34 nyata: inject lagu yang sama dua kali, pertama dengan tema Worship lalu Praise. Berkas `.pro` kini berisi CMGSans dan `.pro.bak` berisi Times, keduanya title case. Slide dibuka di ProPresenter nyata dan tampil title case dengan benar, ProPresenter tetap responsif, lalu profil dikembalikan dari salinan manual dan hashnya cocok.

## [3.6.0] - 2026-12-08

### Perbaikan & Perapihan Antarmuka

- Tab kategori kini memakai kode katalog yang konsisten (ALL, ID, EN, KJ, PKJ, NKB, KK, BE, KLIK, NNBT, JAWA) dengan JAWA di ujung kanan. Sebelumnya tab JAWA terpotong hilang pada lebar jendela 1366px dan di bawahnya, dan labelnya campur antara kata penuh dan singkatan.
- Toolbar tetap satu baris pada semua lebar yang didukung: kotak pencarian menyusut bila sempit, tombol Pengaturan dan Tentang menjadi ikon saja pada lebar di bawah 1240px, dan ukuran minimum jendela aplikasi kini 1024x640.
- Teks slide pada preview kini menyusut pas ke kotak slidenya, meniru auto-fit ProPresenter. Lagu dengan satu baris lirik sangat panjang tidak lagi meluap keluar kotak dan menimpa strip nomor slide.
- Bahasa antarmuka diseragamkan ke Bahasa Indonesia (Pengaturan, Tentang, Tambah ke Playlist, Salin WA, Bersihkan, Batal, Simpan, pesan toast dan modal inject).
- Tombol hapus pencarian hanya tampil saat ada teks di kotak pencarian, tag kategori pada baris lagu punya lebar seragam, glow pada hover tombol dihapus, dan preview tema di Pengaturan diperkecil agar kartu lain lebih mudah dijangkau.
- Database tidak berubah dari 3.5: 54.204 lagu, 146.845.696 byte, SHA-256 `758e432498ea251220535620c32aa51d065d3abdfabd0a62db6341d2bd25e91b`.
- Installer 3.6.0: 121.816.027 byte, SHA-256 `bb4e13f0bf0f895a7a8c5ee2b3324e30eeebb57ec0ec884e760c9d251d75f613`.

### Tes

- `verify_app_e2e.py` kini menegaskan tab JAWA terlihat penuh di dalam viewport pada semua lebar uji (1000 sampai 1440px).
- Uji computer use pada aplikasi desktop nyata: filter tab JAWA (752 lagu), pencarian dan tombol bersihkan, preview slide lagu dengan baris 661 karakter, tambah ke playlist, inject GUI ke profil ProPresenter nyata (file `.bak` dan snapshot backup terbentuk benar, profil kemudian dikembalikan dan hashnya cocok), serta tampilan pada jendela 1024px.

## [3.5.0] - 2026-12-08

### Keamanan & Perbaikan

- Selain snapshot `BanklycsBackups` dari 3.4, setiap berkas profil yang disentuh inject kini punya salinan bergulir di samping berkas aslinya: `Libraries\Library.bak`, `Libraries\LibraryData.bak`, dan `Playlists\Library.bak`. Sebelum inject menimpa berkas lagu di `Libraries\Banks` (`*.pro`), versi sebelumnya disimpan sebagai `*.pro.bak`.
- Rollback manual tanpa membuka aplikasi: tutup ProPresenter, rename file `.bak` kembali ke nama aslinya, lalu buka ProPresenter. Bila berkas aslinya tidak ada, `.bak` yang basi ikut dihapus agar data lama tidak bangkit lagi.
- Penyalinan berkas lagu hasil kompilasi ke Banks kini memakai tulis atomik yang sama dengan metadata.
- URL database pada `db_manifest.json` dan tautan portal kini memakai tag rilis penuh `v3.5.0`. Bentuk lama `v3.5` semacam itu membalas 404 di GitHub.
- Database tidak berubah dari 3.4: 54.204 lagu, 146.845.696 byte, SHA-256 `758e432498ea251220535620c32aa51d065d3abdfabd0a62db6341d2bd25e91b`.
- Installer 3.5.0: 121.814.428 byte, SHA-256 `dbc95d7ef2160ee24a5d6c52fe242c88a86c81e3cace244028405e245037404c`.

### Tes

- Test kontrak inject baru: inject menulis salinan bergulir `.bak` untuk metadata `Libraries\Library`, `Playlists\Library`, dan berkas lagu Banks, masing-masing berisi byte sebelum inject berikutnya.

## [3.4.0] - 2026-12-08

### Keamanan & Perbaikan

- Sebelum inject, Banklycs kini membuat snapshot `Libraries\Library`, `Libraries\LibraryData`, dan `Playlists\Library` ke folder `BanklycsBackups` di profil ProPresenter. Snapshot pertama pada profil baru mencatat berkas yang belum ada, sehingga pemulihan juga dapat membatalkan registrasi pertama.
- Snapshot dapat dipulihkan dari Settings (bagian Backup ProPresenter) setelah menutup ProPresenter. Pemulihan membuat snapshot tambahan dari keadaan saat itu, sehingga pemulihan dapat dibatalkan lagi.
- Penulisan metadata yang isinya identik dengan berkas di disk kini dilewati, dan UUID playlist serta itemnya deterministik. Inject ulang dengan isi yang sama tidak lagi menulis ulang metadata dan tidak memicu ProPresenter memuat ulang library atau playlist.
- Registrasi library mempertahankan semua library lain yang sudah terdaftar di metadata ProPresenter, termasuk bila folder library tersebut sudah tidak ditemukan.
- Database tidak berubah dari 3.3: 54.204 lagu, 146.845.696 byte, SHA-256 `758e432498ea251220535620c32aa51d065d3abdfabd0a62db6341d2bd25e91b`.
- Installer 3.4.0: 121.812.435 byte, SHA-256 `4e71bbf8ede420cbf60ed2202feae79cbe03f1082e01dced70cb919f36d9a1a7`.

### Tes

- Test kontrak inject baru: snapshot backup dibuat sebelum inject, pemulihan membatalkan metadata hasil inject pertama, dan inject ulang identik tidak menulis ulang metadata.
- Uji computer-use dengan ProPresenter 20.0.0.34 nyata: inject saat ProPresenter terbuka menghasilkan playlist dan slide yang tampil benar, ProPresenter tetap responsif, dan profil uji dikembalikan dari salinan manual.

## [3.3.0] - 2026-12-08

### Database

- Audit penuh tanpa sampel pada seluruh 54.204 lagu: blok slide yang melebihi 2 baris berjumlah 0, dan setiap bagian lagu kini maksimal 2 baris lirik. Bagian yang lebih panjang dipecah dengan mengulang headernya (481.270 pemecahan pada 49.091 lagu). Slide judul `BLANK` tidak ikut dipecah dengan mengulang headernya. Pada 23 lagu sebagian besar lirik berada di bawah `BLANK` karena tidak ada penanda bagian; teks tersebut sudah terpisah oleh baris kosong sehingga tidak ada blok maupun slide hasil proyeksi yang melebihi 2 baris.
- `verify_release_sync.py` kini memeriksa aturan bagian: bagian selain `BLANK` yang melebihi 2 baris membuat pemeriksaan gagal.
- Database baru: 146.845.696 byte, SHA-256 `758e432498ea251220535620c32aa51d065d3abdfabd0a62db6341d2bd25e91b`. Jumlah lagu tetap 54.204; tidak ada lagu yang dihapus atau diubah identitasnya.
- Installer 3.3.0: 121.811.986 byte, SHA-256 `330adeedc04a24e97a2be7c1dfe31d6165318d29a76b3fe18edc890d38a47f71`.

### Tes

- `normalize_db.py --dry` setelah migrasi melaporkan 0 baris berubah (idempoten).
- Audit tabel penuh: 0 bagian non-BLANK melebihi 2 baris, 0 blok slide melebihi 2 baris, 0 lagu tanpa slide judul.

## [3.2.0] - 2026-12-08

### Perbaikan

- Bug inject di komputer baru: library `Banks` kini didaftarkan ke metadata ProPresenter (`Libraries\Library`) saat aplikasi dibuka dan sebelum playlist dibuat. Sebelum perbaikan ini, inject melaporkan sukses tetapi lagu tidak pernah muncul di ProPresenter pada profil yang belum pernah menjalankan compile batch.
- Deteksi folder ProPresenter diperluas: kandidat kini mencakup `OneDriveConsumer` dan nama folder Documents terlokalisasi (Dokumen, Documentos, Dokumente, Documenti) lewat daftar kandidat, bukan dua jalur tetap.
- `verify_release_sync.py` dan suite skenario kini memeriksa registrasi library Banks.

### Tes

- Regresi baru `test_fresh_propresenter_registers_banks_library`: profil ProPresenter kosong kini menghasilkan metadata library yang memuat Banks.
- Uji computer-use pada aplikasi desktop: pencarian, pemilihan lagu, dan inject lewat UI pada profil kosong menghasilkan metadata library, berkas `.pro`, playlist, dan tema yang lengkap.

## [3.1.0] - 2026-12-08

### Keamanan

- WebView2: navigasi dalam jendela hanya boleh menargetkan engine lokal (`127.0.0.1:<port>`); tautan keluar http/https dibuka di browser sistem, skema lain ditolak. Popup hanya meneruskan skema http/https.
- Pesan web halaman dimatikan (`IsWebMessageEnabled=false`); host object tidak pernah didaftarkan.
- Respons JSON engine kini menyertakan `X-Content-Type-Options: nosniff` dan `Cache-Control: no-store`.
- Unduhan database memverifikasi URI final tetap HTTPS setelah redirect.
- `ExportTxt` membuang komponen direktori dari nama berkas katalog sebelum menulis.
- Teks versi pada panel pembaruan UI di-escape sebelum masuk `innerHTML`.

### Performa

- Pemeriksaan update aplikasi dan manifest database di-cache 5 menit di memori agar tidak menghabiskan anggaran API GitHub tanpa autentikasi.

### Perbaikan

- Migrasi normalisasi: deteksi baris berubah kini byte-accurate sehingga dry-run bersih benar-benar melaporkan 0 baris.
- E2E: asersi versi membandingkan `(major, minor)` agar lolos pada 3.0.

### Tes

- `tools/engine_scenarios.py`: 72 skenario engine (guard, inject, CORS, traversal, konkurensi).
- Probe adversarial: 39/39 lulus (origin, SQLi sebagai string biasa, traversal, tipe kacau, batch).
- Database: 24 skenario seluruh tabel lulus, FTS `integrity-check` sehat pada salinan.
- UI: 23 skenario Playwright lulus termasuk axe tanpa pelanggaran critical/serious.

## [3.0.0] - 2026-12-08

### Database

- Aturan slide diterapkan penuh ke 54.204 lagu: slide pertama selalu judul, setiap blok maksimal 2 baris (348.470 pemisah blok dimasukkan), tanpa bagian kosong dan tanpa baris notasi.
- Audit ulang seluruh tabel setelah migrasi: semua kategori pelanggaran nol.

### Engine

- Sintesis slide judul otomatis saat katalog lama tidak memuat grup BLANK.
- Baris notasi (chord, angka, anotasi kurung, token cue, panah panggung) dilewati, tidak ditayangkan.

## [2.9.0] - 2026-12-07

### Database

- Slide judul ditambahkan ke 30.959 lagu EN dan JAWA yang sebelumnya langsung mulai dari VERSE 1.
- 33.452 header placeholder kosong dan 2.786 baris sampah dibersihkan.
- Header Spanyol (Verso/Coro/Puente/Estribillo) dinormalisasi ke kind Inggris.

### Engine

- Parser kanonis menerima marker berhias (`Chorus:`, `[Verse 2]`, `(Pre-Chorus)`, `Verse2`, `TAG 1`) dan delimiter tak berpasangan.
- BAIT/REFF dipetakan ke Verse/Chorus beserta warnanya.
- CORS memakai perbandingan host persis; `localhost.evil.com` ditolak.
- Update database memvalidasi ukuran, mematok URL unduhan ke rilis resmi, memeriksa `quick_check`, dan rollback ke `.bak` bila katalog kosong.

## [2.8.0] - 2026-12-07

### Engine dan database

- Normalisasi marker gelombang pertama dan kedua, journal mode DELETE dengan `application_id=BKLY`, `ANALYZE`, `VACUUM`, optimasi FTS.
- Installer self-contained single-file menggantikan aset 2.7 yang ternyata framework-dependent.
- `verify_release_sync.py` memeriksa kebersihan database dan kesesuaian angka portal.
