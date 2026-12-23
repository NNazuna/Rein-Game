using System.Collections.Generic;
using System.Linq;
using System.Text;
using Rein.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Rein.EditorTools
{
    /// <summary>
    /// Alat pengembang: melukis ulang satu room dari peta teks (baris atas = atap room).
    /// Hasilnya petak dan prefab biasa, jadi room tetap bisa diubah tangan lewat Tile Palette.
    /// Legenda petak:  # batu (Solid) · = dinding licin (Slippery) · ~ lantai es · w papan licin (Licin)
    ///                 ^ duri menghadap atas · v duri di langit-langit · &lt; duri menghadap kiri · &gt; duri menghadap kanan
    /// Legenda objek:  C/c papan runtuh (dua huruf agar papan bersebelahan tidak digabung) · K blok retak · G blok jangkar hijau · O blok jangkar jingga · D pintu
    ///                 H dinding rahasia · R cincin tarik · S bintang · P titik muncul (kaki Rein)
    ///                 B / b Batu Napas (blok berirama; b = setengah siklus kebalikan B)
    /// Objek bertipe sama yang bersebelahan digabung menjadi satu persegi.
    /// </summary>
    public static class ReinRoomPainter
    {
        private const string TileDir = "Assets/Art/Petak/Aset Tile/";
        private const string PrefabDir = "Assets/Prefabs/Stage/";

        private static readonly System.Type[] Replaceable =
        {
            typeof(CrumbleBlock), typeof(CrackedBlock), typeof(AnchorBlock), typeof(RecallRing),
            typeof(MemoryFragment), typeof(SecretWall), typeof(Door), typeof(PressurePlate), typeof(TimedBlock),
        };

        public static Rect RoomRect(Room room)
        {
            var bc = room.GetComponent<BoxCollider2D>();
            Vector2 s = Vector2.Scale(bc.size, room.transform.lossyScale);
            Vector2 c = room.transform.TransformPoint(bc.offset);
            return new Rect(c - s / 2f, s);
        }

        public static Tilemap Map(string name) =>
            Object.FindObjectsByType<Tilemap>().First(t => t.name == name);

        public static TileBase Tile(string name)
        {
            var t = AssetDatabase.LoadAssetAtPath<TileBase>(TileDir + name + ".asset");
            if (t == null)
            {
                string guid = AssetDatabase.FindAssets(name + " t:TileBase").FirstOrDefault();
                if (guid != null) t = AssetDatabase.LoadAssetAtPath<TileBase>(AssetDatabase.GUIDToAssetPath(guid));
            }
            if (t == null) throw new System.Exception("Petak tidak ditemukan: " + name);
            return t;
        }

        /// <summary>Kosongkan semua lapisan petak (kecuali latar bila keepBackground) dan objek puzzle di persegi ini.</summary>
        public static void Clear(Rect r, bool keepBackground, bool removeObjects)
        {
            foreach (var n in new[] { "Solid", "Slippery", "Licin", "Duri", "DuriBawah", "DuriKiri", "DuriKanan", "Decor", "Background" })
            {
                if (keepBackground && n == "Background") continue;
                var map = Object.FindObjectsByType<Tilemap>().FirstOrDefault(t => t.name == n);
                if (map == null) continue;
                Undo.RecordObject(map, "Rein paint");
                for (int x = Mathf.RoundToInt(r.xMin); x < Mathf.RoundToInt(r.xMax); x++)
                    for (int y = Mathf.RoundToInt(r.yMin); y < Mathf.RoundToInt(r.yMax); y++)
                        map.SetTile(new Vector3Int(x, y, 0), null);
            }
            if (!removeObjects) return;
            foreach (var t in Replaceable)
                foreach (var o in Object.FindObjectsByType(t, FindObjectsInactive.Include).Cast<Component>().ToArray())
                    if (o != null && r.Contains((Vector2)o.transform.position)) Undo.DestroyObjectImmediate(o.gameObject);
        }

        /// <param name="rows">Baris peta, tepat setinggi dan selebar room. Baris pertama = paling atas.</param>
        /// <param name="rock">Nama petak batu bab ini (mis. "Batu_1_Candi").</param>
        /// <param name="background">Nama petak latar untuk mengisi seluruh room (null = latar tidak diubah).</param>
        public static string Paint(string roomName, string rock, string[] rows, string background = null)
        {
            var room = Object.FindObjectsByType<Room>().First(r => r.name == roomName);
            Rect r = RoomRect(room);
            int x0 = Mathf.RoundToInt(r.xMin), y0 = Mathf.RoundToInt(r.yMin);
            int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
            if (rows.Length != h) throw new System.Exception($"{roomName}: {rows.Length} baris, seharusnya {h}");
            for (int i = 0; i < rows.Length; i++)
                if (rows[i].Length != w) throw new System.Exception($"{roomName}: baris {i} panjang {rows[i].Length}, seharusnya {w}");

            Clear(r, background == null, true);
            Tilemap solid = Map("Solid"), slip = Map("Slippery"), licin = Map("Licin"), duri = Map("Duri"), bg = Map("Background");
            TileBase rockTile = Tile(rock), slipTile = Tile("Dinding_Licin"), iceTile = Tile("Licin_Es"),
                plankTile = Tile("Licin_Papan_Kayu"), spikeTile = Tile("Duri_Atas");
            char Cell(int cx, int cy) => cx < 0 || cy < 0 || cx >= w || cy >= h ? '#' : rows[h - 1 - cy][cx];

            var log = new StringBuilder();
            for (int cy = 0; cy < h; cy++)
                for (int cx = 0; cx < w; cx++)
                {
                    var p = new Vector3Int(x0 + cx, y0 + cy, 0);
                    switch (Cell(cx, cy))
                    {
                        case '#': solid.SetTile(p, rockTile); break;
                        case '=': slip.SetTile(p, slipTile); break;
                        case '~': licin.SetTile(p, iceTile); break;
                        case 'w': licin.SetTile(p, plankTile); break;
                        case '^': duri.SetTile(p, spikeTile); break;
                        case 'v': PutSpike(SpikeMap("DuriBawah", Spikes.Direction.Down), p, spikeTile, 180f); break;
                        case '<': PutSpike(SpikeMap("DuriKiri", Spikes.Direction.Left), p, spikeTile, 90f); break;
                        case '>': PutSpike(SpikeMap("DuriKanan", Spikes.Direction.Right), p, spikeTile, -90f); break;
                    }
                }
            if (background != null)
            {
                TileBase bgTile = Tile(background);
                for (int cy = 0; cy < h; cy++)
                    for (int cx = 0; cx < w; cx++)
                        bg.SetTile(new Vector3Int(x0 + cx, y0 + cy, 0), bgTile);
            }

            // Objek
            var used = new bool[w, h];
            var rings = new List<MonoBehaviour>();
            var doors = new List<Door>();
            for (int cy = h - 1; cy >= 0; cy--)
                for (int cx = 0; cx < w; cx++)
                {
                    char c = Cell(cx, cy);
                    if (used[cx, cy] || "CcKGODHRSPBb".IndexOf(c) < 0) continue;
                    // Gabungkan: melebar ke kanan, lalu turun selama barisnya sama.
                    int rw = 1;
                    if ("RSP".IndexOf(c) < 0) while (cx + rw < w && Cell(cx + rw, cy) == c && !used[cx + rw, cy]) rw++;
                    int rh = 1;
                    if ("RSP".IndexOf(c) < 0)
                        while (cy - rh >= 0 && Enumerable.Range(cx, rw).All(i => Cell(i, cy - rh) == c && !used[i, cy - rh])) rh++;
                    for (int i = 0; i < rw; i++) for (int j = 0; j < rh; j++) used[cx + i, cy - j] = true;
                    var center = new Vector3(x0 + cx + rw / 2f, y0 + cy + 1 - rh / 2f, 0f);
                    var size = new Vector2(rw, rh);
                    switch (c)
                    {
                        case 'C':
                        case 'c': Place("Papan Runtuh", room, center, size); break;
                        case 'K': Place("Blok Retak", room, center, size); break;
                        case 'G': Place("Blok Jangkar Hijau (padat saat pasak tertanam)", room, center, size); break;
                        case 'O': Place("Blok Jangkar Jingga (padat saat pasak tidak tertanam)", room, center, size); break;
                        case 'H': Place("Dinding Rahasia", room, center, size); break;
                        case 'D': doors.Add(Place("Pintu", room, center, size).GetComponent<Door>()); break;
                        case 'R': rings.Add(Place("Cincin Tarik", room, center, Vector2.zero).GetComponent<RecallRing>()); break;
                        case 'S': Place("Bintang", room, center, Vector2.zero); break;
                        case 'B':
                        case 'b':
                        {
                            var tb = Place("Batu Napas", room, center, size).GetComponent<TimedBlock>();
                            tb.Configure(napasOn, napasOff, c == 'b' ? (napasOn + napasOff) * 0.5f : 0f);
                            EditorUtility.SetDirty(tb);
                            break;
                        }
                        case 'P':
                        {
                            var so = new SerializedObject(room);
                            var sp = (Transform)so.FindProperty("spawnPoint").objectReferenceValue;
                            if (sp != null) { Undo.RecordObject(sp, "Rein paint"); sp.position = new Vector3(x0 + cx + 0.5f, y0 + cy, 0f); }
                            break;
                        }
                    }
                }
            foreach (var d in doors)
            {
                var so = new SerializedObject(d);
                var src = so.FindProperty("sources");
                src.arraySize = rings.Count;
                for (int i = 0; i < rings.Count; i++) src.GetArrayElementAtIndex(i).objectReferenceValue = rings[i];
                so.FindProperty("requireAll").boolValue = true;
                so.ApplyModifiedProperties();
                if (rings.Count == 0) log.AppendLine($"PERINGATAN {roomName}: pintu tanpa cincin (selalu tertutup)");
            }

            Dress(r);
            RebuildColliders();
            EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
            log.Append($"{roomName}: dilukis ({rings.Count} cincin, {doors.Count} pintu)");
            return log.ToString();
        }

        /// <summary>
        /// Lukis room dari berkas teks: baris 1 = nama petak batu, lalu 23 baris peta, lalu baris tambahan opsional
        /// <c>@napas padat hilang</c> (irama Batu Napas).
        /// Nama room = nama berkas.
        /// </summary>
        public static string PaintFromFile(string path)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            var lines = System.IO.File.ReadAllLines(path).Where(l => l.Length > 0).ToArray();
            var rows = lines.Skip(1).Where(l => !l.StartsWith("@")).ToArray();
            float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
            var nap = lines.FirstOrDefault(l => l.StartsWith("@napas"));
            if (nap != null) { var v = nap.Split(' '); SetNapasRhythm(F(v[1]), F(v[2])); }
            else SetNapasRhythm(2f, 2f);
            return Paint(name, lines[0], rows);
        }

        private static float napasOn = 2f, napasOff = 2f;

        /// <summary>Irama Batu Napas untuk pemanggilan <see cref="Paint"/> berikutnya (detik padat / detik hilang).</summary>
        public static void SetNapasRhythm(float on, float off) { napasOn = on; napasOff = off; }

        /// <summary>
        /// Tilemap duri untuk satu arah. Duri hanya membunuh bila Rein bergerak ke arahnya, jadi tiap arah butuh
        /// tilemap sendiri (salinan tilemap "Duri" dengan arah komponen Spikes yang berbeda).
        /// </summary>
        public static Tilemap SpikeMap(string name, Spikes.Direction dir)
        {
            var existing = Object.FindObjectsByType<Tilemap>().FirstOrDefault(t => t.name == name);
            if (existing != null) return existing;
            var src = Map("Duri").gameObject;
            var go = Object.Instantiate(src, src.transform.parent);
            go.name = name;
            Undo.RegisterCreatedObjectUndo(go, "Rein paint");
            var map = go.GetComponent<Tilemap>();
            map.ClearAllTiles();
            var so = new SerializedObject(go.GetComponent<Spikes>());
            so.FindProperty("direction").enumValueIndex = (int)dir;
            so.ApplyModifiedPropertiesWithoutUndo();
            return map;
        }

        private static void PutSpike(Tilemap map, Vector3Int p, TileBase tile, float degrees)
        {
            map.SetTile(p, tile);
            map.SetTileFlags(p, TileFlags.None);
            map.SetTransformMatrix(p, Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, degrees), Vector3.one));
        }

        /// <summary>
        /// Bangun ulang collider semua tilemap. Tanpa ini, CompositeCollider2D bisa tersimpan dengan bentuk lama
        /// (petak baru tidak padat, petak yang dihapus masih padat).
        /// </summary>
        public static void RebuildColliders()
        {
            foreach (var t in Object.FindObjectsByType<Tilemap>())
            {
                var tc = t.GetComponent<TilemapCollider2D>();
                if (tc == null) continue;
                tc.enabled = false;
                tc.enabled = true;
                tc.ProcessTilemapChanges();
                var cc = t.GetComponent<CompositeCollider2D>();
                if (cc != null) cc.GenerateGeometry();
            }
        }

        private static GameObject Place(string prefab, Room room, Vector3 center, Vector2 size)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + prefab + ".prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, room.transform);
            Undo.RegisterCreatedObjectUndo(go, "Rein paint");
            go.transform.position = center;
            if (size != Vector2.zero)
            {
                var bc = go.GetComponent<BoxCollider2D>();
                if (bc != null) { bc.size = size; bc.offset = Vector2.zero; }
                foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>(true))
                    if (sr.drawMode != SpriteDrawMode.Simple) sr.size = size;
            }
            return go;
        }

        /// <summary>Hiasan otomatis: rumput/bunga/batu kecil di atas permukaan, sulur di bawah atap.</summary>
        public static void Dress(Rect r)
        {
            Tilemap solid = Map("Solid"), decor = Map("Decor"), duri = Map("Duri");
            var spikeMaps = Object.FindObjectsByType<Tilemap>().Where(t => t.name.StartsWith("Duri")).ToArray();
            TileBase grass0 = Tile("Deco_Grass0"), grass1 = Tile("Deco_Grass1"), vine = Tile("Deco_Vine"),
                flower = Tile("Deco_Flower"), rock = Tile("Deco_Rock");
            for (int x = Mathf.RoundToInt(r.xMin); x < Mathf.RoundToInt(r.xMax); x++)
                for (int y = Mathf.RoundToInt(r.yMin); y < Mathf.RoundToInt(r.yMax); y++)
                {
                    var p = new Vector3Int(x, y, 0);
                    if (solid.HasTile(p) || spikeMaps.Any(m => m.HasTile(p))) continue;
                    int hsh = (x * 73856093) ^ (y * 19349663);
                    int v = Mathf.Abs(hsh) % 100;
                    bool floor = solid.HasTile(p + Vector3Int.down), ceiling = solid.HasTile(p + Vector3Int.up);
                    if (floor) decor.SetTile(p, v < 22 ? grass0 : v < 40 ? grass1 : v < 46 ? flower : v < 50 ? rock : null);
                    else if (ceiling) decor.SetTile(p, v < 14 ? vine : null);
                }
        }
    }
}
