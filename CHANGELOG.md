# Changelog

Semua perubahan penting Banklycs dicatat di berkas ini. Format mengikuti [Keep a Changelog](https://keepachangelog.com/) dan proyek memakai semver dengan aturan minor berhenti di x.9, rilis berikutnya menaikkan major (2.9 menjadi 3.0). Tidak ada versi x.10.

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
