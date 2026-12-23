using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Rein.EditorTools
{
    /// <summary>
    /// Memasang aset gratis untuk penanda mekanik (bintang, cincin, blok jangkar, papan runtuh), papan jalur, jembatan
    /// tipis, prasasti, efek layar cemas (vinyet), dan suara; NPC Pedrodis yang diwarnai ulang; kabut buatan sendiri
    /// (noise ber-dither, disetujui pengguna). Sumber & lisensi tiap aset: D:\Skripsi\referensi\assets Rein.
    /// Menu: Rein > Pasang Aset Mekanik, Papan, Jembatan, Efek, Suara & NPC.
    /// </summary>
    public static class ReinPixelArt
    {
        private const string Art = "Assets/Art/";

        [MenuItem("Rein/Pasang Aset Mekanik, Papan, Jembatan, Efek, Suara & NPC")]
        public static void BuildAll()
        {
            BuildMechanics();
            BuildSign();
            BuildBridge();
            BuildMonument();
            BuildFog();
            BuildPeople();
            BuildEffects();
            AssetDatabase.SaveAssets();
            AssignScene();
            ReinSfx.Install();
            Debug.Log("[Rein] Aset mekanik, papan, jembatan, prasasti, efek, suara, kabut & NPC dipasang ulang.");
        }

        /// <summary>Hanya penanda mekanik & vinyet (tanpa menyentuh properti/NPC), lalu pasang ke scene.</summary>
        [MenuItem("Rein/Pasang Ulang Penanda Mekanik & Vinyet")]
        public static void BuildMechanicsAndEffects()
        {
            BuildMechanics();
            BuildEffects();
            AssetDatabase.SaveAssets();
            AssignScene();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[Rein] Penanda mekanik & vinyet dipasang ulang.");
        }

        /// <summary>
        /// Dua tekstur dasar buatan sendiri: Glow (lingkaran cahaya putih 32×32, alfa = (1 − jarak/16)² dari tengah,
        /// diwarnai gim untuk lampu & cahaya pintu) dan Pixel (4×4 putih untuk partikel, garis, kotak). Hasilnya sama
        /// persis dengan berkas yang sudah dipakai; kode ini menjadi bukti cara pembuatannya.
        /// </summary>
        [MenuItem("Rein/Buat Ulang Tekstur Dasar (Glow & Pixel)")]
        public static void BuildBasicTextures()
        {
            var glow = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(16f, 16f));
                    float a = Mathf.Clamp01(1f - d / 16f);
                    glow.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            glow.Apply();
            WriteKeepImport(Art + "Efek/Glow.png", glow);

            var px = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            px.SetPixels(Enumerable.Repeat(Color.white, 16).ToArray());
            px.Apply();
            WriteKeepImport(Art + "Efek/Pixel.png", px);
        }

        /// <summary>Timpa PNG tanpa mengubah pengaturan impornya (sprite, pivot, irisan tetap).</summary>
        private static void WriteKeepImport(string path, Texture2D tex)
        {
            if (ReinPropReskin.Protected(path)) return;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            ReinPropReskin.MarkToolMade(path);
        }

        // ================= kanvas =================

        /// <summary>Kanvas piksel kecil; koordinat y dihitung dari ATAS supaya mudah digambar.</summary>
        private class Canvas
        {
            public readonly int w, h;
            public readonly Color[] px;
            public Canvas(int w, int h) { this.w = w; this.h = h; px = new Color[w * h]; }
            public bool In(int x, int y) => x >= 0 && y >= 0 && x < w && y < h;
            public Color Get(int x, int y) => In(x, y) ? px[(h - 1 - y) * w + x] : Color.clear;
            public void Set(int x, int y, Color c) { if (In(x, y)) px[(h - 1 - y) * w + x] = c; }
            public void Rect(int x0, int y0, int x1, int y1, Color c) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Set(x, y, c); }
            public Texture2D Tex()
            {
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                t.SetPixels(px);
                t.Apply();
                return t;
            }

            /// <summary>Beri garis tepi 1 px di luar piksel yang terisi (tetangga 4 arah).</summary>
            public void Outline(Color c)
            {
                var add = new List<Vector2Int>();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        if (Get(x, y).a > 0f) continue;
                        if (Get(x - 1, y).a > 0f || Get(x + 1, y).a > 0f || Get(x, y - 1).a > 0f || Get(x, y + 1).a > 0f)
                            add.Add(new Vector2Int(x, y));
                    }
                foreach (Vector2Int p in add) Set(p.x, p.y, c);
            }
        }

        private static Color G(float v, float a = 1f) => new(v, v, v, a);

        private static Color Rgb(int r, int g, int b, float a = 1f) => new(r / 255f, g / 255f, b / 255f, a);

        // Kayu (papan, jembatan, papan runtuh).
        private static readonly Color WoodLine = Rgb(46, 28, 22), WoodDark = Rgb(98, 62, 40), WoodMid = Rgb(138, 92, 56),
            WoodLight = Rgb(176, 124, 74), WoodHi = Rgb(206, 158, 98), Nail = Rgb(196, 190, 176);

        // ================= mekanik (buatan sendiri, dipilih pengguna) =================

        /// <summary>
        /// Penanda mekanik digambar sendiri (pengguna lebih suka versi ini daripada aset paket, 25 Okt): bintang, cincin,
        /// blok jangkar padat + versi tembus bergaris putus-putus, papan runtuh. Putih/abu terang karena diwarnai gim.
        /// </summary>

        private static void BuildMechanics()
        {
            // Bintang (kenangan): bintang lima sudut putih bergaris tepi tegas, kilau di kiri atas.
            var star = new Canvas(16, 16);
            Vector2 sc = new(8f, 8.6f);
            var poly = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float ang = (-90f + i * 36f) * Mathf.Deg2Rad, r = i % 2 == 0 ? 7.6f : 3.2f;
                poly[i] = sc + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
            }
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    if (!InPoly(p, poly)) continue;
                    float d = (p.x - sc.x) + (p.y - sc.y);
                    star.Set(x, y, d > 2.5f ? G(0.74f) : d < -3.5f ? G(1f) : G(0.92f));
                }
            star.Set(7, 5, G(1f)); star.Set(6, 6, G(1f)); star.Set(7, 6, G(1f));
            star.Outline(G(0.3f));
            ReinPropReskin.Save("Objek/Fragment", star.Tex());

            // Cincin (pembuka gerbang): gelang tebal 3 px, terang di kiri atas, bergaris tepi dalam & luar.
            var ring = new Canvas(24, 24);
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 24; x++)
                {
                    float dx = x + 0.5f - 12f, dy = y + 0.5f - 12f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < 6.9f || d > 10.2f) continue;
                    float lit = (-dx - dy) / (d + 0.001f);
                    ring.Set(x, y, lit > 0.45f ? G(1f) : lit < -0.45f ? G(0.72f) : G(0.88f));
                }
            ring.Set(6, 6, G(1f)); ring.Set(7, 5, G(1f));
            ring.Outline(G(0.3f));
            ReinPropReskin.Save("Objek/Ring", ring.Tex());

            // Blok jangkar padat: kotak terang berbingkai timbul + simbol jangkar.
            var block = new Canvas(16, 16);
            block.Rect(0, 0, 15, 15, G(0.25f));
            block.Rect(1, 1, 14, 14, G(0.86f));
            block.Rect(1, 1, 14, 1, G(1f)); block.Rect(1, 1, 1, 14, G(1f));
            block.Rect(1, 14, 14, 14, G(0.6f)); block.Rect(14, 1, 14, 14, G(0.6f));
            DrawAnchor(block, G(0.32f));
            ReinPropReskin.Save("Objek/AnchorBlock", block.Tex());

            // Blok jangkar tembus: hanya garis putus-putus + simbol samar, jelas berbeda dari yang padat.
            var ghost = new Canvas(16, 16);
            for (int i = 0; i < 16; i++)
            {
                if (i / 2 % 2 != 0) continue;
                ghost.Set(i, 0, G(1f)); ghost.Set(i, 15, G(1f)); ghost.Set(0, i, G(1f)); ghost.Set(15, i, G(1f));
            }
            DrawAnchor(ghost, G(1f, 0.55f));
            SaveNew("Objek/AnchorBlock_Hantu", ghost.Tex(), new Vector2(0.5f, 0.5f));

            // Papan runtuh: dua bilah papan kayu berpaku dengan retakan, jelas beda dari blok jangkar.
            var crumble = new Canvas(16, 16);
            crumble.Rect(0, 0, 15, 15, WoodLine);
            foreach (int top in new[] { 1, 8 })
            {
                crumble.Rect(1, top, 14, top + 6, WoodMid);
                crumble.Rect(1, top, 14, top, WoodHi);
                crumble.Rect(1, top + 6, 14, top + 6, WoodDark);
                for (int x = 3; x < 14; x += 4) crumble.Set(x, top + 3, WoodDark);
                crumble.Set(2, top + 2, Nail); crumble.Set(13, top + 2, Nail);
            }
            crumble.Rect(1, 7, 14, 7, WoodLine);
            foreach (var p in new[] { (9, 2), (9, 3), (8, 4), (8, 5), (9, 9), (10, 10), (10, 11), (9, 12) }) crumble.Set(p.Item1, p.Item2, WoodLine);
            ReinPropReskin.Save("Objek/Crumble", crumble.Tex());
        }

        private static void DrawAnchor(Canvas c, Color col)
        {
            foreach (var p in new[] { (7, 3), (8, 3), (6, 4), (9, 4), (7, 5), (8, 5) }) c.Set(p.Item1, p.Item2, col);
            c.Rect(7, 6, 8, 11, col);
            c.Rect(5, 7, 10, 7, col);
            c.Set(4, 10, col); c.Set(11, 10, col);
            c.Rect(4, 11, 5, 11, col); c.Rect(10, 11, 11, 11, col);
            c.Rect(5, 12, 10, 12, col);
        }

        private static bool InPoly(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        // ================= papan jalur =================

        /// <summary>Papan jalur pendakian: papan kayu Kenney (9-slice) di atas dua tiang dari papan kayu RottingPixels Castle.</summary>
        private static void BuildSign()
        {
            var s = new Canvas(48, 30);
            Color[] post = NarrowPost(17);
            foreach (int x0 in new[] { 7, 35 })
                for (int y = 0; y < 17; y++)
                    for (int x = 0; x < 6; x++) s.Set(x0 + x, 13 + y, post[(16 - y) * 6 + x]);
            Texture2D board = ReinPropReskin.NineSlice(ReinPropReskin.Src("UI/Sumber/Kenney_Ancient_Brown"), 4, 48, 14);
            for (int y = 0; y < 14; y++)
                for (int x = 0; x < 48; x++)
                {
                    Color b = board.GetPixel(x, 13 - y);
                    if (b.a > 0f) s.Set(x, y, b);
                }
            ReinPropReskin.Save("Properti/Desa/Papan_Jalur", s.Tex());
        }

        /// <summary>Tiang ramping 6 px: 3 kolom kiri + 3 kolom kanan papan kayu Castle (garis tepinya tetap), setinggi <paramref name="h"/>.</summary>
        private static Color[] NarrowPost(int h)
        {
            Texture2D plank = ReinPropReskin.Trim(ReinPropReskin.Cell("Petak/Sumber/Castle", 7, 4, 1, 2));
            var o = new Color[6 * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < 6; x++)
                {
                    int sx = x < 3 ? x : plank.width - 6 + x;
                    o[y * 6 + x] = plank.GetPixel(sx, plank.height - h + y);
                }
            return o;
        }

        // ================= jembatan =================

        /// <summary>
        /// Jembatan gantung tipis dari aset RottingPixels: bilah = papan Temple dipadatkan jadi 7 px (3 baris atas +
        /// 4 baris bawah papan), tali = tali bersimpul Temple diputar mendatar, tiang = papan Castle dipersempit.
        /// </summary>
        private static void BuildBridge()
        {
            Texture2D plankSrc = ReinPropReskin.Cell("Petak/Sumber/Temple", 1, 0, 1, 1);
            var plank = new Canvas(16, 16);
            int[] rows = { 0, 1, 2, 12, 13, 14, 15 };
            for (int i = 0; i < rows.Length; i++)
                for (int x = 0; x < 16; x++) plank.Set(x, i, plankSrc.GetPixel(x, 15 - rows[i]));
            ReinPropReskin.Save("Petak/Tile_Ice", plank.Tex());

            Texture2D rope = ReinPropReskin.Trim(ReinPropReskin.Rotate(ReinPropReskin.Cell("Petak/Sumber/Temple", 6, 6, 1, 1)));
            ReinPropReskin.Save("Properti/Jembatan & Tebing/Jembatan_Tali", rope);

            Color[] post = NarrowPost(24);
            var p = new Canvas(6, 24);
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 6; x++) p.Set(x, y, post[(23 - y) * 6 + x]);
            ReinPropReskin.Save("Properti/Jembatan & Tebing/Jembatan_Tiang", p.Tex());
        }

        // ================= prasasti =================

        /// <summary>Tugu batu berukir (ansimuz HauntedForest, pillars) sebagai prasasti di candi.</summary>
        private static void BuildMonument()
        {
            Texture2D pillars = ReinPropReskin.Src("Properti/Sumber/Ansimuz_Tugu");
            ReinPropReskin.Save("Properti/Candi/Prasasti", ReinPropReskin.Trim(ReinPropReskin.Crop(pillars, 0, 0, 40, pillars.height)));
        }

        // ================= efek layar & suara =================

        /// <summary>
        /// Vinyet buatan sendiri (pengguna lebih suka versi awal ini, 25 Okt), disimpan sebagai PNG supaya bisa diedit di Aseprite:
        /// Vinyet_Cemas (serangan panik, diwarnai merah gelap oleh StoryUI), Vinyet_Lembut (kilas balik & jeda aksi),
        /// Vinyet_Kejaran (kejaran Gema, diwarnai ungu oleh GemaChaser). Satu detak jantung dipotong dari heartbeat_fast (bart, CC0).
        /// </summary>
        private static void BuildEffects()
        {
            // Tepi gelap, tengah bening: alfa naik halus dari 25% sampai 95% jarak ke sudut.
            SaveVignette("Efek/Vinyet_Cemas", Color.black, d => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.95f, d / 1.414f)));
            SaveVignette("Efek/Vinyet_Lembut", Color.black, d => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.95f, d / 1.414f)));
            // Lebih tipis, hanya di pinggir: dipakai saat Gema mengejar.
            SaveVignette("Efek/Vinyet_Kejaran", Color.white, d => { float t = Mathf.Clamp01((d - 0.55f) / 0.6f); return t * t; });

            // Satu detak ("lub-dub") dari rekaman detak jantung bart, untuk diputar berulang saat panik.
            float[] all = ReadWav("Assets/Audio/Ambience/DetakJantung.wav", out int rate, out int channels);
            int len = Mathf.Min(all.Length / channels, Mathf.RoundToInt(rate * 0.5f));
            var data = new float[len * channels];
            for (int i = 0; i < len; i++)
            {
                float fade = Mathf.Clamp01((len - i) / (rate * 0.06f));
                for (int ch = 0; ch < channels; ch++) data[i * channels + ch] = all[i * channels + ch] * fade;
            }
            WriteWav("Assets/Audio/Ambience/DetakJantung_Satu.wav", data, rate, channels);
            AssetDatabase.ImportAsset("Assets/Audio/Ambience/DetakJantung_Satu.wav", ImportAssetOptions.ForceUpdate);
        }

        private static void SaveVignette(string name, Color ink, System.Func<float, float> alpha)
        {
            string path = Art + name + ".png";
            if (ReinPropReskin.Protected(path)) return;
            const int n = 128;
            var v = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    v.SetPixel(x, y, new Color(ink.r, ink.g, ink.b, alpha(Mathf.Sqrt(dx * dx + dy * dy))));
                }
            v.Apply();
            File.WriteAllBytes(path, v.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            ScreenTexture(path);
        }

        private static void ScreenTexture(string path)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.SaveAndReimport();
            ReinPropReskin.MarkToolMade(path);
        }

        /// <summary>Baca WAV PCM 16-bit (sampel berselang-seling per kanal).</summary>
        internal static float[] ReadWav(string path, out int rate, out int channels)
        {
            byte[] b = File.ReadAllBytes(path);
            rate = 44100;
            channels = 1;
            int pos = 12;
            while (pos + 8 <= b.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(b, pos, 4);
                int size = System.BitConverter.ToInt32(b, pos + 4);
                if (id == "fmt ")
                {
                    channels = System.BitConverter.ToInt16(b, pos + 10);
                    rate = System.BitConverter.ToInt32(b, pos + 12);
                }
                else if (id == "data")
                {
                    int n = Mathf.Min(size, b.Length - pos - 8) / 2;
                    var o = new float[n];
                    for (int i = 0; i < n; i++) o[i] = System.BitConverter.ToInt16(b, pos + 8 + i * 2) / 32768f;
                    return o;
                }
                pos += 8 + size + (size & 1);
            }
            return new float[0];
        }

        internal static void WriteWav(string path, float[] samples, int rate, int channels)
        {
            using var bw = new BinaryWriter(File.Create(path));
            int bytes = samples.Length * 2;
            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); bw.Write(36 + bytes);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); bw.Write(16); bw.Write((short)1); bw.Write((short)channels);
            bw.Write(rate); bw.Write(rate * channels * 2); bw.Write((short)(channels * 2)); bw.Write((short)16);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data")); bw.Write(bytes);
            foreach (float s in samples) bw.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
        }

        // ================= pasang ke scene =================

        /// <summary>Isi kolom di scene: vinyet StoryUI/GemaChaser, blok jangkar, animasi bintang. Suara: lihat ReinSfx.</summary>
        private static void AssignScene()
        {
            var ui = Object.FindAnyObjectByType<Rein.Story.StoryUI>(FindObjectsInactive.Include);
            if (ui != null)
            {
                var so = new SerializedObject(ui);
                so.FindProperty("panicOverlay").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Efek/Vinyet_Cemas.png");
                so.FindProperty("vignette").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Efek/Vinyet_Lembut.png");
                so.ApplyModifiedProperties();
            }

            foreach (var chaser in Object.FindObjectsByType<Rein.Story.GemaChaser>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(chaser);
                so.FindProperty("vignette").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Efek/Vinyet_Kejaran.png");
                so.FindProperty("vignetteColor").colorValue = new Color(0.22f, 0.08f, 0.32f, 1f);
                so.ApplyModifiedProperties();
            }

            // Blok jangkar: gambar & warna dari prefab (padat hijau/jingga), saat tembus berganti garis putus-putus.
            Sprite ghost = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "Objek/AnchorBlock_Hantu.png");
            foreach (var block in Object.FindObjectsByType<Rein.Level.AnchorBlock>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(block);
                var render = (SpriteRenderer)so.FindProperty("render").objectReferenceValue;
                so.FindProperty("ghostSprite").objectReferenceValue = ghost;
                so.ApplyModifiedProperties();
                Revert(block, "goneAlpha", "ghostAlpha");
                if (render != null) Revert(render, "m_Sprite", "m_Color");
            }

            // Bintang: gambar diam dengan warna dari prefab (tanpa animasi putar).
            foreach (var star in Object.FindObjectsByType<Rein.Level.MemoryFragment>(FindObjectsInactive.Include))
                foreach (SpriteRenderer sr in star.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    var loop = sr.GetComponent<Rein.Core.SpriteLoop>();
                    if (loop != null) Undo.DestroyObjectImmediate(loop);
                    Revert(sr, "m_Sprite", "m_Color");
                }
        }

        /// <summary>Lembar animasi baru: frame berjajar mendatar, diiris jadi sprite dengan pivot tertentu.</summary>
        private static void SaveSheet(string name, List<Texture2D> frames, Vector2 pivot)
        {
            int fw = frames[0].width, fh = frames[0].height;
            var sheet = new Texture2D(fw * frames.Count, fh, TextureFormat.RGBA32, false);
            for (int i = 0; i < frames.Count; i++) sheet.SetPixels(i * fw, 0, fw, fh, frames[i].GetPixels());
            sheet.Apply();
            string path = Art + name + ".png";
            if (ReinPropReskin.Protected(path)) return;
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Multiple;
            ti.spritePixelsPerUnit = 16;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            string baseName = Path.GetFileNameWithoutExtension(path);
#pragma warning disable 618
            ti.spritesheet = Enumerable.Range(0, frames.Count).Select(i => new SpriteMetaData
            {
                name = baseName + "_" + i, rect = new Rect(i * fw, 0, fw, fh), alignment = (int)SpriteAlignment.Custom, pivot = pivot,
            }).ToArray();
#pragma warning restore 618
            ti.SaveAndReimport();
            ReinPropReskin.MarkToolMade(path);
        }

        // ================= kabut =================

        private static readonly float[] Bayer = { 0f, 8f, 2f, 10f, 12f, 4f, 14f, 6f, 3f, 11f, 1f, 9f, 15f, 7f, 13f, 5f };

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177;
                return (h ^ (h >> 16)) / 4294967296f;
            }
        }

        /// <summary>Noise nilai halus; bila <paramref name="period"/> &gt; 0, berulang mendatar tiap period sel (untuk kabut menyambung).</summary>
        private static float Noise(float x, float y, int seed, int period)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int Wrap(int v) => period > 0 ? ((v % period) + period) % period : v;
            float a = Hash(Wrap(x0), y0, seed), b = Hash(Wrap(x0 + 1), y0, seed);
            float c = Hash(Wrap(x0), y0 + 1, seed), d = Hash(Wrap(x0 + 1), y0 + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Fbm(float x, float y, int seed, int period, int octaves = 4)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                sum += Noise(x, y, seed + o * 31, period) * amp;
                norm += amp;
                x *= 2f; y *= 2f; period *= 2; amp *= 0.5f;
            }
            return sum / norm;
        }

        /// <summary>Kepekatan 0–1 → 5 tingkat alfa dengan dither Bayer 4×4, supaya tepi kabut lembut tapi tetap piksel.</summary>
        private static float Dither(float density, int x, int y, float maxAlpha)
        {
            float t = (Bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
            float level = Mathf.Floor(Mathf.Clamp01(density) * 4f + t);
            return Mathf.Clamp01(level / 4f) * maxAlpha;
        }

        private static void BuildFog()
        {
            // Gumpalan kabut (3 bentuk berbeda supaya gumpalan yang berdekatan tidak kembar).
            for (int v = 0; v < 3; v++)
            {
                const int w = 64, h = 37;
                var c = new Canvas(w, h);
                int seed = 101 + v * 57;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float nx = (x + 0.5f - w / 2f) / (w / 2f), ny = (y + 0.5f - h * 0.55f) / (h / 2f);
                        float edge = Fbm(x * 0.07f, y * 0.11f, seed, 0);
                        float r = Mathf.Sqrt(nx * nx + ny * ny * 1.15f) - (edge - 0.5f) * 0.65f;
                        float body = Mathf.Clamp01((1f - r) * 1.6f);
                        float inner = 0.55f + 0.45f * Fbm(x * 0.13f + 7f, y * 0.13f, seed + 9, 0);
                        float a = Dither(body * inner, x, y, 0.95f);
                        if (a <= 0f) continue;
                        float shade = Mathf.Lerp(0.9f, 1f, 1f - y / (float)h);
                        c.Set(x, y, new Color(shade, shade, Mathf.Min(1f, shade + 0.04f), a));
                    }
                string name = v == 0 ? "Efek/Fog_Soft" : "Efek/Fog_Soft_" + (v + 1);
                if (v == 0) ReinPropReskin.Save(name, c.Tex());
                else SaveNew(name, c.Tex(), new Vector2(0.5f, 0.5f));
            }

            // Kabut tanah menyambung mendatar (untuk latar Hutan): pekat di bawah, bergulung tipis ke atas.
            for (int v = 0; v < 2; v++)
            {
                const int w = 256, h = 48;
                var c = new Canvas(w, h);
                int seed = 401 + v * 77, period = 8;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float fromTop = y / (float)h;
                        float n = Fbm(x / (float)w * period, y * 0.07f, seed, period);
                        float wisp = Fbm(x / (float)w * period * 2f, y * 0.12f + 3f, seed + 5, period * 2);
                        float density = Mathf.SmoothStep(0f, 1f, (fromTop - 0.15f) / 0.75f) * (0.55f + 0.65f * n) + Mathf.Max(0f, wisp - 0.62f) * 1.2f * (1f - fromTop);
                        float a = Dither(density, x, y, 0.9f);
                        if (a <= 0f) continue;
                        c.Set(x, y, new Color(1f, 1f, 1f, a));
                    }
                SaveNew("Latar/Parallax/Kabut/Kabut_Tanah_" + (v + 1), c.Tex(), new Vector2(0.5f, 0.5f));
            }
        }

        // ================= NPC =================

        private static Color32 C32(int r, int g, int b) => new((byte)r, (byte)g, (byte)b, 255);

        /// <summary>
        /// NPC berproporsi manusia (Pedrodis), diwarnai ulang supaya cocok dengan cerita: Bagas = pemuda bertopi
        /// (rambut gelap, kulit sawo matang), Mbah Sum = perempuan beruban berkebaya cokelat & jarik.
        /// Tinggi disesuaikan dengan Rein (±25 px): Bagas 27 px, Mbah Sum 23 px, siluet ujian 25/27 px.
        /// </summary>
        public static void BuildPeople()
        {
            var skin = new Dictionary<Color32, Color32>
            {
                [C32(228, 216, 190)] = C32(196, 150, 112), [C32(217, 205, 181)] = C32(176, 132, 96),
            };
            var bagasMap = new Dictionary<Color32, Color32>(skin)
            {
                [C32(176, 174, 74)] = C32(60, 44, 38), [C32(184, 182, 93)] = C32(76, 56, 46), [C32(154, 152, 59)] = C32(44, 32, 28),
                [C32(44, 125, 161)] = C32(40, 30, 28),
            };
            var bagas = Frames("Pedrodis_npc7", bagasMap, removeLeftOf: -1);
            ReinPropReskin.SaveFrames("Karakter/NPC/Bagas/Bagas_Idle", Scale(bagas, 27, 6));

            var grey = C32(176, 174, 170);
            var mbahMap = new Dictionary<Color32, Color32>(skin)
            {
                [C32(71, 57, 57)] = C32(150, 148, 146), [C32(83, 63, 63)] = grey,
                [C32(200, 171, 206)] = grey, [C32(127, 105, 131)] = C32(150, 148, 146), [C32(173, 139, 180)] = grey,
                [C32(97, 154, 41)] = C32(40, 30, 28), [C32(228, 190, 200)] = C32(158, 100, 90), [C32(210, 179, 187)] = C32(140, 88, 80),
                [C32(82, 49, 92)] = C32(92, 58, 40), [C32(97, 59, 109)] = C32(112, 72, 48), [C32(111, 70, 124)] = C32(130, 86, 56),
                [C32(144, 98, 154)] = C32(146, 98, 64), [C32(189, 139, 199)] = C32(146, 98, 64), [C32(161, 120, 169)] = C32(146, 98, 64),
                [C32(85, 135, 99)] = C32(176, 132, 96), [C32(184, 182, 103)] = C32(176, 132, 96),
                [C32(87, 94, 122)] = C32(74, 52, 40), [C32(90, 98, 131)] = C32(88, 62, 46),
                [C32(146, 126, 82)] = C32(80, 60, 48), [C32(184, 157, 99)] = C32(104, 78, 58),
            };
            // Bunga di tangan kiri (di luar badan) dihapus.
            var mbah = Frames("Pedrodis_npc8", mbahMap, removeLeftOf: 20);
            ReinPropReskin.SaveFrames("Karakter/NPC/MbahSum/MbahSum_Idle", Scale(mbah, 23, 2));

            var adult = Frames("Pedrodis_npc4", null, -1);
            var student = Frames("Pedrodis_npc9", null, -1);
            ReinPropReskin.Save("Properti/Ujian/Siluet_Pengawas", ReinPropReskin.Silhouette(ReinPropReskin.ScaleTo(ReinPropReskin.Trim(adult[0]), 27)));
            ReinPropReskin.Save("Properti/Ujian/Siluet_Peserta", ReinPropReskin.Silhouette(ReinPropReskin.ScaleTo(ReinPropReskin.Trim(student[0]), 25)));
        }

        /// <summary>5 frame diam (2 kolom × 3 baris, 64×64) dari lembar Pedrodis, warnanya dipetakan ulang.</summary>
        private static List<Texture2D> Frames(string sheet, Dictionary<Color32, Color32> map, int removeLeftOf)
        {
            Texture2D src = ReinPropReskin.Src("Karakter/NPC/Sumber/" + sheet);
            var frames = new List<Texture2D>();
            for (int i = 0; i < 5; i++)
            {
                int fx = (i % 2) * 64, fy = src.height - (i / 2 + 1) * 64;
                Texture2D f = ReinPropReskin.Crop(src, fx, fy, 64, 64);
                Color32[] px = f.GetPixels32();
                for (int k = 0; k < px.Length; k++)
                {
                    if (px[k].a < 128) { px[k] = new Color32(0, 0, 0, 0); continue; }
                    if (removeLeftOf >= 0 && k % 64 < removeLeftOf) { px[k] = new Color32(0, 0, 0, 0); continue; }
                    var key = new Color32(px[k].r, px[k].g, px[k].b, 255);
                    if (map != null && map.TryGetValue(key, out Color32 to)) px[k] = to;
                }
                f.SetPixels32(px);
                f.Apply();
                frames.Add(f);
            }
            return frames;
        }

        /// <summary>Potong seragam, perkecil ke tinggi tertentu, lalu isi sampai <paramref name="count"/> frame (frame pertama diulang).</summary>
        private static List<Texture2D> Scale(List<Texture2D> frames, int height, int count)
        {
            List<Texture2D> trimmed = ReinPropReskin.TrimCommon(frames);
            var scaled = trimmed.Select(f => ReinPropReskin.ScaleTo(f, height)).ToList();
            var result = new List<Texture2D>();
            for (int i = 0; i < count; i++) result.Add(scaled[count >= scaled.Count ? i % scaled.Count : i * 2 % scaled.Count]);
            return result;
        }

        /// <summary>Kembalikan properti instance prefab ke nilai prefab-nya (bila memang di-override).</summary>
        private static void Revert(Object target, params string[] props)
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(target)) return;
            var so = new SerializedObject(target);
            foreach (string name in props)
            {
                SerializedProperty p = so.FindProperty(name);
                if (p != null && p.prefabOverride) PrefabUtility.RevertPropertyOverride(p, InteractionMode.UserAction);
            }
        }

        // ================= simpan =================

        /// <summary>Simpan gambar baru (belum punya importer) sebagai sprite tunggal 16 PPU dengan pivot tertentu.</summary>
        private static void SaveNew(string name, Texture2D tex, Vector2 pivot)
        {
            string path = Art + name + ".png";
            if (ReinPropReskin.Protected(path)) return;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 16;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteAlignment = (int)SpriteAlignment.Custom;
            s.spritePivot = pivot;
            s.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(s);
            ti.SaveAndReimport();
            ReinPropReskin.MarkToolMade(path);
        }
    }
}
