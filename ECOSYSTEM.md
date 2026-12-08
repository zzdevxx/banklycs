# ECOSYSTEM.md | banklycs

Aplikasi desktop native untuk ProPresenter 7. Sumber kebenaran untuk perangkat lunak, database lagu, dan installer Banklycs.

Dokumen ini adalah kontrak lintas repo. Setiap angka dan hash di sini diambil dari berkas aktual pada 2 Desember 2026.

---

## 1. Posisi dalam ekosistem

| Repo | Peran | Lokal | Remote |
|:---|:---|:---|:---|
| **banklycs** | Aplikasi + database + installer (sumber) | `D:\ANDREAS\PERSONAL\banklycs` | [github](https://github.com/zzdevxx/banklycs) |
| banklycs-download | Portal unduhan yang menyajikan aset repo ini | `D:\ANDREAS\PERSONAL\banklycs-download` | [github](https://github.com/zzdevxx/banklycs-download) |

Arah ketergantungan: **satu arah**. Portal mengonsumsi rilis repo ini. Repo ini tidak membaca portal.

Sisi portal: [../banklycs-download/ECOSYSTEM.md](../banklycs-download/ECOSYSTEM.md)

---

## 2. Kontrak artefak

### 2.1 Installer

| Field | Nilai |
|:---|:---|
| Versi | `3.7.0` (tag `v3.7.0`) |
| Berkas | `desktop/dist/Banklycs-Setup-3.7.0.exe` |
| Ukuran | 121,83 MB (121.832.213 byte) |
| SHA-256 | `23b101305f8eb18cac33d0d5ce84196c899224a570fea9afc0ea2e24b6cfdccc` |
| Dikonsumsi oleh | `banklycs-download/release.js` (`PROJECTS.banklycs.fallback`) |

### 2.2 Database lagu

| Field | Nilai |
|:---|:---|
| Versi | `2026-12-08T07:14:09Z` (tag `v3.7.0`) |
| Berkas | `database/banklycs.db` |
| Ukuran | 146,85 MB (146.845.696 byte) |
| SHA-256 | `758e432498ea251220535620c32aa51d065d3abdfabd0a62db6341d2bd25e91b` |
| Manifest | `database/db_manifest.json` |
| Dikonsumsi oleh | `banklycs-download/release.js` (`PROJECTS.banklycs.dbFallback`) |

### 2.3 Komposisi katalog

Hasil `SELECT category, COUNT(*) FROM songs GROUP BY category` pada `database/banklycs.db`:

| Kategori | Jumlah |
|:---|---:|
| EN | 34.979 |
| ID | 14.679 |
| KJ | 998 |
| BE | 844 |
| KK | 758 |
| JAWA | 752 |
| KLIK | 433 |
| PKJ | 378 |
| NKB | 338 |
| NNBT | 45 |
| **Total** | **54.204** |

Angka `54.204` adalah satu-satunya angka katalog yang sah untuk teks publik. Angka lama dan angka bulat hasil pembulatan tidak boleh dipakai.

---

## 3. Aturan sinkronisasi

1. Repo ini adalah sumber untuk installer dan database. Portal tidak pernah menentukan versi.
2. Rilis baru wajib menaikkan versi di `desktop/` dan menerbitkan tag, lalu memperbarui `fallback` di `banklycs-download/release.js`.
3. Setelah rilis baru, cek ulang seluruh angka di `banklycs-download/index.html` terhadap tabel bagian 2.
4. Jangan menulis klaim versi atau ukuran di README tanpa membaca berkas aktual.
5. Perintah cek ulang angka katalog:

```powershell
python -c "import sqlite3;c=sqlite3.connect(r'database/banklycs.db');[print(r) for r in c.execute('SELECT category, COUNT(*) FROM songs GROUP BY category ORDER BY 2 DESC')];print('TOTAL',c.execute('SELECT COUNT(*) FROM songs').fetchone()[0])"
```

6. Perintah cek hash database terhadap manifest:

```powershell
$h=(Get-FileHash database\banklycs.db -Algorithm SHA256).Hash.ToLower();(Get-Content database\db_manifest.json -Raw | ConvertFrom-Json).sha256 -eq $h
```

---

## 4. Status verifikasi terakhir

| Pemeriksaan | Hasil |
|:---|:---|
| README menyebut 54.204 lagu | cocok dengan DB |
| README menyebut 140 MiB | cocok dengan ukuran berkas |
| Installer di `desktop/dist` | ada, 104,90 MB |
| Hash installer | cocok dengan `release.js` |
| Hash DB | cocok dengan `db_manifest.json` |
| Hygiene DB | journal DELETE, application_id BKLY, FTS sinkron, tanpa marker berhias |
| Branch | `master`, upstream `origin/master` |
| Remote | `origin`, `codeberg`, `github` |

Catatan: branch repo ini `master`, sedangkan repo portal memakai `main`. Ini bukan masalah, tetapi jangan menyamakan asumsi branch saat menulis skrip lintas repo.

---

## 5. Bagian lain ekosistem

| Ekosistem | Repo | Dokumen |
|:---|:---|:---|
| Banklycs | banklycs, banklycs-download | dokumen ini |
| Kinglight | kinglight, kinglight-download | [../kinglight/ECOSYSTEM.md](../kinglight/ECOSYSTEM.md) |
| ZZLUXORA (skripsi) | esp32-artnet-dmx, zz-fixture, zzluxora, zzluxora-download, zzluxora-thesis | [../zzluxora/ECOSYSTEM.md](../zzluxora/ECOSYSTEM.md) |
