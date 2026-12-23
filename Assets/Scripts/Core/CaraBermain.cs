using Rein.Player;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Rein.Core
{
    /// <summary>
    /// Layar "Cara Bermain": kartu tombol, masing-masing dengan panggung kecil tempat Rein memperagakan gerakannya
    /// (memakai frame animasi yang sama dengan di permainan). Ditambahkan setelah uji coba responden pertama
    /// (8 Desember 2026). Mekanik diperkenalkan sedikit demi sedikit: di awal hanya berjalan dan melompat, lalu
    /// setiap kemampuan muncul sebagai kartu "Kemampuan baru" saat pertama kali dibutuhkan (lihat GameFlow).
    /// Menu jeda menampilkan semua kartu yang sudah dikenalkan. Waktu memakai unscaledTime karena permainan dijeda.
    /// </summary>
    public static class CaraBermain
    {
        public enum Demo { Gerak, Lompat, Panjat, Dash, Licin, Pasak, Lanjutan, Cincin, PindahPasak, BlokPasak, Napas }

        private struct Kartu
        {
            public string Judul; public string[] Tombol; public string Teks;
        }

        private static Kartu Data(Demo d) => d switch
        {
            Demo.Gerak => new Kartu { Judul = "Berjalan", Tombol = new[] { "←", "→" },
                Teks = "Jalan ke kiri dan ke kanan. Bisa juga dengan A dan D." },
            Demo.Lompat => new Kartu { Judul = "Melompat", Tombol = new[] { "C", "Spasi" },
                Teks = "Tekan untuk melompat. Tahan lebih lama untuk lompat lebih tinggi." },
            Demo.Panjat => new Kartu { Judul = "Memanjat", Tombol = new[] { "Z", "↑", "↓" },
                Teks = "Tahan Z di dinding, lalu tekan ↑ atau ↓." },
            Demo.Dash => new Kartu { Judul = "Melesat (dash)", Tombol = new[] { "X" },
                Teks = "Melesat cepat ke arah panah yang ditekan. Terisi lagi saat menginjak tanah." },
            Demo.Pasak => new Kartu { Judul = "Pasak tambat", Tombol = new[] { "V" },
                Teks = "V: tancapkan pasak. V lagi: Rein kembali ke pasak." },
            Demo.Lanjutan => new Kartu { Judul = "Tarik pasak, lompat lagi", Tombol = new[] { "V", "C", "X" },
                Teks = "Begitu tiba di pasak, lompat dan dash terisi lagi, bahkan di udara." },
            Demo.Licin => new Kartu { Judul = "Dinding licin", Tombol = new[] { "Z" },
                Teks = "Dinding batu kebiruan itu licin dan tidak bisa dipanjat. Cari jalan lain." },
            Demo.Cincin => new Kartu { Judul = "Cincin pembuka gerbang", Tombol = new[] { "V" },
                Teks = "Lewati cincin saat ditarik ke pasak. Cincin menyala dan gerbang terbuka." },
            Demo.BlokPasak => new Kartu { Judul = "Blok hijau dan jingga", Tombol = new[] { "V" },
                Teks = "Saat pasak tertanam, blok hijau jadi padat dan blok jingga menghilang." },
            Demo.PindahPasak => new Kartu { Judul = "Memindahkan pasak", Tombol = new[] { "↓", "V" },
                Teks = "Di tanah, tahan ↓ lalu tekan V. Pasak pindah ke tempatmu." },
            _ => new Kartu { Judul = "Bernapas saat panik", Tombol = new[] { "B", "Spasi" },
                Teks = "Saat panik, diam lalu tekan B. Tahan Spasi: tarik napas. Lepas: buang." },
        };

        private const float RefHeight = 540f;
        private static GUIStyle judulStyle, kartuStyle, teksStyle, tombolStyle, kecilStyle;
        private static Texture2D bingkaiTex, tombolTex, lingkaranTex, taliTex, waktuTex;
        private static PlayerSpriteAnimator anim;

        // Aset asli dari level (diambil dari scene saat layar pertama kali dibuka), supaya demo sama persis
        // dengan yang dilihat pemain di permainan.
        private static bool asetSiap;
        /// <summary>Latar menu judul (diisi GameFlow) yang dipakai sebagai latar layar Cara Bermain.</summary>
        public static Texture2D Latar;
        private static Sprite ubinLatar, sprKilau;
        private static Color warnaLatar = Color.white;
        private static Sprite ubinTanah, ubinDinding, ubinLicin, sprPasak, sprCincin, sprGerbang, sprBlok, sprBlokHantu;
        private static readonly Color WarnaPasak = new Color32(0x7F, 0xE0, 0xD0, 0xFF);
        private static readonly Color CincinRedup = new Color32(0x9A, 0x8C, 0x5A, 0xFF), CincinMenyala = new Color32(0xFF, 0xE0, 0x8A, 0xFF);
        private static readonly Color BlokJingga = new Color(0.949f, 0.651f, 0.353f), BlokToska = new Color(0.435f, 0.89f, 0.784f);
        private static Color warnaLicin = Color.white;

        /// <summary>
        /// Gambar layar penuh berisi <paramref name="kartu"/> (paling banyak 8, dua baris).
        /// <paramref name="umur"/> = detik sejak layar dibuka; ajakan menutup baru muncul setelah 1,5 detik.
        /// </summary>
        public static void Draw(string judul, Demo[] semuaKartu, string ajak, float umur, int halaman = 0)
        {
            int jumlahHalaman = Mathf.Max(1, (semuaKartu.Length + 7) / 8);
            halaman = Mathf.Clamp(halaman, 0, jumlahHalaman - 1);
            Demo[] kartu = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Take(System.Linq.Enumerable.Skip(semuaKartu, halaman * 8), 8));
            float scale = Screen.height / RefHeight;
            Matrix4x4 lama = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            Siapkan();

            if (Latar != null) { Color lg = GUI.color; GUI.color = new Color(0.35f, 0.35f, 0.45f, 1f); GUI.DrawTexture(new Rect(0, 0, w, RefHeight), Latar, ScaleMode.ScaleAndCrop); GUI.color = lg; }
            const float kw = 214f, kh = 212f, jarak = 12f;
            int n = Mathf.Min(kartu.Length, 8), kolom = Mathf.Min(n, 4), baris = (n + 3) / 4;
            // Satu baris kartu diletakkan di tengah layar; dua baris mengisi layar dari atas.
            float atas = baris == 1 ? (RefHeight - kh) * 0.5f - 10f : 50f;
            GUI.Label(new Rect(0, atas - 50, w, 40), judul, judulStyle);

            float t = Time.unscaledTime;
            for (int i = 0; i < n; i++)
            {
                int dalamBaris = i / 4 == baris - 1 ? n - (baris - 1) * 4 : kolom;
                float x0 = (w - (kw * dalamBaris + jarak * (dalamBaris - 1))) * 0.5f;
                var r = new Rect(x0 + (i % 4) * (kw + jarak), atas + (i / 4) * (kh + jarak), kw, kh);
                GambarKartu(r, kartu[i], t);
            }

            float bawah = atas + baris * (kh + jarak);
            GUI.color = new Color(1f, 0.88f, 0.54f, 0.9f);
            string kaki = "Tab: Catatan Rein   ·   Esc: jeda dan Cara bermain";
            if (jumlahHalaman > 1) kaki = $"◀  Halaman {halaman + 1} / {jumlahHalaman}  ▶   (← → ganti halaman)   ·   " + kaki;
            GUI.Label(new Rect(0, bawah, w, 20), kaki, kecilStyle);
            if (umur > 1.5f)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.8f + Mathf.Sin(t * 3f) * 0.2f);
                GUI.Label(new Rect(0, bawah + 19, w, 20), ajak, kecilStyle);
            }
            GUI.color = Color.white;
            GUI.matrix = lama;
        }

        private static void Siapkan()
        {
            ReinFont.Apply();
            judulStyle ??= ReinFont.Fix(new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white } });
            kartuStyle ??= ReinFont.Fix(new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.UpperLeft,
                normal = { textColor = new Color(1f, 0.88f, 0.54f) } });
            teksStyle ??= ReinFont.Fix(new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.UpperLeft,
                wordWrap = true, normal = { textColor = new Color(0.95f, 0.93f, 0.88f) } });
            tombolStyle ??= ReinFont.Fix(new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.12f, 0.1f, 0.09f) } });
            kecilStyle ??= ReinFont.Fix(new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white } });
            bingkaiTex ??= AsetGambar.Tekstur("UI/Bingkai_Emas");
            tombolTex ??= AsetGambar.Tekstur("UI/Tombol");
            lingkaranTex ??= AsetGambar.Tekstur("Napas/Napas_Lingkaran");
            taliTex ??= AsetGambar.Tekstur("UI/Tali_Tarik");
            waktuTex ??= AsetGambar.Tekstur("UI/Pasak_Waktu");
            if (anim == null) anim = Object.FindAnyObjectByType<PlayerSpriteAnimator>();
            if (!asetSiap) AmbilAset();
        }

        private static void GambarKartu(Rect r, Demo d, float t)
        {
            Kartu k = Data(d);
            AsetGambar.Bingkai9(r, bingkaiTex, 3, 2f, Color.white);

            // Panggung kecil: langit gelap dan tanah.
            var panggung = new Rect(r.x + 8, r.y + 8, r.width - 16, 84);
            if (ubinLatar != null) { GUI.BeginGroup(panggung); Ubin(ubinLatar, 0f, 0f, Mathf.CeilToInt(panggung.width / 32f), 3, Color.clear, warnaLatar); GUI.EndGroup(); }
            float tanah = panggung.yMax - 14f;
            GUI.BeginGroup(panggung);
            Tanah(0f, panggung.width, tanah - panggung.y);
            Peragakan(d, new Rect(0, 0, panggung.width, panggung.height), tanah - panggung.y, t);
            GUI.EndGroup();

            // Tombol-tombol lalu judul.
            float x = r.x + 10, y = panggung.yMax + 8;
            foreach (string bawaan in k.Tombol)
            {
                string key = TombolPilihan.Token(bawaan);   // ikut menu "Atur tombol"
                float lebar = Mathf.Max(30f, tombolStyle.CalcSize(new GUIContent(key)).x + 14f);
                AsetGambar.Bingkai9(new Rect(x, y, lebar, 28), tombolTex, 3, 2f, new Color(0.95f, 0.93f, 0.85f));
                GUI.Label(new Rect(x, y, lebar, 28), key, tombolStyle);
                x += lebar + 4f;
            }
            GUI.Label(new Rect(r.x + 10, y + 31, r.width - 20, 22), k.Judul, kartuStyle);
            GUI.Label(new Rect(r.x + 10, y + 50, r.width - 20, r.yMax - y - 52), TombolPilihan.Teks(k.Teks), teksStyle);
        }

        // ---------------- peragaan ----------------

        private const float Skala = 2f; // satu piksel sprite = 2 satuan layar acuan

        private static void Peragakan(Demo d, Rect p, float tanah, float t)
        {
            switch (d)
            {
                case Demo.Gerak:
                {
                    float fase = Mathf.PingPong(t * 0.55f, 1f);
                    bool kanan = Mathf.Repeat(t * 0.55f, 2f) < 1f;
                    float x = Mathf.Lerp(30f, p.width - 30f, Mathf.SmoothStep(0f, 1f, fase));
                    Rein(Frame(anim != null ? anim.RunBody : null, t, 12f), Frame(anim != null ? anim.RunHair : null, t, 12f), x, tanah, !kanan);
                    break;
                }
                case Demo.Lompat:
                {
                    float siklus = Mathf.Repeat(t, 1.6f);
                    float tinggi = siklus < 0.7f ? Mathf.Sin(siklus / 0.7f * Mathf.PI) * 24f : 0f;
                    var platform = new Rect(p.width * 0.62f, tanah - 30f, 50f, 8f);
                    if (siklus < 0.7f)
                        Rein(anim != null ? anim.StillBody : null, anim != null ? anim.StillHair : null, p.width * 0.45f, tanah - tinggi, false);
                    else
                        Rein(Frame(anim != null ? anim.IdleBody : null, t, 5f), Frame(anim != null ? anim.IdleHair : null, t, 5f), p.width * 0.45f, tanah, false);
                    Ubin(ubinTanah, platform.x, platform.y, 2, 1, new Color(0.45f, 0.38f, 0.3f));
                    break;
                }
                case Demo.Dash:
                {
                    float siklus = Mathf.Repeat(t, 1.8f);
                    float x0 = 34f, x1 = p.width - 40f;
                    if (siklus < 0.8f)
                        Rein(Frame(anim != null ? anim.IdleBody : null, t, 5f), Frame(anim != null ? anim.IdleHair : null, t, 5f), x0, tanah, false);
                    else
                    {
                        float k = Mathf.Clamp01((siklus - 0.8f) / 0.25f);
                        float x = Mathf.Lerp(x0, x1, 1f - (1f - k) * (1f - k));
                        // Bayangan sisa melesat.
                        for (int i = 1; i <= 3 && k < 1f; i++)
                            Rein(Frame(anim != null ? anim.DashBody : null, t, 26f), null, Mathf.Lerp(x0, x, 1f - i * 0.25f), tanah, false,
                                 new Color(0.6f, 0.85f, 1f, 0.35f));
                        Sprite[] badan = k < 1f ? anim != null ? anim.DashBody : null : anim != null ? anim.IdleBody : null;
                        Sprite[] rambut = k < 1f ? anim != null ? anim.DashHair : null : anim != null ? anim.IdleHair : null;
                        Rein(Frame(badan, t, k < 1f ? 26f : 5f), Frame(rambut, t, k < 1f ? 26f : 5f), x, tanah, false);
                    }
                    break;
                }
                case Demo.Panjat:
                {
                    var dinding = new Rect(p.width - 46f, 0, 46f, tanah);
                    Ubin(ubinDinding, dinding.x, tanah - 96f, 2, 3, new Color(0.42f, 0.36f, 0.3f));
                    float naik = Mathf.PingPong(t * 0.5f, 1f) * 12f;
                    bool gerak = Mathf.Abs(Mathf.Cos(t * 0.5f * Mathf.PI)) > 0.1f;
                    float fr = gerak ? 10f : 0f;
                    Rein(Frame(anim != null ? anim.ClimbBody : null, t, fr), Frame(anim != null ? anim.ClimbHair : null, t, fr),
                         dinding.x - 9f, tanah - 6f - naik, false);
                    break;
                }
                case Demo.Pasak:
                {
                    float siklus = Mathf.Repeat(t, 3f);
                    float xPasak = 50f;
                    if (siklus < 0.4f)
                        Rein(Frame(anim != null ? anim.IdleBody : null, t, 5f), Frame(anim != null ? anim.IdleHair : null, t, 5f), xPasak, tanah, false);
                    else
                    {
                        PasakGambar(xPasak, tanah, 1f - (siklus - 0.4f) / 2.6f);
                        if (siklus < 2.2f)
                        {
                            float x = Mathf.Lerp(xPasak, p.width - 34f, Mathf.Clamp01((siklus - 0.6f) / 1.2f));
                            Rein(Frame(anim != null ? anim.RunBody : null, t, 12f), Frame(anim != null ? anim.RunHair : null, t, 12f), x, tanah, false);
                        }
                        else
                        {
                            float k = Mathf.Clamp01((siklus - 2.2f) / 0.15f);
                            float x = Mathf.Lerp(p.width - 34f, xPasak, k);
                            if (k < 1f) Tali(x, p.width - 34f, tanah - 30f);
                            Rein(Frame(anim != null ? anim.IdleBody : null, t, 5f), Frame(anim != null ? anim.IdleHair : null, t, 5f), x, tanah, true);
                        }
                    }
                    break;
                }
                case Demo.PindahPasak:
                {
                    float siklus = Mathf.Repeat(t, 3f);
                    float xAwal = 36f, xAkhir = p.width - 50f;
                    float x = Mathf.Lerp(xAwal + 20f, xAkhir, Mathf.Clamp01(siklus / 1.4f));
                    bool sudah = siklus > 1.9f;
                    PasakGambar(sudah ? xAkhir : xAwal, tanah, 1f);
                    bool jongkok = siklus > 1.4f && siklus < 1.9f;
                    if (siklus < 1.4f)
                        Rein(Frame(anim != null ? anim.RunBody : null, t, 12f), Frame(anim != null ? anim.RunHair : null, t, 12f), x, tanah, false);
                    else
                        Rein(anim != null ? anim.StillBody : null, anim != null ? anim.StillHair : null, x, tanah + (jongkok ? 4f : 0f), false);
                    break;
                }
                case Demo.Napas:
                {
                    float siklus = Mathf.Repeat(t, 10f);
                    bool tarik = siklus < 4f;
                    float k = tarik ? siklus / 4f : 1f - (siklus - 4f) / 6f;
                    float ukuran = Mathf.Lerp(26f, 62f, Mathf.SmoothStep(0f, 1f, k));
                    var c = new Rect(p.width * 0.66f - ukuran * 0.5f, p.height * 0.42f - ukuran * 0.5f, ukuran, ukuran);
                    if (lingkaranTex != null)
                    {
                        GUI.color = new Color(0.6f, 0.85f, 1f, 0.85f);
                        GUI.DrawTexture(c, lingkaranTex);
                        GUI.color = Color.white;
                    }
                    GUI.Label(new Rect(p.width * 0.66f - 50f, p.height * 0.42f - 11f, 100f, 22f), tarik ? "TARIK" : "BUANG", kecilStyle);
                    Rein(Frame(anim != null ? anim.IdleBody : null, t, 5f), Frame(anim != null ? anim.IdleHair : null, t, 5f), p.width * 0.22f, tanah, false);
                    break;
                }
                case Demo.Licin:
                {
                    // Rein mencoba berpegangan di dinding licin, tetapi terus merosot.
                    var dinding = new Rect(p.width - 46f, 0, 46f, tanah);
                    Ubin(ubinLicin, dinding.x, tanah - 96f, 2, 3, new Color(0.55f, 0.66f, 0.78f), warnaLicin);
                    float k = Mathf.Repeat(t * 0.45f, 1f);
                    float y = Mathf.Lerp(tanah - 16f, tanah, k * k);
                    Rein(Frame(anim != null ? anim.ClimbBody : null, t, 0f), Frame(anim != null ? anim.ClimbHair : null, t, 0f), dinding.x - 9f, y, false);
                    if (k > 0.1f) GUI.Label(new Rect(dinding.x - 70f, 4f, 66f, 20f), "licin!", kecilStyle);
                    break;
                }
                case Demo.Cincin:
                {
                    float siklus = Mathf.Repeat(t, 3.6f);
                    var pasak = new Vector2(30f, tanah);
                    PasakGambar(pasak.x, pasak.y, 1f);
                    var cincin = new Vector2(p.width * 0.45f, tanah - 18f);
                    float xRein = p.width * 0.72f;
                    bool menyala = siklus > 1.15f;
                    float k = Mathf.Clamp01((siklus - 1f) / 0.3f);
                    float x = siklus < 1f ? xRein : Mathf.Lerp(xRein, pasak.x + 8f, k);
                    // Cincin: titik melingkar redup, menyala kuning setelah dilewati saat ditarik.
                    if (sprCincin != null) GambarSprite(sprCincin, new Rect(cincin.x - 24f, cincin.y - 24f, 48f, 48f), menyala ? CincinMenyala : CincinRedup);
                    if (siklus > 1f && k < 1f) Tali(x, xRein, tanah - 18f);
                    // Gerbang di tepi kanan: jeruji naik setelah cincin menyala.
                    float buka = Mathf.Clamp01((siklus - 1.4f) / 0.5f);
                    // Gerbang asli (1 × 3 ubin) naik ke atas saat terbuka.
                    Ubin(sprGerbang, p.width - 32f, tanah - 96f - 96f * buka, 1, 3, new Color(0.45f, 0.4f, 0.32f));
                    if (siklus < 1f)
                        Rein(Frame(anim != null ? anim.IdleBody : null, t, 5f), Frame(anim != null ? anim.IdleHair : null, t, 5f), x, tanah, true);
                    else
                        Rein(anim != null ? anim.StillBody : null, anim != null ? anim.StillHair : null, x, tanah, true);
                    break;
                }
                case Demo.BlokPasak:
                {
                    float siklus = Mathf.Repeat(t, 3.2f);
                    bool tertanam = siklus > 1.6f;
                    var hijau = new Rect(p.width * 0.46f, tanah - 52f, 32f, 32f);
                    var jingga = new Rect(p.width * 0.72f, tanah - 52f, 32f, 32f);
                    // Sprite asli: blok hijau-toska tampak samar (hantu) tanpa pasak dan padat saat pasak tertanam;
                    // blok jingga padat tanpa pasak dan memudar saat pasak tertanam.
                    if (sprBlok != null)
                    {
                        if (tertanam) GambarSprite(sprBlok, hijau, BlokToska);
                        else GambarSprite(sprBlokHantu != null ? sprBlokHantu : sprBlok, hijau, new Color(BlokToska.r, BlokToska.g, BlokToska.b, 0.75f));
                        GambarSprite(sprBlok, jingga, tertanam ? new Color(BlokToska.r, BlokToska.g, BlokToska.b, 0.18f) : BlokJingga);
                    }
                    if (tertanam) PasakGambar(p.width * 0.2f, tanah, 1f);
                    Rein(Frame(anim != null ? anim.IdleBody : null, t, 5f), Frame(anim != null ? anim.IdleHair : null, t, 5f), p.width * 0.2f + 14f, tanah, false);
                    GUI.Label(new Rect(0, 2, p.width, 20), tertanam ? "pasak tertanam" : "tanpa pasak", kecilStyle);
                    break;
                }
                case Demo.Lanjutan:
                {
                    // Jurang di tengah: Rein melompat, jatuh, ditarik ke pasak di udara, lalu lompat dan melesat ke seberang.
                    float siklus = Mathf.Repeat(t, 3.6f);
                    if (ubinLatar != null) Ubin(ubinLatar, p.width * 0.3f, tanah, Mathf.CeilToInt(p.width * 0.48f / 32f), 1, Color.clear, warnaLatar);
                    var seberang = new Rect(p.width - 46f, tanah - 10f, 46f, 10f);
                    Ubin(ubinTanah, seberang.x, seberang.y, 2, 1, new Color(0.42f, 0.36f, 0.3f));
                    var pasak = new Vector2(p.width * 0.36f, tanah - 12f);
                    PasakGambar(pasak.x, pasak.y + 20f, 1f);
                    Sprite[] diam = anim != null ? anim.IdleBody : null, diamR = anim != null ? anim.IdleHair : null;
                    Sprite udara = anim != null ? anim.StillBody : null, udaraR = anim != null ? anim.StillHair : null;
                    if (siklus < 0.9f)
                    {
                        // Jatuh melewati pasak ke arah jurang.
                        float k = siklus / 0.9f;
                        Rein(udara, udaraR, Mathf.Lerp(pasak.x, p.width * 0.52f, k), Mathf.Lerp(pasak.y, tanah + 6f, k * k), false);
                    }
                    else if (siklus < 1.05f)
                    {
                        // V: ditarik kembali ke pasak.
                        float k = (siklus - 0.9f) / 0.15f;
                        var dari = new Vector2(p.width * 0.52f, tanah + 6f);
                        Vector2 posisi = Vector2.Lerp(dari, pasak, k);
                        Tali(posisi.x, dari.x, posisi.y - 16f);
                        Rein(udara, udaraR, posisi.x, posisi.y, true);
                    }
                    else if (siklus < 1.4f)
                    {
                        // Tiba: lompat dan dash terisi lagi (kilau kecil).
                        Rein(udara, udaraR, pasak.x, pasak.y, false);
                        float kilau = 1f - (siklus - 1.05f) / 0.35f;
                        for (int i = 0; i < 6; i++)
                        {
                            float a = i / 6f * Mathf.PI * 2f + t * 4f;
                            if (sprKilau != null) GambarSprite(sprKilau, new Rect(pasak.x + Mathf.Cos(a) * 20f - 4f, pasak.y - 22f + Mathf.Sin(a) * 20f, 8f, 8f), new Color(0.6f, 0.95f, 1f, kilau));
                        }
                    }
                    else if (siklus < 1.9f)
                    {
                        // C: lompat lagi dari udara.
                        float k = (siklus - 1.4f) / 0.5f;
                        Rein(udara, udaraR, Mathf.Lerp(pasak.x, p.width * 0.5f, k), pasak.y - Mathf.Sin(k * Mathf.PI * 0.5f) * 6f, false);
                    }
                    else if (siklus < 2.15f)
                    {
                        // X: melesat ke seberang.
                        float k = (siklus - 1.9f) / 0.25f;
                        var dari = new Vector2(p.width * 0.5f, pasak.y - 6f);
                        var ke = new Vector2(seberang.center.x, seberang.y);
                        for (int i = 1; i <= 3; i++)
                        {
                            Vector2 bayang = Vector2.Lerp(dari, ke, Mathf.Max(0f, k - i * 0.15f));
                            Rein(Frame(anim != null ? anim.DashBody : null, t, 26f), null, bayang.x, bayang.y, false, new Color(0.6f, 0.85f, 1f, 0.35f));
                        }
                        Vector2 posisi = Vector2.Lerp(dari, ke, k);
                        Rein(Frame(anim != null ? anim.DashBody : null, t, 26f), Frame(anim != null ? anim.DashHair : null, t, 26f), posisi.x, posisi.y, false);
                    }
                    else Rein(Frame(diam, t, 5f), Frame(diamR, t, 5f), seberang.center.x, seberang.y, false);
                    break;
                }
                default:
                {
                    Rein(Frame(anim != null ? anim.IdleBody : null, t, 5f), Frame(anim != null ? anim.IdleHair : null, t, 5f), p.width * 0.3f, tanah, false);
                    break;
                }
            }
        }

        private static void PasakGambar(float x, float tanah, float sisa)
        {
            // Sprite pasak asli (16 px, warna toska tenang) dengan lingkaran sisa waktu (Pasak_Waktu.png, 16 tahap).
            if (sprPasak != null) GambarSprite(sprPasak, new Rect(x - 16f, tanah - 32f, 32f, 32f), WarnaPasak);
            if (waktuTex == null) return;
            int tahap = Mathf.Clamp(16 - Mathf.CeilToInt(16f * Mathf.Clamp01(sisa)), 0, 15);
            if (sisa <= 0f) return;
            GUI.DrawTextureWithTexCoords(new Rect(x - 24f, tanah - 40f, 48f, 48f), waktuTex, new Rect(tahap / 16f, 0f, 1f / 16f, 1f));
        }

        /// <summary>Tali tarikan (Tali_Tarik.png, diulang mendatar) antara dua titik x pada ketinggian y.</summary>
        private static void Tali(float xa, float xb, float y)
        {
            if (taliTex == null) return;
            float x0 = Mathf.Min(xa, xb), lebar = Mathf.Abs(xb - xa);
            if (lebar < 1f) return;
            GUI.DrawTextureWithTexCoords(new Rect(x0, y - 4f, lebar, 8f), taliTex, new Rect(0f, 0f, lebar / 32f, 1f));
        }

        // ---------------- aset asli ----------------

        private static void AmbilAset()
        {
            asetSiap = true;
            foreach (Tilemap tm in Object.FindObjectsByType<Tilemap>())
            {
                if (tm.name == "Solid") { ubinTanah = UbinPermukaan(tm, Vector3Int.up); ubinDinding = UbinDalam(tm) ?? UbinPermukaan(tm, Vector3Int.left); }
                else if (tm.name == "Background") { ubinLatar = UbinDalam(tm) ?? UbinPermukaan(tm, Vector3Int.up); warnaLatar = tm.color; }
                else if (tm.name == "Slippery") { ubinLicin = UbinPermukaan(tm, Vector3Int.left) ?? UbinPermukaan(tm, Vector3Int.right) ?? UbinApaSaja(tm); warnaLicin = tm.color; }
            }
            Sprite[] kilau = Resources.LoadAll<Sprite>("Latar_Hidup/Cahaya_Kecil");
            if (kilau.Length > 0) sprKilau = kilau[0];
            var cincin = Object.FindAnyObjectByType<Rein.Level.RecallRing>();
            if (cincin != null) sprCincin = cincin.GetComponentInChildren<SpriteRenderer>()?.sprite;
            var gerbang = Object.FindAnyObjectByType<Rein.Level.Door>();
            if (gerbang != null) sprGerbang = gerbang.GetComponentInChildren<SpriteRenderer>()?.sprite;
            foreach (var b in Object.FindObjectsByType<Rein.Level.AnchorBlock>())
            {
                Sprite s = b.GetComponentInChildren<SpriteRenderer>()?.sprite;
                if (s == null) continue;
                if (s.name.Contains("Hantu")) sprBlokHantu ??= s; else sprBlok ??= s;
            }
            var pasak = Object.FindAnyObjectByType<AnchorVisuals>(FindObjectsInactive.Include);
            if (pasak != null) sprPasak = pasak.GetComponentInChildren<SpriteRenderer>(true)?.sprite;
        }

        /// <summary>Sprite ubin pertama yang ada di tilemap (cadangan bila tidak ada ubin dinding yang utuh).</summary>
        private static Sprite UbinApaSaja(Tilemap tm)
        {
            foreach (Vector3Int c in tm.cellBounds.allPositionsWithin)
                if (tm.HasTile(c) && tm.GetSprite(c) != null) return tm.GetSprite(c);
            return null;
        }

        /// <summary>Ubin batu bagian dalam (dikelilingi ubin di keempat sisi), tampilan dinding biasa yang bisa dipanjat.</summary>
        private static Sprite UbinDalam(Tilemap tm)
        {
            // Ubin tepat di bawah permukaan berumput: batu abu-abu yang terlihat di dinding dan pijakan level.
            foreach (Vector3Int c in tm.cellBounds.allPositionsWithin)
                if (tm.HasTile(c) && !tm.HasTile(c + Vector3Int.up) && tm.HasTile(c + Vector3Int.down))
                {
                    Sprite s = tm.GetSprite(c + Vector3Int.down);
                    if (s != null) return s;
                }
            return null;
        }

        /// <summary>Sprite ubin yang sisi <paramref name="arah"/>-nya terbuka (permukaan atas atau muka dinding).</summary>
        private static Sprite UbinPermukaan(Tilemap tm, Vector3Int arah)
        {
            foreach (Vector3Int c in tm.cellBounds.allPositionsWithin)
            {
                if (!tm.HasTile(c) || tm.HasTile(c + arah)) continue;
                if (arah == Vector3Int.up || (tm.HasTile(c + Vector3Int.up) && tm.HasTile(c + Vector3Int.down)))
                {
                    Sprite s = tm.GetSprite(c);
                    if (s != null) return s;
                }
            }
            return null;
        }

        private static void Tanah(float x0, float x1, float y)
        {
            if (ubinTanah == null) return;
            for (float x = x0; x < x1; x += 32f) GambarSprite(ubinTanah, new Rect(x, y, 32f, 32f), Color.white);
        }

        /// <summary>Gambar ubin berukuran 32 satuan (1 piksel sprite = 2 satuan) dalam kotak kolom × baris.</summary>
        private static void Ubin(Sprite s, float x, float y, int kolom, int baris, Color cadangan, Color? warna = null)
        {
            for (int i = 0; i < kolom; i++)
            for (int j = 0; j < baris; j++)
            {
                var r = new Rect(x + i * 32f, y + j * 32f, 32f, 32f);
                if (s != null) GambarSprite(s, r, warna ?? Color.white);
            }
        }

        private static void GambarSprite(Sprite s, Rect r, Color warna)
        {
            Rect tr = s.textureRect;
            var uv = new Rect(tr.x / s.texture.width, tr.y / s.texture.height, tr.width / s.texture.width, tr.height / s.texture.height);
            Color lama = GUI.color;
            GUI.color = warna;
            GUI.DrawTextureWithTexCoords(r, s.texture, uv);
            GUI.color = lama;
        }

        private static Sprite Frame(Sprite[] frames, float t, float fps)
        {
            if (frames == null || frames.Length == 0) return null;
            if (fps <= 0f) return frames[0];
            return frames[Mathf.FloorToInt(t * fps) % frames.Length];
        }

        /// <summary>Gambar Rein (badan lalu rambut berwarna) dengan kaki di <paramref name="kaki"/>.</summary>
        private static void Rein(Sprite badan, Sprite rambut, float tengahX, float kaki, bool hadapKiri, Color? warna = null)
        {
            if (badan == null) return;
            Color w = warna ?? Color.white;
            SpriteDiGambar(badan, tengahX, kaki, hadapKiri, w);
            if (rambut != null)
            {
                Color hc = anim != null ? anim.HairColor : Color.white;
                SpriteDiGambar(rambut, tengahX, kaki, hadapKiri, new Color(hc.r * w.r, hc.g * w.g, hc.b * w.b, w.a));
            }
        }

        private static void SpriteDiGambar(Sprite s, float tengahX, float kaki, bool hadapKiri, Color warna)
        {
            Rect tr = s.textureRect;
            float lebar = tr.width * Skala, tinggi = tr.height * Skala;
            // Pivot sprite (biasanya di kaki) ditaruh tepat di titik kaki.
            float px = s.pivot.x * Skala, py = s.pivot.y * Skala;
            var r = new Rect(Mathf.Round(tengahX - (hadapKiri ? lebar - px : px)), Mathf.Round(kaki - (tinggi - py)), lebar, tinggi);
            var uv = new Rect(tr.x / s.texture.width, tr.y / s.texture.height, tr.width / s.texture.width, tr.height / s.texture.height);
            if (hadapKiri) { uv.x += uv.width; uv.width = -uv.width; }
            Color lama = GUI.color;
            GUI.color = warna;
            GUI.DrawTextureWithTexCoords(r, s.texture, uv);
            GUI.color = lama;
        }
    }
}
