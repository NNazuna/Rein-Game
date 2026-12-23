using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Rein.EditorTools
{
    /// <summary>
    /// Mengganti gambar properti, NPC, dan objek mekanik dengan potongan aset gratis (lisensi di
    /// D:\Skripsi\referensi\assets Rein). Lembar sumber ada di folder "Sumber" tiap kategori.
    /// File PNG lama ditimpa (GUID tetap) dan pivotnya disesuaikan supaya dasar gambar tetap di tempat yang sama
    /// di scene walaupun ukurannya berubah. Aset OPP2017 digambar untuk karakter ±2× lebih besar dari Rein,
    /// jadi diperkecil setengah dengan cara yang menjaga garis tepi.
    /// </summary>
    public static class ReinPropReskin
    {
        private const string Art = "Assets/Art/";

        [MenuItem("Rein/Ganti Properti, NPC & Objek dengan Aset Gratis")]
        public static void Run()
        {
            // ---- Desa (prolog) ----
            Save("Properti/Desa/Warung_Meja", Trim(Cell("Petak/Sumber/Castle", 1, 4, 3, 1)));
            Save("Properti/Desa/Bangku", Trim(Cell("Petak/Sumber/Castle", 3, 7, 1, 1)));
            Save("Properti/Desa/Lampu_Jalan", Half(Trim(Px("Properti/Sumber/OPP_DesaObjek", 0, 128, 32, 128))));
            Save("Properti/Desa/Papan_Jalur", Trim(Stack(Cell("Petak/Sumber/Castle", 5, 7, 3, 1), Cell("Petak/Sumber/Castle", 6, 8, 2, 1), 16)));

            // ---- Candi, jembatan, tebing ----
            Save("Properti/Candi/Prasasti", Quarters(Src("Petak/Sumber/Temple"), 3, 2));
            Save("Properti/Candi/Air", Cell("Petak/Sumber/Nature", 5, 5, 1, 1));
            Save("Properti/Jembatan & Tebing/Jembatan_Tiang", Trim(Cell("Petak/Sumber/Castle", 7, 4, 1, 2)));
            Texture2D rope = Trim(Rotate(Cell("Petak/Sumber/Castle", 7, 0, 1, 1)));
            Save("Properti/Jembatan & Tebing/Jembatan_Tali", rope);
            Save("Properti/Jembatan & Tebing/Tali", rope);

            // ---- Ruang konseling ----
            Save("Properti/Konseling/Bangku_Konseling", Trim(Cell("Petak/Sumber/Castle", 4, 4, 3, 1)));
            Save("Properti/Konseling/Jendela_Besar", Trim(Px("Properti/Sumber/rcpstd_Perabot", 365, 138, 42, 42)));
            Save("Properti/Konseling/Lampu_Gantung", Trim(Px("Properti/Sumber/rcpstd_Perabot", 190, 63, 22, 22)));
            Save("Properti/Konseling/Papan_Pengumuman", Trim(Px("Properti/Sumber/rcpstd_Perabot", 333, 301, 40, 32)));
            Texture2D wood = Src("UI/Sumber/Kenney_Ancient_Brown");
            Save("Properti/Konseling/Papan_Nama", NineSlice(wood, 4, 75, 11));
            Save("Properti/Konseling/Papan_Nama_Lebar", NineSlice(wood, 4, 112, 16));

            // ---- Ruang ujian ----
            Save("Properti/Ujian/Meja_Ujian", Trim(Src("Properti/Sumber/Brysia_Meja")));
            Save("Properti/Ujian/Kursi_Ujian", Trim(Src("Properti/Sumber/Brysia_Kursi")));
            Save("Properti/Ujian/Papan_Tulis", Chalkboard(wood, 72, 36));

            // ---- NPC & properti yang ukurannya diatur terhadap Rein ----
            FixSizes();

            // ---- Objek mekanik (diwarnai gim, jadi dibuat abu-abu terang) ----
            Save("Objek/Spike", Fit(Grey(Cell("Petak/Sumber/Dungeon", 2, 6, 1, 1), 2.4f), 16, 16, true));
            Save("Objek/Fragment", Grey(Cell("Petak/Sumber/Temple", 6, 3, 1, 1), 1.9f));
            Save("Objek/Ring", Fit(Px("UI/Sumber/Kenney_UIpack", 90, 90, 16, 16), 24, 24, false));
            Texture2D stake = Fit(Grey(Trim(Rotate(Src("Properti/Sumber/Gothicvania_Dagger"))), 1.6f), 16, 16, false);
            Save("Objek/Anchor", stake);
            Save("Objek/BatuNapas", Tint(Cell("Petak/Sumber/Temple", 3, 5, 1, 1), new Color(0.55f, 1f, 0.95f)));
            Save("Objek/Tile_Cracked", Grey(Cell("Petak/Sumber/Dungeon", 1, 7, 1, 1), 2.2f));
            Save("Objek/Crumble", Cell("Petak/Sumber/Temple", 8, 1, 1, 1));
            Save("Objek/AnchorBlock", Stamp(Grey(Cell("Petak/Sumber/Cave", 0, 8, 1, 1), 2.1f), stake, new Color(0.22f, 0.2f, 0.26f)));

            // ---- Petak interior & papan licin ----
            Save("Petak/Dinding_Sage", Cell("Properti/Sumber/OPP_Dinding", 7, 5, 1, 1));
            Save("Petak/Lambri_Kayu", Cell("Properti/Sumber/OPP_Dinding", 8, 13, 1, 1));
            Save("Petak/Lis_Kayu", Cell("Properti/Sumber/OPP_Ruang", 1, 13, 1, 1));
            Save("Petak/Plafon", Cell("Properti/Sumber/OPP_Ruang", 1, 1, 1, 1));
            Save("Petak/Plafon_Lis", Cell("Properti/Sumber/OPP_Ruang", 0, 2, 1, 1));
            Save("Petak/Lantai_Kayu", Cell("Petak/Sumber/Temple", 1, 0, 1, 1));
            Save("Petak/Tile_Ice", Cell("Petak/Sumber/Temple", 1, 0, 1, 1));

            BuildFog();
            // Penanda mekanik, papan jalur, jembatan, kabut & NPC digambar sendiri (menimpa versi paket di atas).
            ReinPixelArt.BuildAll();

            AssetDatabase.SaveAssets();
            Debug.Log("[Rein] Properti, NPC, dan objek diganti dengan aset gratis.");
        }

        /// <summary>
        /// Tinggi tampak Rein ±25 px (remaja 16 th ≈ 155 cm, jadi 1 px ≈ 6,5 cm). Tokoh dan properti yang dekat dengan Rein
        /// disamakan skalanya: Bagas (21 th, ≈170 cm) 27 px, Mbah Sum (≈145 cm) 23 px, pengawas 27 px, peserta 25 px,
        /// pintu ±32 px (≈2 m), warung 46 px (≈3 m), tanaman pot 16 px (≈1 m), jam dinding 9 px.
        /// Bagas, Mbah Sum, dan siluet ruang ujian dari paket Pedrodis (proporsi manusia), lihat <see cref="ReinPixelArt.BuildPeople"/>.
        /// </summary>
        [MenuItem("Rein/Sesuaikan Ukuran NPC & Properti terhadap Rein")]
        public static void FixSizes()
        {
            ReinPixelArt.BuildPeople();

            // Pintu & kusen ruang konseling dari paket dinding OPP (sama dengan dinding ruangannya).
            Save("Properti/Konseling/Pintu_Konseling", Half(Trim(Px("Properti/Sumber/OPP_Dinding", 30, 188, 36, 72))));
            Save("Properti/Konseling/Kusen_Pintu", Half(Trim(Px("Properti/Sumber/OPP_Dinding", 22, 272, 52, 80))));
            Save("Properti/Konseling/Jam_Dinding", ScaleTo(Trim(Px("Properti/Sumber/rcpstd_Perabot", 150, 62, 20, 20)), 9));
            Save("Properti/Desa/Warung_Mbah_Sum", ScaleTo(Trim(Px("Properti/Sumber/OPP_DesaObjek", 0, 0, 96, 128)), 46));
            Save("Properti/Konseling/Tanaman_Pot", ScaleTo(Trim(Px("Properti/Sumber/rcpstd_Perabot", 78, 107, 22, 40)), 16));
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Gumpalan kabut kejaran Gema: tekstur kabut Stealthix, dibalik supaya pekat di bawah, lalu tepinya
        /// dipudarkan melingkar supaya tidak tampak sebagai kotak.
        /// </summary>
        public static void BuildFog()
        {
            Save("Efek/Fog_Soft", Feather(Shrink(FlipY(Src("Latar/Parallax/Kabut/Fog_Hard_256x150")), 4)));
        }

        /// <summary>Pudarkan alfa ke arah tepi (elips), bertingkat supaya tetap terasa piksel.</summary>
        private static Texture2D Feather(Texture2D t)
        {
            var o = New(t.width, t.height);
            float cx = (t.width - 1) / 2f, cy = (t.height - 1) / 2f;
            for (int y = 0; y < t.height; y++)
                for (int x = 0; x < t.width; x++)
                {
                    float dx = (x - cx) / (cx + 0.5f), dy = (y - cy) / (cy + 0.5f);
                    float k = Mathf.Clamp01(1f - (dx * dx + dy * dy));
                    k = Mathf.Round(k * k * 6f) / 6f;
                    Color c = t.GetPixel(x, y);
                    c.a = Mathf.Max(c.a, 0.55f) * k;
                    o.SetPixel(x, y, c);
                }
            o.Apply();
            return o;
        }

        // ================= sumber & potong =================

        internal static Texture2D Src(string name)
        {
            string path = Art + name + ".png";
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!ti.isReadable) { ti.isReadable = true; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Potong kotak piksel; x,y dari kiri ATAS lembar.</summary>
        internal static Texture2D Px(string sheet, int x, int yTop, int w, int h)
        {
            Texture2D t = Src(sheet);
            return Crop(t, x, t.height - yTop - h, w, h);
        }

        /// <summary>Potong sel grid 16 px; kolom & baris dari kiri atas.</summary>
        internal static Texture2D Cell(string sheet, int col, int row, int cols, int rows) => Px(sheet, col * 16, row * 16, cols * 16, rows * 16);

        internal static Texture2D Crop(Texture2D t, int x, int y, int w, int h)
        {
            var o = New(w, h);
            o.SetPixels(t.GetPixels(x, y, w, h));
            o.Apply();
            return o;
        }

        internal static Texture2D New(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            t.SetPixels(new Color[w * h]);
            return t;
        }

        private static RectInt Bounds(Texture2D t)
        {
            int x0 = t.width, y0 = t.height, x1 = -1, y1 = -1;
            for (int y = 0; y < t.height; y++)
                for (int x = 0; x < t.width; x++)
                    if (t.GetPixel(x, y).a > 0.1f) { x0 = Mathf.Min(x0, x); y0 = Mathf.Min(y0, y); x1 = Mathf.Max(x1, x); y1 = Mathf.Max(y1, y); }
            return x1 < 0 ? new RectInt(0, 0, t.width, t.height) : new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        }

        internal static Texture2D Trim(Texture2D t)
        {
            RectInt b = Bounds(t);
            return Crop(t, b.x, b.y, b.width, b.height);
        }

        /// <summary>Potong semua frame dengan kotak gabungan yang sama supaya animasi tidak bergoyang.</summary>
        internal static List<Texture2D> TrimCommon(List<Texture2D> frames)
        {
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = 0, y1 = 0;
            foreach (Texture2D f in frames) { RectInt b = Bounds(f); x0 = Mathf.Min(x0, b.x); y0 = Mathf.Min(y0, b.y); x1 = Mathf.Max(x1, b.xMax); y1 = Mathf.Max(y1, b.yMax); }
            return frames.Select(f => Crop(f, x0, y0, x1 - x0, y1 - y0)).ToList();
        }

        /// <summary>Buang warna latar padat (lembar sprite yang tidak transparan).</summary>
        private static Texture2D Key(Texture2D t, Color bg)
        {
            Color[] px = t.GetPixels();
            for (int i = 0; i < px.Length; i++) if ((px[i] - bg).maxColorComponent < 0.03f) px[i] = Color.clear;
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        // ================= ubah gambar =================

        private static float Lum(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;

        /// <summary>Perkecil setengah: garis tepi gelap dipertahankan, selain itu warna terbanyak.</summary>
        internal static Texture2D Half(Texture2D t)
        {
            var o = New((t.width + 1) / 2, (t.height + 1) / 2);
            var cols = new List<Color>(4);
            for (int y = 0; y < o.height; y++)
                for (int x = 0; x < o.width; x++)
                {
                    cols.Clear();
                    Color darkest = Color.clear;
                    float dark = 9f;
                    for (int dy = 0; dy < 2; dy++)
                        for (int dx = 0; dx < 2; dx++)
                        {
                            int sx = x * 2 + dx, sy = y * 2 + dy;
                            if (sx >= t.width || sy >= t.height) continue;
                            Color c = t.GetPixel(sx, sy);
                            if (c.a < 0.5f) continue;
                            cols.Add(c);
                            if (Lum(c) < dark) { dark = Lum(c); darkest = c; }
                        }
                    if (cols.Count < 2) continue;
                    if (dark < 0.18f) { o.SetPixel(x, y, darkest); continue; }
                    Color mode = cols[0];
                    int best = 0;
                    foreach (Color a in cols)
                    {
                        int n = cols.Count(b => (a - b).maxColorComponent < 0.04f);
                        if (n > best) { best = n; mode = a; }
                    }
                    o.SetPixel(x, y, mode);
                }
            o.Apply();
            return o;
        }

        /// <summary>
        /// Perkecil ke tinggi tertentu dengan faktor bebas (mis. 2,4×), aturannya sama dengan <see cref="Half"/>:
        /// garis tepi gelap dipertahankan, selain itu warna terbanyak, supaya piksel tetap tegas.
        /// </summary>
        internal static Texture2D ScaleTo(Texture2D t, int height)
        {
            float f = t.height / (float)height;
            var o = New(Mathf.Max(1, Mathf.RoundToInt(t.width / f)), height);
            var cols = new List<Color>(16);
            for (int y = 0; y < o.height; y++)
                for (int x = 0; x < o.width; x++)
                {
                    int x0 = Mathf.FloorToInt(x * f), x1 = Mathf.Max(x0 + 1, Mathf.FloorToInt((x + 1) * f));
                    int y0 = Mathf.FloorToInt(y * f), y1 = Mathf.Max(y0 + 1, Mathf.FloorToInt((y + 1) * f));
                    cols.Clear();
                    Color darkest = Color.clear;
                    float dark = 9f;
                    for (int sy = y0; sy < Mathf.Min(y1, t.height); sy++)
                        for (int sx = x0; sx < Mathf.Min(x1, t.width); sx++)
                        {
                            Color c = t.GetPixel(sx, sy);
                            if (c.a < 0.5f) continue;
                            cols.Add(c);
                            if (Lum(c) < dark) { dark = Lum(c); darkest = c; }
                        }
                    if (cols.Count * 2 < (x1 - x0) * (y1 - y0)) continue;
                    if (dark < 0.18f) { o.SetPixel(x, y, darkest); continue; }
                    Color mode = cols[0];
                    int best = 0;
                    foreach (Color a in cols)
                    {
                        int n = cols.Count(b => (a - b).maxColorComponent < 0.04f);
                        if (n > best) { best = n; mode = a; }
                    }
                    o.SetPixel(x, y, mode);
                }
            o.Apply();
            return o;
        }

        /// <summary>Perkecil dengan rata-rata kotak (untuk gambar lembut/transparan seperti kabut).</summary>
        private static Texture2D Shrink(Texture2D t, int k)
        {
            var o = New(t.width / k, t.height / k);
            for (int y = 0; y < o.height; y++)
                for (int x = 0; x < o.width; x++)
                {
                    Color sum = Color.clear;
                    for (int dy = 0; dy < k; dy++)
                        for (int dx = 0; dx < k; dx++) sum += t.GetPixel(x * k + dx, y * k + dy);
                    o.SetPixel(x, y, sum / (k * k));
                }
            o.Apply();
            return o;
        }

        internal static Texture2D FlipY(Texture2D t)
        {
            var o = New(t.width, t.height);
            for (int y = 0; y < t.height; y++) o.SetPixels(0, t.height - 1 - y, t.width, 1, t.GetPixels(0, y, t.width, 1));
            o.Apply();
            return o;
        }

        internal static Texture2D Rotate(Texture2D t)
        {
            var o = New(t.height, t.width);
            for (int y = 0; y < t.height; y++)
                for (int x = 0; x < t.width; x++)
                    o.SetPixel(y, t.width - 1 - x, t.GetPixel(x, y));
            o.Apply();
            return o;
        }

        private static Texture2D Grey(Texture2D t, float bright)
        {
            Color[] px = t.GetPixels();
            for (int i = 0; i < px.Length; i++) { float v = Mathf.Clamp01(Lum(px[i]) * bright); px[i] = new Color(v, v, v, px[i].a); }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        private static Texture2D Tint(Texture2D t, Color k)
        {
            Color[] px = t.GetPixels();
            for (int i = 0; i < px.Length; i++) px[i] = new Color(px[i].r * k.r, px[i].g * k.g, px[i].b * k.b, px[i].a);
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        internal static Texture2D Silhouette(Texture2D t)
        {
            Texture2D o = Crop(t, 0, 0, t.width, t.height);
            Color[] px = o.GetPixels();
            for (int i = 0; i < px.Length; i++) if (px[i].a > 0.1f) px[i] = new Color(0.08f, 0.08f, 0.12f, 1f);
            o.SetPixels(px);
            o.Apply();
            return o;
        }

        /// <summary>Letakkan gambar di kanvas w×h (rata bawah bila <paramref name="bottom"/>, selain itu di tengah).</summary>
        private static Texture2D Fit(Texture2D t, int w, int h, bool bottom)
        {
            Texture2D art = Trim(t);
            var o = New(w, h);
            int ox = (w - art.width) / 2, oy = bottom ? 0 : (h - art.height) / 2;
            for (int y = 0; y < art.height; y++)
                for (int x = 0; x < art.width; x++)
                    if (x + ox >= 0 && x + ox < w && y + oy >= 0 && y + oy < h) o.SetPixel(x + ox, y + oy, art.GetPixel(x, y));
            o.Apply();
            return o;
        }

        /// <summary>Tempelkan siluet <paramref name="icon"/> berwarna <paramref name="ink"/> di tengah balok.</summary>
        private static Texture2D Stamp(Texture2D block, Texture2D icon, Color ink)
        {
            int ox = (block.width - icon.width) / 2, oy = (block.height - icon.height) / 2;
            for (int y = 0; y < icon.height; y++)
                for (int x = 0; x < icon.width; x++)
                    if (icon.GetPixel(x, y).a > 0.5f) block.SetPixel(x + ox, y + oy, ink);
            block.Apply();
            return block;
        }

        /// <summary>Tumpuk <paramref name="top"/> di atas <paramref name="bottom"/>; bagian bawah digeser <paramref name="bottomX"/> px.</summary>
        private static Texture2D Stack(Texture2D top, Texture2D bottom, int bottomX)
        {
            var o = New(Mathf.Max(top.width, bottom.width + bottomX), top.height + bottom.height);
            o.SetPixels(bottomX, 0, bottom.width, bottom.height, bottom.GetPixels());
            o.SetPixels(0, bottom.height, top.width, top.height, top.GetPixels());
            o.Apply();
            return o;
        }

        /// <summary>Balok 32×32 dari empat sudut blok 3×3 (kolom/baris kiri atas blok).</summary>
        private static Texture2D Quarters(Texture2D sheet, int col, int row)
        {
            var o = New(32, 32);
            void Put(int c, int r, int ox, int oy) => o.SetPixels(ox, oy, 16, 16, sheet.GetPixels(c * 16, sheet.height - (r + 1) * 16, 16, 16));
            Put(col, row, 0, 16);
            Put(col + 2, row, 16, 16);
            Put(col, row + 2, 0, 0);
            Put(col + 2, row + 2, 16, 0);
            o.Apply();
            return o;
        }

        internal static Texture2D NineSlice(Texture2D src, int b, int w, int h)
        {
            var o = New(w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int sx = x < b ? x : x >= w - b ? src.width - (w - x) : b + (x - b) % (src.width - 2 * b);
                    int sy = y < b ? y : y >= h - b ? src.height - (h - y) : b + (y - b) % (src.height - 2 * b);
                    o.SetPixel(x, y, src.GetPixel(sx, sy));
                }
            o.Apply();
            return o;
        }

        private static Texture2D Chalkboard(Texture2D wood, int w, int h)
        {
            Texture2D o = NineSlice(wood, 4, w, h);
            for (int y = 4; y < h - 4; y++)
                for (int x = 4; x < w - 4; x++)
                    o.SetPixel(x, y, (x + y * 3) % 23 == 0 ? new Color(0.22f, 0.34f, 0.28f) : new Color(0.16f, 0.26f, 0.21f));
            o.Apply();
            return o;
        }

        // ================= simpan =================

        /// <summary>
        /// Timpa PNG lama. Pivot diatur supaya dasar gambar baru berada di tempat dasar gambar lama
        /// (properti berpivot tengah tidak melayang/tenggelam saat ukurannya berubah).
        /// </summary>
        internal static void Save(string name, Texture2D art)
        {
            string path = Art + name + ".png";
            if (Protected(path)) return;
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            float bottomPx = 0f;
            bool single = true;
            if (ti != null)
            {
                var old = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                var s = new TextureImporterSettings();
                ti.ReadTextureSettings(s);
                single = ti.spriteImportMode != SpriteImportMode.Multiple;
                Vector2 pivot = (SpriteAlignment)s.spriteAlignment switch
                {
                    SpriteAlignment.Custom => s.spritePivot,
                    SpriteAlignment.BottomCenter or SpriteAlignment.BottomLeft or SpriteAlignment.BottomRight => new Vector2(0.5f, 0f),
                    _ => new Vector2(0.5f, 0.5f),
                };
                bottomPx = pivot.y * old.height;
            }
            File.WriteAllBytes(path, art.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            ti = (TextureImporter)AssetImporter.GetAtPath(path);
            Basic(ti);
            if (single)
            {
                var s = new TextureImporterSettings();
                ti.ReadTextureSettings(s);
                s.spriteMode = (int)SpriteImportMode.Single;
                s.spriteAlignment = (int)SpriteAlignment.Custom;
                s.spritePivot = new Vector2(0.5f, Mathf.Clamp(bottomPx / art.height, -4f, 4f));
                s.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings(s);
            }
            ti.SaveAndReimport();
            MarkToolMade(path);
        }

        /// <summary>Lembar animasi NPC: frame berjajar mendatar, dipotong ulang dengan nama lama (referensi tetap), pivot di kaki.</summary>
        internal static void SaveFrames(string name, List<Texture2D> frames)
        {
            string path = Art + name + ".png";
            if (Protected(path)) return;
            string baseName = Path.GetFileNameWithoutExtension(path);
            int fw = frames[0].width, fh = frames[0].height;
            Sprite oldFrame = AssetDatabase.LoadAllAssetRepresentationsAtPath(path).OfType<Sprite>().FirstOrDefault();
            float bottomPx = oldFrame != null ? oldFrame.pivot.y : 0f;
            var sheet = New(fw * frames.Count, fh);
            for (int i = 0; i < frames.Count; i++) sheet.SetPixels(i * fw, 0, fw, fh, frames[i].GetPixels());
            sheet.Apply();
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            Basic(ti);
            ti.spriteImportMode = SpriteImportMode.Multiple;
#pragma warning disable CS0618
            ti.spritesheet = Enumerable.Range(0, frames.Count).Select(i => new SpriteMetaData
            {
                name = $"{baseName}_{i}",
                rect = new Rect(i * fw, 0, fw, fh),
                alignment = (int)SpriteAlignment.Custom,
                pivot = new Vector2(0.5f, bottomPx / fh),
            }).ToArray();
#pragma warning restore CS0618
            ti.SaveAndReimport();
            MarkToolMade(path);
        }

        /// <summary>
        /// Pengaman gambar buatan pengguna: PNG hanya boleh ditimpa alat bila belum ada, atau isinya masih persis hasil
        /// alat (cap MD5 di userData importer). Begitu PNG ditimpa gambar sendiri, capnya tidak cocok lagi dan file dilewati.
        /// </summary>
        public static bool Protected(string path)
        {
            if (!File.Exists(path)) return false;
            AssetImporter imp = AssetImporter.GetAtPath(path);
            if (imp != null && imp.userData == ToolMark(path)) return false;
            Debug.Log("[Rein] Dilewati, gambar buatanmu tidak ditimpa: " + path);
            return true;
        }

        public static void MarkToolMade(string path)
        {
            AssetImporter imp = AssetImporter.GetAtPath(path);
            if (imp == null) return;
            imp.userData = ToolMark(path);
            imp.SaveAndReimport();
        }

        private static string ToolMark(string path)
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            return "rein-alat:" + System.BitConverter.ToString(md5.ComputeHash(File.ReadAllBytes(path))).Replace("-", "");
        }

        private static void Basic(TextureImporter ti)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spritePixelsPerUnit = 16;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
        }
    }
}
