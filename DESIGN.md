# Banklycs: arah desain UI

Konsol studio desktop untuk operator lirik di ruangan ibadah yang gelap. Antarmuka meniru lingkungan kerja ProPresenter (panel galib, daftar lagu rapat, slide 16:9) karena operator berpindah antara kedua aplikasi dalam hitungan detik. Gelap adalah keputusan produk: ruangan proyeksi redup, bukan gaya default.

Dial: ENERGY 1 / RHYTHM 1 / MOTION 1. Tenang, seragam, dan hanya bergerak untuk keadaan tombol (hover, fokus, tekan). Tidak ada animasi loop atau animasi masuk.

## Warna

- Dasar netral gelap bertingkat: jendela `#232323`, ruang kerja `#161616`, sidebar `#1c1c1c`, permukaan `#262626`.
- Aksen chrome tunggal: biru `#007aff` untuk aksi dan fokus, biru lembut `#5eb1ff` untuk teks aksen kecil di atas gelap (terukur 6.81:1 di atas `#242424`).
- Oranye `#f38020` hanya untuk status kategori aktif pada badge inspector dan status peringatan. Tidak dipakai sebagai dekorasi chrome.
- Merah hanya untuk bahaya. Latar merah yang membawa teks putih memakai `#d92d20` (4.83:1), bukan `#ff453a` yang terang.
- Warna badge grup slide (Verse, Chorus, Bridge, Prechorus, Blank, Ending) adalah kode kategori warisan ProPresenter dan bukan aksen chrome.

## Tipografi

- UI memakai tumpukan sistem (Segoe UI di Windows) agar terbaca di semua mesin dan tidak mengunduh font.
- CMGSans-Bold dan Times hanya untuk makna lirik yang diproyeksikan: tema Praise dan Worship pada preview dan berkas `.pro`.

## Bentuk dan elevasi

- Radius kecil dan konsisten: 2px sampai 4px. Bentuk lingkaran hanya untuk hal yang memang lingkaran: knob sakelar, thumb slider, foto profil bulat.
- Bayangan hanya untuk elevasi dialog di atas jendela. Glow tidak dipakai; penanda fokus memakai outline biru 2px.
- Semua kontrol interaktif berukuran sentuh minimum 44px pada skala 100%, punya keadaan hover, focus-visible, active, dan disabled yang berbeda, dan teks muted di atas gelap lulus kontras AA terukur.

## Bahasa antarmuka

Bahasa Indonesia kalimat biasa yang lugas dan teknis. Tanpa em dash, tanpa superlatif tanpa bukti, tanpa klaim performa yang belum diukur. Angka yang tampil (jumlah lagu, ukuran database) dibaca dari status engine, bukan literal.
