# Rein

**Rein** adalah gim serius berbentuk platformer naratif 2D (pixel art) berbahasa Indonesia, dikembangkan sebagai media psikoedukasi kecemasan bagi remaja berusia 18–24 tahun dengan materi berbasis *Cognitive Behavioral Therapy* (CBT).

Gim ini dibuat untuk tugas akhir Program Studi Informatika (Program Sarjana), Universitas Islam Indonesia.

> Rein adalah media edukasi, bukan alat diagnosis dan bukan pengganti penanganan profesional. Bila kecemasan terasa berat, hubungi layanan konseling atau tenaga kesehatan.

![Menu judul](gambar/01_menu_judul.png)

## Cerita singkat

Rein, mahasiswi berusia 19 tahun, diam-diam berhenti kuliah setelah panik saat ujian dan belum berani bercerita kepada ibunya. Ia mendaki Gunung Sauh untuk "meninggalkan bebannya di puncak", tetapi sepanjang jalan ia dikejar **Gema**, suara yang menyuarakan pikiran cemasnya.

| Bagian | Latar | Materi |
|---|---|---|
| Prolog | Desa Sauh | Pengenalan tokoh dan pemicu kecemasan |
| Bab 1 | Candi Tua | Pikiran otomatis |
| Bab 2 | Lereng Gema | Menebak pikiran orang dan penghindaran |
| Bab 3 | Jembatan Kabut | Respons tubuh saat cemas dan napas perlahan |
| Bab 4 | Tebing dan Puncak | Menghadapi, bukan menghindari |
| Epilog | Desa Sauh | Kembali dan mencari bantuan |

Setiap bab ditutup dengan momen refleksi dan **Catatan Rein**: pemain mengalami dulu, baru materinya dinamai.

| | |
|---|---|
| ![Kejaran Gema](gambar/04_kejaran_gema.png) | ![Jembatan Kabut](gambar/05_jembatan_kabut.png) |
| ![Momen refleksi](gambar/07_momen_refleksi.png) | ![Catatan Rein](gambar/08_catatan_rein.png) |

## Unduh dan mainkan

Unduh berkas terbaru di halaman **[Releases](../../releases)**.

**Windows (64-bit)**
1. Unduh `Rein_Windows_2026-12-12.zip`, lalu ekstrak.
2. Jalankan `Rein.exe`. Bila muncul peringatan Windows SmartScreen, pilih *More info* → *Run anyway*.

**Linux (x86_64)**
1. Unduh `Rein_Linux_2026-12-12.zip`, lalu ekstrak.
2. Jalankan dari terminal di dalam folder hasil ekstrak:
   ```bash
   chmod +x Rein.x86_64 && ./Rein.x86_64
   ```

- Kontrol: papan ketik. Tombol dapat dilihat dan diubah di menu **Atur tombol**.
- Durasi bermain: sekitar 40 menit.
- Dibangun dengan Unity 6 (6000.5.10f1).

## Kode sumber

Repositori ini juga memuat kode sumber proyek Unity:

| Folder | Isi |
|---|---|
| `Assets/Scripts/` | Skrip C#: alur permainan, mesin cerita, kartu refleksi, Catatan Rein, latihan napas, kejaran Gema |
| `Assets/StreamingAssets/Story/` | Naskah cerita per bab dalam format JSON (`00_prolog.json` … `04_bab4.json`) |
| `Assets/Scenes/` | Scene utama `Prototype_Anchor.unity` |
| `Assets/Art/`, `Assets/Audio/`, `Assets/Resources/` | Grafis pixel art, musik, dan efek suara |
| `Packages/`, `ProjectSettings/` | Pengaturan proyek Unity |

Cara membuka:
1. Pasang **Git LFS**, lalu klon repositori ini (`git lfs install` sebelum `git clone`).
2. Buka folder hasil klon lewat Unity Hub dengan **Unity 6000.5.10f1**.
3. Buka scene `Assets/Scenes/Prototype_Anchor.unity`, lalu tekan Play.

## Kredit

Daftar lengkap aset, musik, dan efek suara beserta lisensinya tersedia di layar **Kredit** di dalam gim.
