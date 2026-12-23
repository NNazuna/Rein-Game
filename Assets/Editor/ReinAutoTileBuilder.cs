using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rein.Level;
using UnityEditor;
using UnityEngine;

namespace Rein.EditorTools
{
    /// <summary>
    /// Menyusun petak otomatis (<see cref="AutoTile"/>) tiap bab dari blok 3×3 di lembar tileset sumber
    /// (Assets/Art/Petak/Sumber): permukaan atas, sisi, bawah, sudut, dan beberapa varian isi, lalu disimpan sebagai
    /// atlas di Assets/Art/Petak/Otomatis.
    /// Aset petak lama (mis. Batu_1_Candi) diubah menjadi AutoTile dengan nama dan GUID yang sama,
    /// jadi tilemap dan ReinRoomPainter tetap memakainya tanpa perubahan.
    /// </summary>
    public static class ReinAutoTileBuilder
    {
        private const string TileDir = "Assets/Art/Petak/Aset Tile";
        private const string OutDir = "Assets/Art/Petak/Otomatis";

        /// <summary>
        /// Tema petak. Potongan diambil dari grid 16 px lembar sumber (kolom, baris dihitung dari kiri atas):
        /// <list type="bullet">
        /// <item><see cref="pieces"/>: 9 potongan blok 3×3 (kiri-atas, atas, kanan-atas, kiri, tengah, kanan, kiri-bawah,
        /// bawah, kanan-bawah). Permukaan atas, sisi, dan bawah memakai potongannya sendiri.</item>
        /// <item><see cref="fills"/>: varian bagian dalam (ditambah versi cerminnya) supaya tidak berulang.</item>
        /// <item><see cref="outline"/>: sisi samping/bawah yang terbuka diberi garis gelap (untuk tileset yang hanya punya
        /// lapisan atas, mis. batu bertopi salju).</item>
        /// <item><see cref="blocks"/>: mode blok candi, blok kecil 1×1 dicampur blok besar 2×2.</item>
        /// </list>
        /// </summary>
        private class Theme
        {
            public string tile, sheet;
            public Vector2Int[] pieces, fills;
            public bool outline, blocks;
            public Vector2Int small, big;
            public Color tint = Color.white;
            /// <summary>Kejenuhan warna sumber (1 = asli, 0 = abu-abu), supaya batu menyatu dengan palet latar zona.</summary>
            public float saturation = 1f;
            /// <summary>Pengali kecerahan yang dipanggang ke gambar (warna petak tidak bisa lebih terang dari 1 lewat Color).</summary>
            public float brightness = 1f;
            /// <summary>Tukar palet: tiap warna sumber diganti warna tujuan terdekat (bentuk & tekstur tetap, warna sesuai zona).</summary>
            public Color32[] palette;
        }

        /// <summary>Palet asli batu bertopi salju sfelly79: batu gelap, batu tengah, garis tepi, salju bayangan/tengah/terang.</summary>
        private static readonly Color32[] SnowPalette =
        {
            new(60, 64, 60, 255), new(76, 82, 75, 255), new(51, 67, 99, 255), new(123, 150, 155, 255), new(167, 202, 197, 255), new(214, 245, 233, 255),
        };

        private static Color32[] Pal(params int[] rgb)
        {
            var o = new Color32[rgb.Length / 3];
            for (int i = 0; i < o.Length; i++) o[i] = new Color32((byte)rgb[i * 3], (byte)rgb[i * 3 + 1], (byte)rgb[i * 3 + 2], 255);
            return o;
        }

        private static Vector2Int C(int col, int row) => new(col, row);

        /// <summary>Blok 3×3 lengkap mulai (col, row); <paramref name="fills"/> = varian bagian dalam tambahan.</summary>
        private static Theme Nine(string tile, string sheet, int col, int row, Color tint, float saturation, params Vector2Int[] fills)
        {
            var pieces = new Vector2Int[9];
            for (int i = 0; i < 9; i++) pieces[i] = C(col + i % 3, row + i / 3);
            var all = new Vector2Int[fills.Length + 1];
            all[0] = pieces[4];
            fills.CopyTo(all, 1);
            return new Theme { tile = tile, sheet = sheet, pieces = pieces, fills = all, tint = tint, saturation = saturation };
        }

        /// <summary>Hanya baris atas (3 potongan) dari tileset; sisi & bawah = bagian dalam bergaris tepi gelap.</summary>
        private static Theme Cap(string tile, string sheet, int col, int row, Color tint, params Vector2Int[] fills)
        {
            var pieces = new Vector2Int[9];
            for (int i = 0; i < 9; i++) pieces[i] = i < 3 ? C(col + i, row) : fills[0];
            return new Theme { tile = tile, sheet = sheet, pieces = pieces, fills = fills, outline = true, tint = tint };
        }

        /// <summary>Batu bertopi sfelly79 dengan palet zona (urutan sama dengan <see cref="SnowPalette"/>).</summary>
        private static Theme Recolored(string tile, Color32[] palette)
        {
            Theme t = Cap(tile, "Snow", 0, 0, Color.white, C(1, 1));
            t.palette = palette;
            return t;
        }

        /// <summary>
        /// Petak dipilih sesuai medan, berurutan seperti pendakian di Celeste. Lereng, hutan, tebing, dan puncak memakai
        /// bentuk & tekstur batu yang sama (sfelly79, satu artis dengan latar gunung salju) dengan palet berbeda:
        /// rumput di lereng, lumut di hutan, batu lapuk senja di tebing, salju di puncak. Candi = blok batu kuil.
        /// </summary>
        private static readonly Theme[] Themes =
        {
            // Candi: blok batu andesit kecil 1x1 (beberapa varian: gelap, berlumut, retak) dicampur blok besar 2x2.
            new Theme { tile = "Batu_1_Candi", sheet = "Temple", blocks = true, small = C(3, 5), big = C(3, 2), tint = new Color(0.92f, 0.94f, 1f) },
            // Lereng: tanah gelap kecokelatan bertopi rumput.
            Recolored("Batu_2_Lereng", Pal(64, 54, 56, 86, 72, 70, 38, 32, 46, 56, 98, 70, 92, 146, 86, 156, 198, 112)),
            // Hutan: batu hijau keabuan bertopi lumut.
            Recolored("Batu_3_Hutan", Pal(48, 60, 54, 66, 80, 70, 28, 40, 42, 46, 90, 68, 78, 130, 84, 130, 176, 104)),
            // Tebing: batu senja ungu kecokelatan dengan tepi atas lapuk terang.
            Recolored("Batu_4_Tebing", Pal(86, 66, 80, 110, 86, 100, 50, 36, 60, 122, 98, 120, 160, 134, 154, 200, 178, 194)),
            // Puncak: batu gelap bertopi salju (palet asli).
            Cap("Batu_5_Puncak", "Snow", 0, 0, Color.white, C(1, 1)),
            // Dinding & lantai licin: blok es (batu salju berona es) supaya terbaca beda dari batu biasa.
            Nine("Dinding_Licin", "Snow", 4, 4, new Color(0.78f, 0.92f, 1.00f), 0.6f),
            Nine("Licin_Es", "Snow", 4, 4, new Color(0.82f, 0.95f, 1.00f), 0.6f),
        };

        [MenuItem("Rein/Bangun Ulang Petak Otomatis (tema batu per bab)")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(OutDir);
            foreach (Theme bawaan in Themes)
            {
                Theme t = GambarSendiri(bawaan) ?? bawaan;
                if (t.blocks) BuildBlocks(t);
                else Build(t);
            }
            AssetDatabase.SaveAssets();
            foreach (var tm in Object.FindObjectsByType<UnityEngine.Tilemaps.Tilemap>()) tm.RefreshAllTiles();
            Debug.Log("[Rein] Petak otomatis dibangun ulang.");
        }

        /// <summary>
        /// Petak gambar peneliti: bila ada Assets/Art/Petak/Sumber/Rein_&lt;nama tile&gt;.png (96×48, blok 3×3 di kolom 0–2 dan
        /// varian isi di kolom 3–5 baris 1; templat di ~/Rein/04_Aset_Mentah/Petak_Rein), lembar itu dipakai menggantikan
        /// tema bawaan. Varian isi yang kosong diabaikan. Bila berkas tidak ada, tema bawaan tetap dipakai.
        /// </summary>
        private static Theme GambarSendiri(Theme bawaan)
        {
            string sheet = "Rein_" + bawaan.tile, path = $"Assets/Art/Petak/Sumber/{sheet}.png";
            if (!File.Exists(path)) return null;
            Texture2D tex = Readable(path);
            var fills = new List<Vector2Int>();
            foreach (int col in new[] { 3, 4, 5 })
                if (Piece(tex, C(col, 1)).Any(c => c.a > 0f)) fills.Add(C(col, 1));
            Debug.Log($"[Rein] Petak {bawaan.tile} memakai gambar peneliti ({sheet}.png, {fills.Count} varian isi).");
            return Nine(bawaan.tile, sheet, 0, 0, Color.white, 1f, fills.ToArray());
        }

        private static Color[] Piece(Texture2D sheet, Vector2Int cell) =>
            sheet.GetPixels(cell.x * 16, sheet.height - (cell.y + 1) * 16, 16, 16);

        private static Color[] Recolor(Theme theme, Color[] px)
        {
            if (theme.palette == null) return px;
            var o = new Color[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                if (c.a <= 0f) { o[i] = c; continue; }
                int best = 0;
                float bestD = float.MaxValue;
                for (int k = 0; k < SnowPalette.Length; k++)
                {
                    Color r = SnowPalette[k];
                    float d = (c.r - r.r) * (c.r - r.r) + (c.g - r.g) * (c.g - r.g) + (c.b - r.b) * (c.b - r.b);
                    if (d < bestD) { bestD = d; best = k; }
                }
                Color to = theme.palette[best];
                o[i] = new Color(to.r, to.g, to.b, c.a);
            }
            return o;
        }

        private static Color[] Flip(Color[] p, bool x, bool y)
        {
            var o = new Color[256];
            for (int j = 0; j < 16; j++)
                for (int i = 0; i < 16; i++)
                    o[j * 16 + i] = p[(y ? 15 - j : j) * 16 + (x ? 15 - i : i)];
            return o;
        }

        private static Color Grade(Theme theme, Color c)
        {
            float l = c.grayscale, k = theme.brightness;
            return new Color(Mathf.Clamp01(Mathf.Lerp(l, c.r, theme.saturation) * k),
                Mathf.Clamp01(Mathf.Lerp(l, c.g, theme.saturation) * k), Mathf.Clamp01(Mathf.Lerp(l, c.b, theme.saturation) * k), c.a);
        }

        private static void Build(Theme theme)
        {
            string tileName = theme.tile;
            Texture2D sheet = Readable($"Assets/Art/Petak/Sumber/{theme.sheet}.png");
            var src = new Color[9][];
            for (int i = 0; i < 9; i++) src[i] = Recolor(theme, Piece(sheet, theme.pieces[i]));
            // Varian bagian dalam: tiap potongan isi + cerminnya (maks. 6).
            var fills = new System.Collections.Generic.List<Color[]>();
            foreach (Vector2Int f in theme.fills)
            {
                Color[] p = Recolor(theme, Piece(sheet, f));
                fills.Add(p);
                fills.Add(Flip(p, true, false));
                if (theme.fills.Length == 1) { fills.Add(Flip(p, false, true)); fills.Add(Flip(p, true, true)); }
            }
            int variants = Mathf.Min(fills.Count, 6);

            // Tiap petak memakai potongan utuh sesuai perannya (atas/tengah/bawah × kiri/tengah/kanan), jadi gambar batu
            // tidak terpotong. Hanya bila kedua sisi berseberangan terbuka (pijakan setebal 1 petak) potongan dibelah dua.
            // Atlas memberi jarak 2 px (tepi diulang) antar petak supaya warna tetangga tidak merembes.
            var atlas = new Texture2D(4 * Cell, 4 * variants * Cell, TextureFormat.RGBA32, false);
            atlas.SetPixels(new Color[16 * variants * Cell * Cell]);
            for (int v = 0; v < variants; v++)
                for (int m = 0; m < 16; m++)
                {
                    bool openN = (m & 1) == 0, openE = (m & 2) == 0, openS = (m & 4) == 0, openW = (m & 8) == 0;
                    int vRole = openN && openS ? -1 : openN ? 0 : openS ? 2 : 1;
                    int hRole = openW && openE ? -1 : openW ? 0 : openE ? 2 : 1;
                    var px = new Color[256];
                    for (int y = 0; y < 16; y++)
                        for (int x = 0; x < 16; x++)
                        {
                            int r = vRole < 0 ? (y >= 8 ? 0 : 2) : vRole;
                            int c = hRole < 0 ? (x < 8 ? 0 : 2) : hRole;
                            int piece = r * 3 + c;
                            px[y * 16 + x] = Grade(theme, (piece == 4 ? fills[v] : src[piece])[y * 16 + x]);
                        }
                    if (theme.outline)
                        for (int y = 0; y < 16; y++)
                            for (int x = 0; x < 16; x++)
                            {
                                // Garis tepi gelap 1 px (+1 px lebih lembut) di sisi samping/bawah yang terbuka, di bawah lapisan atas.
                                if (openN && y >= 8) continue;
                                int d = Mathf.Min(openW ? x : 99, openE ? 15 - x : 99, openS ? y : 99);
                                if (d > 1) continue;
                                float k = d == 0 ? 0.45f : 0.75f;
                                Color c = px[y * 16 + x];
                                px[y * 16 + x] = new Color(c.r * k, c.g * k, c.b * k, c.a);
                            }
                    int ox = (m % 4) * Cell + Pad, oy = (v * 4 + m / 4) * Cell + Pad;
                    for (int y = -Pad; y < 16 + Pad; y++)
                        for (int x = -Pad; x < 16 + Pad; x++)
                            atlas.SetPixel(ox + x, oy + y, px[Mathf.Clamp(y, 0, 15) * 16 + Mathf.Clamp(x, 0, 15)]);
                }
            atlas.Apply();
            string png = $"{OutDir}/{tileName}.png";
            File.WriteAllBytes(png, atlas.EncodeToPNG());
            AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);
            Sprite[] sprites = SliceGrid(png, 4, 4 * variants, tileName, Cell, Pad);

            AutoTile tile = ConvertTo<AutoTile>($"{TileDir}/{tileName}.asset", tileName);
            tile.sprites = sprites;
            tile.variants = variants;
            tile.bigBlock = new Sprite[0];
            tile.color = theme.tint;
            EditorUtility.SetDirty(tile);
        }

        /// <summary>
        /// Mode blok: sel 0–3 = blok kecil (biasa, lebih gelap, berlumut, retak), sel 4–7 = blok besar 2×2
        /// (kiri-bawah, kanan-bawah, kiri-atas, kanan-atas).
        /// </summary>
        private static void BuildBlocks(Theme theme)
        {
            string tileName = theme.tile;
            Texture2D sheet = Readable($"Assets/Art/Petak/Sumber/{theme.sheet}.png");
            Vector2Int b = theme.big;
            Color[] small = Piece(sheet, theme.small);
            var cells = new List<Color[]>
            {
                small, Shade(small, 0.86f), Moss(small), Crack(small),
                Piece(sheet, C(b.x, b.y + 2)), Piece(sheet, C(b.x + 2, b.y + 2)), Piece(sheet, b), Piece(sheet, C(b.x + 2, b.y)),
            };
            var atlas = new Texture2D(cells.Count * Cell, Cell, TextureFormat.RGBA32, false);
            atlas.SetPixels(new Color[cells.Count * Cell * Cell]);
            for (int i = 0; i < cells.Count; i++)
                for (int y = -Pad; y < 16 + Pad; y++)
                    for (int x = -Pad; x < 16 + Pad; x++)
                        atlas.SetPixel(i * Cell + Pad + x, Pad + y, Grade(theme, cells[i][Mathf.Clamp(y, 0, 15) * 16 + Mathf.Clamp(x, 0, 15)]));
            atlas.Apply();
            string png = $"{OutDir}/{tileName}.png";
            File.WriteAllBytes(png, atlas.EncodeToPNG());
            AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);
            Sprite[] sprites = SliceGrid(png, cells.Count, 1, tileName, Cell, Pad);

            AutoTile tile = ConvertTo<AutoTile>($"{TileDir}/{tileName}.asset", tileName);
            const int variants = 4;
            tile.sprites = new Sprite[16 * variants];
            for (int i = 0; i < tile.sprites.Length; i++) tile.sprites[i] = sprites[i / 16];
            tile.variants = variants;
            tile.bigBlock = new[] { sprites[4], sprites[5], sprites[6], sprites[7] };
            tile.bigBlockChance = 0.5f;
            tile.color = theme.tint;
            EditorUtility.SetDirty(tile);
        }

        private static Color[] Shade(Color[] p, float k) =>
            p.Select(c => new Color(c.r * k, c.g * k, c.b * k, c.a)).ToArray();

        /// <summary>Lumut di sisi atas blok (berselang-seling supaya tampak tumbuh, bukan garis rata).</summary>
        private static Color[] Moss(Color[] p)
        {
            var o = (Color[])p.Clone();
            Color dark = new(0.30f, 0.42f, 0.26f), light = new(0.42f, 0.56f, 0.32f);
            for (int y = 15; y >= 11; y--)
                for (int x = 0; x < 16; x++)
                {
                    Color c = o[y * 16 + x];
                    if (c.a <= 0f || c.grayscale < 0.3f) continue;
                    int depth = 15 - y;
                    bool grow = depth <= 1 || (depth == 2 && (x * 7 + 3) % 3 != 0) || (depth >= 3 && (x * 5 + depth) % 4 == 0);
                    if (grow) o[y * 16 + x] = (x + depth) % 3 == 0 ? light : dark;
                }
            return o;
        }

        /// <summary>Retakan tipis zig-zag di tengah blok.</summary>
        private static Color[] Crack(Color[] p)
        {
            var o = (Color[])p.Clone();
            Color line = new(0.22f, 0.22f, 0.27f);
            int[] xs = { 9, 9, 8, 8, 7, 8, 8, 9, 10 };
            for (int i = 0; i < xs.Length; i++)
            {
                int y = 12 - i;
                if (o[y * 16 + xs[i]].a > 0f) o[y * 16 + xs[i]] = line;
            }
            return o;
        }

        private const int Pad = 2, Cell = 16 + 2 * Pad;

        /// <summary>Potong sebagian lembar sumber (kolom/baris dari atas) menjadi sprite 16×16 tersendiri.</summary>
        public static Sprite[] ExtractCells(string sheetName, int col, int row, int cols, int rows, string outName)
        {
            Texture2D sheet = Readable($"Assets/Art/Petak/Sumber/{sheetName}.png");
            var tex = new Texture2D(cols * 16, rows * 16, TextureFormat.RGBA32, false);
            tex.SetPixels(sheet.GetPixels(col * 16, sheet.height - (row + rows) * 16, cols * 16, rows * 16));
            tex.Apply();
            Directory.CreateDirectory(OutDir);
            string png = $"{OutDir}/{outName}.png";
            File.WriteAllBytes(png, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);
            return SliceGrid(png, cols, rows, outName);
        }

        /// <summary>Iris PNG menjadi sprite 16×16; urutan hasil: baris bawah dulu, kiri ke kanan.</summary>
        private static Sprite[] SliceGrid(string png, int cols, int rows, string prefix, int stride = 16, int offset = 0)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(png);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Multiple;
            ti.spritePixelsPerUnit = 16;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            var metas = new SpriteMetaData[cols * rows];
            for (int i = 0; i < metas.Length; i++)
                metas[i] = new SpriteMetaData
                {
                    name = $"{prefix}_{i}",
                    rect = new Rect((i % cols) * stride + offset, (i / cols) * stride + offset, 16, 16),
                    alignment = (int)SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                };
#pragma warning disable CS0618
            ti.spritesheet = metas;
#pragma warning restore CS0618
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(settings);
            ti.SaveAndReimport();
            var result = new Sprite[metas.Length];
            foreach (Object o in AssetDatabase.LoadAllAssetRepresentationsAtPath(png))
                if (o is Sprite sp && int.TryParse(sp.name.Substring(prefix.Length + 1), out int idx)) result[idx] = sp;
            return result;
        }

        private static Texture2D Readable(string path)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!ti.isReadable || ti.textureCompression != TextureImporterCompression.Uncompressed)
            {
                ti.isReadable = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.filterMode = FilterMode.Point;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// Pastikan aset di <paramref name="path"/> bertipe T. Kalau masih tipe lain (mis. Tile biasa), isinya diganti
        /// tetapi file .meta (GUID) dipertahankan, sehingga semua referensi di scene tetap menunjuk ke aset ini.
        /// </summary>
        public static T ConvertTo<T>(string path, string name) where T : ScriptableObject
        {
            Object existing = AssetDatabase.LoadMainAssetAtPath(path);
            if (existing is T ok) return ok;
            var fresh = ScriptableObject.CreateInstance<T>();
            if (existing == null)
            {
                AssetDatabase.CreateAsset(fresh, path);
                return fresh;
            }
            string tmp = $"{OutDir}/_sementara_{name}.asset";
            AssetDatabase.CreateAsset(fresh, tmp);
            AssetDatabase.SaveAssets();
            string yaml = File.ReadAllText(tmp).Replace($"m_Name: _sementara_{name}", $"m_Name: {name}");
            AssetDatabase.DeleteAsset(tmp);
            File.WriteAllText(path, yaml);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }
    }
}
