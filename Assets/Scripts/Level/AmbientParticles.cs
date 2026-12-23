using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Partikel suasana yang ringan (daun gugur, debu angin, serbuk cahaya) di sekitar kamera, supaya latar terasa hidup.
    /// Hanya aktif di zona room yang sama dengan <see cref="zone"/>. Partikel yang keluar layar muncul lagi di sisi seberang,
    /// jadi kepadatannya tetap. Digambar di belakang petak supaya tidak mengganggu keterbacaan pijakan.
    /// </summary>
    [DefaultExecutionOrder(101)]
    public class AmbientParticles : MonoBehaviour
    {
        [Tooltip("Zona room tempat partikel tampil (sama dengan isian 'zone' di Room).")]
        public string zone;
        [Min(1)] public int count = 24;
        public Color colorA = Color.white;
        public Color colorB = Color.white;
        [Tooltip("Ukuran partikel dalam piksel gim (lebar, tinggi).")]
        public Vector2Int size = new(1, 1);
        [Tooltip("Kecepatan dasar (unit per detik), mis. (0.6, -0.4) = hanyut ke kanan sambil turun.")]
        public Vector2 velocity = new(0.3f, -0.4f);
        [Tooltip("Variasi kecepatan antar partikel (0–1).")]
        [Range(0f, 1f)] public float speedJitter = 0.4f;
        [Tooltip("Ayunan ke samping (unit) dan kecepatannya, mis. daun yang melayang.")]
        public float swayAmount = 0.4f, swaySpeed = 1.5f;
        [Tooltip("Kedip pelan (untuk serbuk cahaya).")]
        public bool twinkle;
        public int sortingOrder = -9;

        private const float PixelsPerUnit = 16f;
        private struct Mote
        {
            public Transform t;
            public SpriteRenderer sr;
            public Vector2 pos, vel;
            public float phase, alpha;
        }

        private Mote[] motes;
        private bool seeded;

        private void Awake()
        {
            // Satu piksel debu putih (digambar di Aseprite, Resources/Latar_Hidup/Debu), diwarnai lewat SpriteRenderer.color.
            Sprite px = Rein.Core.AsetGambar.Satu("Latar_Hidup/Debu", PixelsPerUnit, new Vector2(0.5f, 0.5f));
            motes = new Mote[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Partikel");
                go.transform.SetParent(transform, false);
                go.transform.localScale = new Vector3(size.x, size.y, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = px;
                sr.sortingOrder = sortingOrder;
                motes[i] = new Mote { t = go.transform, sr = sr, phase = Random.value * 10f, alpha = Random.Range(0.45f, 1f) };
                sr.color = Color.Lerp(colorA, colorB, Random.value);
                motes[i].vel = velocity * (1f + Random.Range(-speedJitter, speedJitter));
            }
        }

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null || motes == null) return;
            bool show = Room.Current != null && Room.Current.Zone == zone;
            for (int i = 0; i < motes.Length; i++) motes[i].sr.enabled = show;
            if (!show) { seeded = false; return; }

            float h = cam.orthographicSize, w = h * cam.aspect;
            Vector2 c = cam.transform.position;
            var view = new Rect(c.x - w - 1f, c.y - h - 1f, 2f * w + 2f, 2f * h + 2f);
            float dt = Time.deltaTime, time = Time.time;
            for (int i = 0; i < motes.Length; i++)
            {
                ref Mote m = ref motes[i];
                if (!seeded) m.pos = new Vector2(Random.Range(view.xMin, view.xMax), Random.Range(view.yMin, view.yMax));
                m.pos += m.vel * dt;
                // Keluar layar: muncul lagi di sisi seberang.
                if (m.pos.x < view.xMin) m.pos.x += view.width;
                else if (m.pos.x > view.xMax) m.pos.x -= view.width;
                if (m.pos.y < view.yMin) m.pos.y += view.height;
                else if (m.pos.y > view.yMax) m.pos.y -= view.height;
                float sway = Mathf.Sin(time * swaySpeed + m.phase) * swayAmount;
                Vector2 p = m.pos + new Vector2(sway, 0f);
                p = new Vector2(Mathf.Round(p.x * PixelsPerUnit), Mathf.Round(p.y * PixelsPerUnit)) / PixelsPerUnit;
                m.t.position = new Vector3(p.x, p.y, 0f);
                Color col = m.sr.color;
                col.a = twinkle ? m.alpha * (0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(time * 2.3f + m.phase * 3f))) : m.alpha;
                m.sr.color = col;
            }
            seeded = true;
        }
    }
}
