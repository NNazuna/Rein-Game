using System.Collections.Generic;
using System.Linq;
using Rein.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Rein.EditorTools
{
    /// <summary>
    /// Membangun latar parallax tiap zona kamera (Lereng, Hutan, Tebing, Puncak): pemandangan pegunungan tanpa
    /// permukiman, sedikit lapis dan kalem seperti Celeste (gunung salju & pinus sfelly79, Mist Forest, Mountain Dusk).
    /// Hasilnya objek Level/Parallax_&lt;Zona&gt; berisi <see cref="ParallaxLayer"/> dan <see cref="AmbientParticles"/>.
    /// Langit & siluet lama di Latar tiap room zona itu dinonaktifkan (tidak dihapus).
    /// Ubah warna/kecepatan di daftar Zones lalu jalankan menu ini lagi.
    /// </summary>
    public static class ReinParallaxBuilder
    {
        private const string Dir = "Assets/Art/Latar/Parallax/";
        private const float HalfScreenHeight = 8.4375f;

        /// <summary>
        /// Satu lapisan. Sky = menutup layar penuh, ikut kamera, diperbesar 2× dan diulang mendatar;
        /// selain itu diulang mendatar dan rata bawah layar (dinaikkan <see cref="raise"/> unit).
        /// </summary>
        private struct Layer
        {
            public string sprite;
            public bool sky;
            public float followX, followY, raise, drift, z, minX, maxX;
            public int order;
            public Color color;
            public bool flipY;
        }

        private static Layer Sky(string sprite, Color color, float drift = 0f) =>
            new() { sprite = sprite, sky = true, followX = 1f, followY = 1f, order = -20, color = color, drift = drift, minX = -1e5f, maxX = 1e5f };

        private static Layer Band(string sprite, int order, float fx, float fy, Color color, float raise = 0f, float drift = 0f,
            float minX = -1e5f, float maxX = 1e5f) =>
            new() { sprite = sprite, followX = fx, followY = fy, order = order, color = color, raise = raise, drift = drift, minX = minX, maxX = maxX };

        /// <summary>Partikel suasana per zona.</summary>
        private struct Motes
        {
            public int count;
            public Color a, b;
            public Vector2Int size;
            public Vector2 velocity;
            public float sway, swaySpeed;
            public bool twinkle;
        }

        /// <summary>
        /// Selubung warna langit di depan semua lapisan latar (di belakang petak). Meredam kontras dan warna latar
        /// supaya tidak ramai dan pijakan tetap paling menonjol, seperti latar Celeste yang kalem.
        /// </summary>
        private static Layer Haze(Color color) =>
            new() { sprite = HazeSprite, sky = true, followX = 1f, followY = 1f, order = -12, color = color, minX = -1e5f, maxX = 1e5f };

        private const string HazeSprite = "Selubung";

        // Sengaja sedikit lapisan dan sedikit partikel: latar cukup memberi suasana, bukan pusat perhatian.
        private static readonly Dictionary<string, (Vector2 anchor, Layer[] layers, Motes[] motes)> Zones = new()
        {
            // Prolog (kaki gunung) + Bab 2 (lereng), malam terang bulan: langit berbintang, gunung bersalju yang akan
            // didaki, dan hutan pinus (sfelly79, satu artis dengan petak salju). Tanpa rumah: ini pegunungan.
            ["Lereng"] = (new Vector2(60f, HalfScreenHeight), new[]
            {
                // Malam (Mbah Sum: "malam-malam begini"): langit biru tua, gunung tersinari bulan, pinus gelap.
                // Pijakan di depan tetap terang supaya tidak suram.
                Sky("MalamDesa/night-town-background-sky", new Color(0.62f, 0.66f, 0.98f)),
                Band("Salju/Salju_Gunung", -18, 0.92f, 1f, new Color(0.58f, 0.64f, 0.90f), 2.5f),
                Band("Salju/Salju_Pinus", -16, 0.78f, 1f, new Color(0.34f, 0.40f, 0.64f), 2.5f),
                Haze(new Color(0.10f, 0.13f, 0.30f, 0.20f)),
            }, new[]
            {
                // Bintang berkelip (hampir diam) + sedikit kunang kecil hangat.
                new Motes { count = 14, a = new Color(1f, 1f, 1f, 0.85f), b = new Color(0.75f, 0.85f, 1f, 0.7f), size = new Vector2Int(1, 1),
                    velocity = new Vector2(0.02f, 0f), sway = 0.05f, swaySpeed = 0.2f, twinkle = true },
                new Motes { count = 4, a = new Color(1f, 0.92f, 0.6f, 0.75f), b = new Color(1f, 0.85f, 0.5f, 0.6f), size = new Vector2Int(1, 1),
                    velocity = new Vector2(0.12f, 0.04f), sway = 0.4f, swaySpeed = 0.6f, twinkle = true },
            }),
            // Bab 3, hutan berkabut: pepohonan jauh + dua lapis kabut tanah buatan sendiri (noise ber-dither, menyambung
            // tanpa ujung) yang hanyut berlawanan pelan + sedikit daun gugur.
            ["Hutan"] = (new Vector2(520f, HalfScreenHeight), new[]
            {
                Sky("HutanKabut/mist-forest-background-back", Color.white, 0.05f),
                Band("HutanKabut/mist-forest-background-back-trees", -19, 0.92f, 1f, Color.white, 0f),
                Band("HutanKabut/mist-forest-background-rocks", -17, 0.75f, 1f, new Color(0.90f, 0.95f, 0.95f), -1f),
                Haze(new Color(0.85f, 0.93f, 0.95f, 0.22f)),
                new Layer { sprite = "Kabut/Kabut_Tanah_1", followX = 0.85f, followY = 1f, order = -11, z = -0.1f, minX = -1e5f, maxX = 1e5f,
                    color = new Color(0.86f, 0.93f, 0.95f, 0.45f), raise = 1f, drift = 0.25f },
                new Layer { sprite = "Kabut/Kabut_Tanah_2", followX = 0.65f, followY = 1f, order = -10, z = -0.1f, minX = -1e5f, maxX = 1e5f,
                    color = new Color(0.90f, 0.95f, 0.97f, 0.35f), raise = -0.5f, drift = -0.4f },
            }, new[]
            {
                new Motes { count = 7, a = new Color(0.55f, 0.70f, 0.40f, 0.7f), b = new Color(0.75f, 0.70f, 0.40f, 0.7f), size = new Vector2Int(2, 1),
                    velocity = new Vector2(0.3f, -0.45f), sway = 0.5f, swaySpeed = 1.4f },
            }),
            // Bab 4, tebing: Mountain Dusk tanpa awan dekat; lapisan dekat tenggelam saat Rein memanjat.
            ["Tebing"] = (new Vector2(700f, HalfScreenHeight), new[]
            {
                Sky("Senja/sky", Color.white),
                Band("Senja/far-mountains", -18, 0.90f, 0.93f, Color.white),
                Band("Senja/mountains", -17, 0.80f, 0.88f, new Color(0.95f, 0.90f, 1.00f)),
                Band("Senja/trees", -15, 0.55f, 0.75f, new Color(0.80f, 0.80f, 0.92f)),
                Haze(new Color(0.85f, 0.72f, 0.90f, 0.30f)),
            }, new[]
            {
                new Motes { count = 6, a = new Color(1f, 0.85f, 0.7f, 0.45f), b = new Color(0.9f, 0.85f, 1f, 0.4f), size = new Vector2Int(1, 1),
                    velocity = new Vector2(1.2f, 0.1f), sway = 0.2f, swaySpeed = 2f },
            }),
            // Jurang → Puncak, fajar: langit merah muda berawan dan puncak-puncak bersalju tersinari fajar (seperti puncak
            // di Celeste). Gunung salju yang sama dengan Lereng, diberi rona fajar.
            ["Puncak"] = (new Vector2(760f, HalfScreenHeight), new[]
            {
                Sky("Fajar/rocky-back", Color.white, 0.06f),
                Band("Salju/Salju_Gunung", -18, 0.92f, 0.95f, new Color(1.00f, 0.86f, 0.90f), 1.5f),
                Haze(new Color(1.00f, 0.85f, 0.85f, 0.22f)),
            }, new[]
            {
                new Motes { count = 5, a = new Color(1f, 1f, 1f, 0.4f), b = new Color(1f, 0.85f, 0.85f, 0.35f), size = new Vector2Int(3, 1),
                    velocity = new Vector2(2f, 0.08f), sway = 0.1f, swaySpeed = 3f },
            }),
        };

        [MenuItem("Rein/Bangun Ulang Latar Parallax (semua zona)")]
        public static void BuildAll()
        {
            Transform level = GameObject.Find("Level").transform;
            foreach (var kv in Zones) Build(level, kv.Key, kv.Value.anchor, kv.Value.layers, kv.Value.motes);
            EditorSceneManager.MarkSceneDirty(level.gameObject.scene);
            Debug.Log("[Rein] Latar parallax dibangun ulang.");
        }

        /// <summary>Bangun ulang satu zona saja (zona lain tidak disentuh).</summary>
        public static void BuildZone(string zone)
        {
            Transform level = GameObject.Find("Level").transform;
            var z = Zones[zone];
            Build(level, zone, z.anchor, z.layers, z.motes);
            EditorSceneManager.MarkSceneDirty(level.gameObject.scene);
        }

        private static void Build(Transform level, string zone, Vector2 anchor, Layer[] layers, Motes[] motes)
        {
            Transform old = level.Find("Parallax_" + zone);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Parallax_" + zone).transform;
            root.SetParent(level, false);
            foreach (Layer l in layers)
            {
                Sprite sprite = LoadSprite(l.sprite);
                var go = new GameObject(l.sprite.Substring(l.sprite.IndexOf('/') + 1));
                go.transform.SetParent(root, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = l.order;
                sr.color = l.color;
                sr.flipY = l.flipY;
                sr.drawMode = SpriteDrawMode.Tiled;
                var p = go.AddComponent<ParallaxLayer>();
                p.zone = zone;
                p.followX = l.followX;
                p.followY = l.followY;
                p.anchor = anchor;
                p.driftSpeed = l.drift;
                p.visibleX = new Vector2(l.minX, l.maxX);
                if (l.sky)
                {
                    // Langit: diperbesar 2× supaya selalu menutup layar, diulang mendatar.
                    go.transform.localScale = new Vector3(2f, 2f, 1f);
                    sr.size = new Vector2(48f, l.sprite == HazeSprite ? 20f : sprite.bounds.size.y);
                    p.offset = Vector2.zero;
                }
                else
                {
                    sr.size = new Vector2(640f, sprite.bounds.size.y);
                    p.offset = new Vector2(0f, -HalfScreenHeight + sprite.bounds.size.y / 2f + l.raise);
                }
                go.transform.position = new Vector3(anchor.x + p.offset.x, anchor.y + p.offset.y, l.z);
            }

            foreach (Motes m in motes)
            {
                var go = new GameObject("Partikel");
                go.transform.SetParent(root, false);
                var a = go.AddComponent<AmbientParticles>();
                a.zone = zone;
                a.count = m.count;
                a.colorA = m.a;
                a.colorB = m.b;
                a.size = m.size;
                a.velocity = m.velocity;
                a.swayAmount = m.sway;
                a.swaySpeed = m.swaySpeed;
                a.twinkle = m.twinkle;
            }

            foreach (Room room in Object.FindObjectsByType<Room>(FindObjectsInactive.Include).Where(r => r.Zone == zone))
            {
                Transform latar = room.transform.Find("Latar");
                if (latar == null) continue;
                foreach (Transform child in latar)
                    if (child.GetComponent<SpriteRenderer>() != null) child.gameObject.SetActive(false);
            }
        }

        private static Sprite LoadSprite(string name)
        {
            string path = Dir + name + ".png";
            if (name == HazeSprite && !System.IO.File.Exists(path))
            {
                // Petak putih polos 16×16 untuk selubung warna (diwarnai lewat Color di Sprite Renderer).
                var tex = new Texture2D(16, 16);
                tex.SetPixels(Enumerable.Repeat(Color.white, 256).ToArray());
                System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.textureType = TextureImporterType.Sprite;
                imp.spritePixelsPerUnit = 16;
                imp.filterMode = FilterMode.Point;
                imp.SaveAndReimport();
            }
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            if (settings.spriteMeshType != SpriteMeshType.FullRect || ti.spriteImportMode != SpriteImportMode.Single)
            {
                ti.spriteImportMode = SpriteImportMode.Single;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings(settings);
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
