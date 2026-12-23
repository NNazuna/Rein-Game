using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Linimasa suasana: selapis warna tipis di atas dunia gim (di bawah UI) yang mengikuti JAM perjalanan Rein.
    /// Setiap room di jalur cerita punya posisi waktu 0–1 (0 = berangkat dari desa ±23.00, 1 = matahari terbit di
    /// puncak). Warna diambil dari gradien malam → menjelang subuh → fajar, jadi waktu hanya bergerak maju dan tidak
    /// lompat-lompat antar-area. Perpindahan warna dibuat pelan. Room di luar jalur (ruang kenangan, konseling)
    /// tidak diwarnai.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class SuasanaArea : MonoBehaviour
    {
        [Tooltip("Urutan room di jalur cerita, dari berangkat sampai puncak. Posisi waktu dihitung dari urutan ini.")]
        public string[] urutanRoom =
        {
            "Halte", "GangDesa", "JalanDesa", "Warung",
            "Prolog1", "Prolog2", "Prolog3", "LorongRelief", "Room1", "Room2", "Room3", "SelasarKolam", "Room4",
            "Room5", "Room6", "Lereng3", "Lereng4", "Pondok", "Hutan1", "Hutan2", "Hutan3", "E1",
            "JalurTurun", "F1", "F2", "F3", "F4", "Jurang", "Puncak1", "Puncak2", "Puncak3", "PuncakSauh", "PuncakAkhir",
        };

        [Tooltip("Warna suasana menurut waktu (0 = berangkat malam, 1 = matahari terbit). Alfa = kekuatan lapisan.")]
        public Gradient linimasa = DefaultGradient();

        [Tooltip("Lama perpindahan warna saat pindah room (detik).")]
        public float waktuBerganti = 2f;
        [Tooltip("Urutan gambar lapisan depan: di atas dunia (Rein 10–11, efek ±12) tetapi di bawah UI IMGUI.")]
        public int sortingOrder = 40;
        [Tooltip("Urutan gambar lapisan belakang: di atas latar parallax (−20 sampai −12) tetapi di bawah petak latar (−10).")]
        public int sortingOrderBelakang = -11;
        [Tooltip("Kekuatan lapisan depan dibanding lapisan belakang (0–1). Kecil supaya petak padat, Rein, dan benda " +
                 "tetap kontras terhadap latar dan tidak tampak seperti latar.")]
        [Range(0f, 1f)] public float kekuatanDepan = 0.3f;

        private SpriteRenderer sr, srBelakang;
        private Camera cam;
        private Color current;
        private bool started;

        /// <summary>
        /// Gradien bawaan, disusun dari jam perjalanan:
        /// desa ±23.00 (biru malam) → candi ±00.30 → lereng dan hutan ±02.00 (paling pekat) →
        /// jalur turun ±04.00 (biru keunguan) → atas tebing ±04.45 (langit mulai terang) →
        /// pendakian ±05.15 (semburat jingga) → puncak (matahari terbit, hangat).
        /// </summary>
        private static Gradient DefaultGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                // Kekuatan lapisan diukur dari kecerahan rata-rata layar tiap area, supaya hasil akhirnya
                // gelap merata sepanjang malam (±0,15–0,20) lalu naik pelan: jalur turun ±0,27, jurang ±0,35,
                // pendakian ±0,45, puncak terang fajar. Hutan (latar asli pucat) butuh lapisan paling tebal.
                new[]
                {
                    new GradientColorKey(new Color(0.10f, 0.14f, 0.36f), 0.00f),
                    new GradientColorKey(new Color(0.07f, 0.10f, 0.24f), 0.30f),
                    new GradientColorKey(new Color(0.05f, 0.08f, 0.20f), 0.55f),
                    new GradientColorKey(new Color(0.10f, 0.10f, 0.28f), 0.70f),
                    new GradientColorKey(new Color(0.22f, 0.15f, 0.34f), 0.82f),
                    new GradientColorKey(new Color(0.35f, 0.22f, 0.35f), 0.90f),
                    new GradientColorKey(new Color(0.85f, 0.55f, 0.42f), 0.95f),
                    new GradientColorKey(new Color(1.00f, 0.75f, 0.45f), 1.00f),
                },
                // Nilai alfa ditera dari hasil ukur (Unity mencampur warna dalam ruang linear, jadi lapisan perlu
                // lebih tebal untuk latar yang pucat seperti hutan berkabut).
                new[]
                {
                    new GradientAlphaKey(0.14f, 0.00f),
                    new GradientAlphaKey(0.45f, 0.50f),
                    new GradientAlphaKey(0.88f, 0.56f),
                    new GradientAlphaKey(0.80f, 0.68f),
                    new GradientAlphaKey(0.80f, 0.78f),
                    new GradientAlphaKey(0.78f, 0.88f),
                    new GradientAlphaKey(0.60f, 0.92f),
                    new GradientAlphaKey(0.06f, 1.00f),
                });
            return g;
        }

        private void Awake()
        {
            cam = GetComponentInParent<Camera>();
            if (cam == null) cam = Camera.main;
            sr = BuatLapisan("LapisanSuasana", sortingOrder);
            srBelakang = BuatLapisan("LapisanSuasanaBelakang", sortingOrderBelakang);
        }

        private SpriteRenderer BuatLapisan(string nama, int urutan)
        {
            var tex = Texture2D.whiteTexture;
            var go = new GameObject(nama);
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
            r.sortingOrder = urutan;
            r.enabled = false;
            return r;
        }

        /// <summary>Posisi waktu room saat ini (0–1), atau -1 bila room tidak ada di jalur cerita.</summary>
        public float Waktu(Room room)
        {
            if (room == null) return -1f;
            int i = System.Array.IndexOf(urutanRoom, room.name);
            return i < 0 ? -1f : (float)i / Mathf.Max(1, urutanRoom.Length - 1);
        }

        private void LateUpdate()
        {
            if (cam == null) { cam = Camera.main; if (cam == null) return; }
            float t = Waktu(Room.Current);
            Color target = t < 0f ? new Color(current.r, current.g, current.b, 0f) : linimasa.Evaluate(t);
            if (!started && t >= 0f) { current = target; started = true; }
            float k = Time.unscaledDeltaTime / Mathf.Max(0.01f, waktuBerganti);
            current = new Color(Mathf.MoveTowards(current.r, target.r, k), Mathf.MoveTowards(current.g, target.g, k),
                                Mathf.MoveTowards(current.b, target.b, k), Mathf.MoveTowards(current.a, target.a, k * 0.5f));
            // Lapisan belakang memberi warna penuh pada langit dan gunung; lapisan depan hanya tipis supaya dunia
            // tetap satu suasana tanpa membuat petak padat dan Rein pudar seperti latar.
            srBelakang.color = current;
            sr.color = new Color(current.r, current.g, current.b, current.a * kekuatanDepan);
            Vector3 c = cam.transform.position;
            float h = cam.orthographicSize * 2f + 2f, w = h * cam.aspect + 2f;
            foreach (var r in new[] { sr, srBelakang })
            {
                r.enabled = r.color.a > 0.001f;
                r.transform.position = new Vector3(c.x, c.y, c.z + 1f);
                r.transform.localScale = new Vector3(w, h, 1f);
            }
        }
    }
}
