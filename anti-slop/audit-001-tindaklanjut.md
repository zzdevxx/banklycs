# Audit Antislop 001: tindak lanjut

Tanggal: 2026-12-09
Audit: `audit-001-2026-12-09.md` (13 temuan)
Keputusan pemilik: kerjakan semua nomor. Rilis: Banklycs 3.9.0.

## Status per nomor

| Nomor | Aturan | Status | Bukti |
|:---|:---|:---|:---|
| 1 | R-25 kontras hover bahaya | Selesai | Token baru `--pro-red-hover: #d92d20`; putih di atasnya 4.83:1 terukur memakai contrast-check.py antislop-human. Dipakai `.pro-mini-btn-del:hover` dan `.settings-pill-btn-danger:hover`. |
| 2 | R-03 target sentuh 44px | Selesai | Tombol mini, tombol tambah baris, dan tombol bersih pencarian minimum 44px (basis `calc(30px * skala)`); baris lagu dan playlist minimum 48px. Baris terlihat lebih tinggi pada screenshot 1920px, layout tetap utuh. |
| 3 | R-02 teks campur Inggris | Selesai | Diterjemahkan: `Mencari di Library...`, `Mengompilasi...`, tooltip Tambah ke Playlist, Naikkan, Turunkan, Hapus, Salin rundown untuk WhatsApp, Kosongkan rundown, Tutup (Esc) dan aria Tutup Pengaturan/Tentang, `Skala Aplikasi`, `Tema Bawaan (ProPresenter 7)`, `Pasang Font`, `Terdeteksi Otomatis`, `Tentang Pembuat`, tab EN tooltip `Inggris`, aria sidebar dan kanvas slide. Dialog Tentang: klaim `< 1 ms` dihapus, statistik kini Total Lagu dan Ukuran Database dinamis dari `/api/status` plus 10 Kategori Lagu dan Pro7 Target Presentasi; badge `Pembuat & Pemelihara`; catatan lisensi berbahasa Indonesia. Scan ulang: nol sisa pada string pengguna (sisa kata Inggris hanya di komentar kode HTML). |
| 4 | R-39 h1 hilang | Selesai | `<h1 class="sr-only">Banklycs</h1>` sebagai anak pertama header. |
| 5 | R-13 glow dekoratif | Selesai | Box-shadow thumb slider dan foto penulis dihapus. Sisa satu-satunya pola `0 0 0 1px` adalah ring biru 1px hover kartu slide setara border, bukan glow (blur 0). |
| 6 | R-29 aksen berlebih | Selesai | Token `--pro-cyan` diganti `--pro-blue-soft: #5eb1ff` (6.81:1 di atas `#242424`, 7.47:1 di atas `#1c1c1c`); kelas `pro-badge-blue`; ikon folder dan playlist biru lembut; badge nilai skala, tombol pill, handle Tentang, tombol aksen unduhan, dan sakelar memakai biru. Oranye dipertahankan hanya untuk badge kategori READY dan status peringatan (tag warning, status modal warn), yang merupakan warna status fungsional, bukan aksen chrome. |
| 7 | R-08 panah tidak konsisten | Selesai | Panah keluar ditambahkan pada tautan pill Buka Portal Unduhan di Pengaturan; dua kartu tautan Tentang sudah berpana. Ketiga tautan eksternal kini berpana. |
| 8 | R-27 keadaan ringkas | Selesai | Keadaan kosong dan gagal kini menyebut langkah berikutnya: playlist kosong menyebut cara menambah, tidak cocok menyebut kata kunci lain atau bersihkan pencarian, gagal memuat lagu menyebut kategori lain atau muat ulang, gagal slide menyebut pilih lagu lain atau periksa di ProPresenter. |
| 9 | R-39 hover baris playlist | Selesai | Aturan `.pro-playlist-row:hover` dihapus. |
| 10 | R-40 dimensi foto | Selesai | `<img author.jpg>` mendapat `width="72" height="72"`; wadah tetap 72px berskala. |
| 11 | R-39 reduced motion | Selesai | Media query `prefers-reduced-motion: reduce` di akhir `style.css` mematikan transition, animation, dan smooth scroll. |
| 12 | R-06 label INJECT kapital | Selesai (dipertahankan dengan alasan) | Label kapital dipertahankan sebagai kata kerja tunggal aksi utama; alasannya dicatat di komentar CSS `.pro-btn-primary`. |
| 13 | R-37 arah desain tertulis | Selesai | `DESIGN.md` baru di root repo banklycs: identitas konsol gelap ruang proyeksi, dial ENERGY 1 / RHYTHM 1 / MOTION 1, aturan palet, tipografi, bentuk, dan bahasa. |

## Delivery Gate (mode AFTER, laporan penuh)

### Blok 1: Hard Gate

- R-02 em dash: PASS, 0 di `app/` (scan ulang) dan 0 baris em dash baru pada diff kedua repo.
- R-03 responsif: PASS, Playwright 1000/1280/1366/1440px tanpa luapan, tab JAWA penuh di viewport; target sentuh kini minimum 44px (temuan 2 selesai).
- R-17 angka: PASS, statistik Tentang dibaca dari `/api/status` (54.204 lagu, 146,85 MB pada screenshot), klaim `< 1 ms` dihapus.
- R-18 testimoni: PASS, tidak ada.
- R-23 aset: PASS, foto penulis adalah foto asli pemilik yang memang dipasok untuk Tentang.
- R-24 navigasi: PASS, tidak ada tautan mati; semua tautan Tentang mengarah ke URL nyata.
- R-25 kontras: PASS terukur. Pasangan berubah: putih di atas `#d92d20` 4.83:1; `#5eb1ff` di atas `#242424` 6.81:1 dan di atas `#1c1c1c` 7.47:1. Pasangan lama lain tetap lulus (muted 7.47:1 di atas workspace, putih di atas biru primer 5.59:1, hitam di atas oranye badge 7.92:1, fokus biru 4.50:1).
- R-26 elemen interaktif: PASS, 33 tombol statis terhubung; Playwright mengklik tab, tambah rundown, inject dua mode, Pengaturan, dan Tentang tanpa error.
- R-27 keadaan: PASS, loading, kosong, dan gagal hadir di daftar lagu, slide, rundown, dan modal dengan kalimat aksi (temuan 8 selesai).
- R-28 FAQ: PASS, tidak ada FAQ.
- R-32 keyboard: PASS, focus-visible global dan per komponen, Escape menutup dialog, focus trap dengan pengembalian fokus, panah pada tab.
- R-33 patch script: PASS, semua perubahan ditulis langsung di sumber `app/`; skrip scan di TEMP hanya membaca.
- R-34 tema: PASS, satu tema gelap yang disengaja untuk ruang proyeksi (alasan di DESIGN.md), tidak ada toggle setengah jadi.
- R-35 verifikasi: PASS, `verify_app_e2e.py` lulus 0 error konsol di empat lebar; screenshot manual 1920px untuk layar utama, Pengaturan, dan Tentang disimpan di `TEMP/banklycs-audit/shots/ui39-*.png` sesi ini; click-through mencakup semua tab kategori, tambah ke rundown, inject dengan dan tanpa playlist, buka/tutup Pengaturan dan Tentang.
- R-36 klaim: PASS, scan superlatif dan buzzword bersih; tidak ada klaim performa tanpa pengukuran.
- R-37 arah: PASS, dial dan alasan dicatat di DESIGN.md (temuan 13 selesai).
- R-38 konten: PASS, tidak ada konten palsu; angka Tentang dinamis atau fakta statis terverifikasi (10 kategori dari hitungan database).
- R-39 aksesibilitas: PASS, h1 ditambahkan, label terlihat pada semua field (toggle dibungkus label, slider dan select memakai aria-labelledby, pencarian aria-label), kursor pointer pada semua kontrol aktif, foto beralt dan berdimensi, reduced motion dihormati.
- R-40 performa: PASS, tidak ada script pihak ketiga, tidak ada media tanpa dimensi, tidak ada angka metrik yang dilaporkan tanpa pengukuran.

### Blok 2: Purpose-Gate

- R-01 warna dan gradasi: PASS, 0 gradient pada permukaan UI (gradasi hanya pada favicon SVG sebagai logo produk).
- R-04 ikon: PASS, ikon SVG inline yang relevan dengan fungsi (cari, folder, playlist, roda gigi, info); tanpa ikon generik AI.
- R-06 tipografi: PASS, tumpukan font sistem dengan alasan tertulis di DESIGN.md; CMGSans dan Times khusus lirik terproyeksi.
- R-07 latar: PASS, latar solid bertingkat, tanpa pola grid.
- R-08 panah: PASS, panah keluar kini konsisten pada ketiga tautan eksternal (temuan 7 selesai).
- R-09 badge: PASS, badge yang ada menandai status nyata (kategori aktif READY, hitungan hasil, status font, versi). Badge Tentang `Pembuat & Pemelihara` menandai peran nyata pemilik.
- R-10 kaca: PASS, 0 backdrop-filter.
- R-12 bayangan: PASS, hanya elevasi dialog; glow dekoratif dihapus (temuan 5 selesai).
- R-13 glow: PASS, tidak ada glow; ring fokus 1px adalah border, bukan cahaya blur.
- R-14 kartu: PASS, kartu slide adalah cerminan slide ProPresenter, bukan kartu fitur templat.
- R-19 animasi: PASS, hanya transisi keadaan 0,1 detik, tanpa loop; reduced motion mematikan semuanya.
- R-22 ilustrasi: PASS, tidak ada ilustrasi dekoratif; satu-satunya foto adalah foto asli.

### Blok 3: Lively

- Dial dinyatakan di DESIGN.md: ENERGY 1 / RHYTHM 1 / MOTION 1, sesuai alat operator yang dipakai saat ibadah langsung.
- Satu titik fokus per layar: tombol INJECT biru pada toolbar, slide pada kanvas tengah.
- Identitas motif: konsol studio gelap rapat dengan badge kategori oranye sebagai penanda status dan biru lembut untuk angka fokus.

### Blok 4: Craftsmanship dan Quality Locks

- C-1 niat: PASS, keputusan besar dicatat di DESIGN.md.
- C-2 kelengkapan fungsi: PASS, semua kontrol bekerja (R-26).
- C-3 komposisi dari konten: PASS, layout mengikuti pekerjaan operator (Library, Rundown, Slide), bukan templat.
- C-4 ketahanan: PASS, keadaan kosong, loading, gagal, dan error hadir; lebar minimum jendela 1024px teruji.
- C-5 bukti di atas klaim: PASS, angka dari engine, klaim yang belum diukur dihapus.
- R-05 struktur: PASS, tidak ada templat landing page.
- R-11 radius: PASS, skala 2px sampai 4px; lingkaran hanya pada hal yang memang lingkaran.
- R-15 CTA: PASS, CTA spesifik (Tambah ke Playlist, Salin WA, Bersihkan Banks, Unduh dan Terapkan, Pasang Font).
- R-16 buzzword: PASS, scan bersih.
- R-20 identitas: PASS, lihat DESIGN.md.
- R-21 gelap: PASS, alasan produk tertulis (ruang proyeksi), bukan default teknologi.
- R-29 palet: PASS, netral gelap ditambah satu aksen biru chrome; oranye dan merah khusus status (temuan 6 selesai).
- R-30 bukan klon: PASS dengan catatan, kemiripan dengan ProPresenter disengaja karena produk ini adalah pendamping operatornya dan alasan itu tertulis di DESIGN.md.
- R-31 alasan tertulis: PASS, DESIGN.md dan komentar CSS label INJECT.

## Battery rilis 3.9.0

- Unit: 42 test lulus (normalize, release sync, inject contract, display case).
- Engine scenarios: 73/73. Probe adversarial: 39/39. Database scenarios: 24/24.
- `normalize_db.py --dry`: 0 baris berubah.
- `verify_app_e2e.py`: lulus, 0 error konsol pada 1000/1280/1366/1440px.
- `verify_release_sync.py`: PASS, versi csproj, server, dan iss sama-sama 3.9.
- Portal `node --test tests`: 26/26.
