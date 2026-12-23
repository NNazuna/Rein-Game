using Rein.Core;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Kehidupan kecil di latar supaya dunia tidak terasa sepi: kunang-kunang, ngengat di lampu, debu cahaya,
    /// tetesan air dari langit-langit, kelelawar yang melintas, dan burung saat fajar. Semua gambar digambar sendiri di
    /// Aseprite (Resources/Latar_Hidup). Hanya bekerja ketika kamera melihat <see cref="area"/>, jadi murah.
    /// Opsional: suara jangkrik yang juga dibuat oleh kode, makin keras saat kamera berada di dalam area.
    /// </summary>
    [DefaultExecutionOrder(102)]
    public class KehidupanLatar : MonoBehaviour
    {
        public enum Jenis { KunangKunang, Ngengat, Debu, TetesAir, Kelelawar, Burung, Asap, Kucing, Obor }

        public Jenis jenis = Jenis.KunangKunang;
        [Tooltip("Daerah dunia tempat makhluk ini hidup (x, y = sudut kiri bawah).")]
        public Rect area = new(0f, 3f, 40f, 10f);
        [Min(1)] public int jumlah = 10;
        public Color warna = new(1f, 0.95f, 0.55f, 1f);
        [Tooltip("Kelelawar dan burung: jeda acak antar-kemunculan (detik).")]
        public Vector2 jeda = new(6f, 14f);
        [Tooltip("Bingkai animasi dari aset unduhan (kucing, obor). Bila diisi, dipakai menggantikan gambar buatan kode.")]
        public Sprite[] bingkaiAset;
        [Tooltip("Kecepatan animasi bingkai aset (bingkai per detik).")]
        public float fpsAset = 6f;
        [Tooltip("Suara jangkrik buatan kode, terdengar saat kamera di dalam area.")]
        public bool suaraJangkrik;
        [Range(0f, 1f)] public float volumeJangkrik = 0.25f;

        private const float Ppu = 16f;
        private static Sprite dot, glow, drop;
        private static Sprite[] batFrames, birdFrames, catFrames, flameFrames;
        private static Sprite torchBody, glowBig;
        private static Sprite puff;
        private static AudioClip cricketClip;

        private struct Item
        {
            public Transform t, halo;
            public SpriteRenderer sr, haloSr;
            public Vector2 pos, vel;
            public float phase, timer, floorY, speed;
            public bool live;
        }

        private Item[] items;
        private AudioSource audioSource;
        private Camera cam;
        private float flockTimer;

        private void Awake()
        {
            BuildSprites();
            cam = Camera.main;
            int n = jenis is Jenis.Kelelawar or Jenis.Burung ? Mathf.Max(jumlah, 1) : jumlah;
            items = new Item[n];
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject(jenis.ToString());
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = SortingOrder;
                sr.color = warna;
                sr.sprite = jenis switch
                {
                    Jenis.TetesAir => drop,
                    Jenis.Kelelawar => batFrames[0],
                    Jenis.Burung => birdFrames[0],
                    Jenis.Asap => puff,
                    Jenis.Kucing => catFrames[0],
                    Jenis.Obor => flameFrames[0],
                    _ => dot,
                };
                if (bingkaiAset != null && bingkaiAset.Length > 0) sr.sprite = bingkaiAset[0];
                if (jenis == Jenis.Obor)
                {
                    // Gagang obor (diam, hanya bila tidak memakai aset yang sudah bergagang) dan cahaya hangat.
                    var body = new GameObject("Gagang");
                    body.transform.SetParent(go.transform, false);
                    body.transform.localPosition = new Vector3(0f, -0.4375f, 0f);
                    var bs = body.AddComponent<SpriteRenderer>();
                    bs.sprite = bingkaiAset != null && bingkaiAset.Length > 0 ? null : torchBody;
                    bs.sortingOrder = SortingOrder;
                    var h = new GameObject("Cahaya");
                    h.transform.SetParent(go.transform, false);
                    h.transform.localScale = new Vector3(2f, 2f, 1f);
                    var hs = h.AddComponent<SpriteRenderer>();
                    hs.sprite = glowBig;
                    hs.sortingOrder = -9;
                    sr.color = Color.white;
                }
                var item = new Item { t = go.transform, sr = sr, phase = Random.value * 20f };
                if (jenis == Jenis.KunangKunang)
                {
                    var h = new GameObject("Cahaya");
                    h.transform.SetParent(go.transform, false);
                    var hs = h.AddComponent<SpriteRenderer>();
                    hs.sprite = glow;
                    hs.sortingOrder = SortingOrder - 1;
                    item.halo = h.transform;
                    item.haloSr = hs;
                }
                item.pos = jenis == Jenis.Obor
                    ? new Vector2(area.xMin + (n > 1 ? area.width * i / (n - 1) : area.width * 0.5f), area.yMin)
                    : RandomPoint();
                if (jenis == Jenis.Obor)
                {
                    go.transform.position = Snap(item.pos);
                    item.haloSr = go.transform.Find("Cahaya").GetComponent<SpriteRenderer>();
                }
                item.vel = Random.insideUnitCircle * 0.3f;
                item.timer = Random.Range(0f, jeda.y);
                items[i] = item;
            }
            flockTimer = Random.Range(jeda.x * 0.3f, jeda.y * 0.5f);

            if (suaraJangkrik)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.clip = CricketClip();
                audioSource.loop = true;
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;
                audioSource.volume = 0f;
            }
        }

        private int SortingOrder => jenis switch
        {
            Jenis.Kelelawar or Jenis.Burung => -9,
            Jenis.Debu or Jenis.Asap or Jenis.Obor => -5,
            Jenis.Kucing => 4,
            Jenis.TetesAir => 1,
            _ => 3,
        };

        private Vector2 RandomPoint() => new(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));

        private Rect ViewRect()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return Rect.zero;
            float h = cam.orthographicSize * 2f, w = h * cam.aspect;
            Vector3 c = cam.transform.position;
            return new Rect(c.x - w * 0.5f, c.y - h * 0.5f, w, h);
        }

        private void Update()
        {
            if (items == null) return; // skrip dimuat ulang saat Play: Awake tidak berjalan lagi
            Rect view = ViewRect();
            bool visible = view.Overlaps(area);
            UpdateSound(view);
            if (!visible)
            {
                SetVisible(false);
                return;
            }
            float dt = Time.deltaTime;
            float t = Time.time;
            switch (jenis)
            {
                case Jenis.KunangKunang: Wander(dt, t, 0.45f, true); break;
                case Jenis.Debu: Wander(dt, t, 0.12f, false); break;
                case Jenis.Ngengat: Orbit(t); break;
                case Jenis.TetesAir: Drips(dt); break;
                case Jenis.Kelelawar: Flyers(dt, t, batFrames, 5.5f, 0.6f, 9f); break;
                case Jenis.Burung: Flyers(dt, t, birdFrames, 2.6f, 0.25f, 5f); break;
                case Jenis.Asap: Smoke(dt); break;
                case Jenis.Kucing: Cat(t); break;
                case Jenis.Obor: Torches(t); break;
            }
        }

        /// <summary>Api obor berganti bingkai dan cahayanya berdenyut tidak beraturan.</summary>
        private void Torches(float t)
        {
            for (int i = 0; i < items.Length; i++)
            {
                ref Item it = ref items[i];
                it.sr.enabled = true;
                it.sr.sprite = bingkaiAset != null && bingkaiAset.Length > 0
                    ? bingkaiAset[(int)((t + it.phase) * fpsAset) % bingkaiAset.Length]
                    : flameFrames[(int)((t + it.phase) * 8f) % flameFrames.Length];
                float n = Mathf.PerlinNoise(t * 4f, it.phase);
                if (it.haloSr != null)
                {
                    it.haloSr.enabled = true;
                    it.haloSr.color = new Color(warna.r, warna.g, warna.b, 0.22f + 0.12f * n);
                }
            }
        }

        /// <summary>Asap tipis naik dari titik bawah-tengah area, melebar dan memudar.</summary>
        private void Smoke(float dt)
        {
            Vector2 src = new(area.center.x, area.yMin);
            for (int i = 0; i < items.Length; i++)
            {
                ref Item it = ref items[i];
                if (!it.live)
                {
                    it.timer -= dt;
                    it.sr.enabled = false;
                    if (it.timer > 0f) continue;
                    it.live = true;
                    it.pos = src + new Vector2(Random.Range(-0.15f, 0.15f), 0f);
                    it.phase = 0f;
                    it.speed = Random.Range(0.35f, 0.6f);
                }
                it.phase += dt;
                float life = it.phase / 3.2f;
                if (life >= 1f) { it.live = false; it.timer = Random.Range(0.1f, 0.6f); continue; }
                it.pos += new Vector2(Mathf.Sin(it.phase * 1.7f + i) * 0.12f + 0.08f, it.speed) * dt;
                float a = warna.a * Mathf.Sin(Mathf.PI * life) * 0.8f;
                it.sr.enabled = true;
                it.sr.color = new Color(warna.r, warna.g, warna.b, a);
                float s = 1f + life * 1.5f;
                it.t.localScale = new Vector3(s, s, 1f);
                it.t.position = Snap(it.pos);
            }
        }

        /// <summary>Kucing tidur melingkar di titik bawah-tengah area: bernapas pelan, sesekali mengibaskan ekor.</summary>
        private void Cat(float t)
        {
            ref Item it = ref items[0];
            it.sr.enabled = true;
            if (bingkaiAset != null && bingkaiAset.Length > 0)
            {
                // Animasi tidur dari aset unduhan; sprite 16×16 berpusat di tengah, jadi dinaikkan setengah petak.
                it.sr.sprite = bingkaiAset[(int)((t + it.phase) * fpsAset) % bingkaiAset.Length];
                it.sr.color = Color.white;
                it.t.localScale = Vector3.one;
                it.t.position = Snap(new Vector2(area.center.x, area.yMin + 0.5f));
            }
            else
            {
                float cycle = Mathf.Repeat(t + it.phase, 7f);
                it.sr.sprite = cycle > 6.2f ? catFrames[(int)(cycle * 8f) % 2] : catFrames[0];
                float breathe = 1f + Mathf.Sin(t * 1.6f) * 0.04f;
                it.t.localScale = new Vector3(1f, breathe, 1f);
                it.t.position = Snap(new Vector2(area.center.x, area.yMin + 0.16f));
            }
            for (int i = 1; i < items.Length; i++) items[i].sr.enabled = false;
        }

        private void SetVisible(bool on)
        {
            foreach (var it in items) if (it.sr != null && it.sr.enabled != on && (!on || it.live || jenis is not (Jenis.Kelelawar or Jenis.Burung or Jenis.TetesAir))) it.sr.enabled = on;
            if (!on) for (int i = 0; i < items.Length; i++) if (items[i].haloSr != null) items[i].haloSr.enabled = false;
        }

        /// <summary>Melayang pelan mengikuti noise; kunang-kunang berdenyut terang-redup.</summary>
        private void Wander(float dt, float t, float speed, bool pulse)
        {
            for (int i = 0; i < items.Length; i++)
            {
                ref Item it = ref items[i];
                float nx = Mathf.PerlinNoise(it.phase, t * 0.35f) - 0.5f;
                float ny = Mathf.PerlinNoise(t * 0.35f, it.phase) - 0.5f;
                it.vel = Vector2.Lerp(it.vel, new Vector2(nx, ny) * speed * 4f, dt * 1.5f);
                it.pos += it.vel * dt;
                if (!area.Contains(it.pos))
                    it.pos = new Vector2(Mathf.Repeat(it.pos.x - area.xMin, area.width) + area.xMin, Mathf.Clamp(it.pos.y, area.yMin, area.yMax));
                float a = pulse ? Mathf.Clamp01(0.25f + 0.75f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 1.3f + it.phase)), 2f)) : 0.5f + 0.5f * Mathf.Sin(t * 0.7f + it.phase);
                it.sr.enabled = true;
                it.sr.color = new Color(warna.r, warna.g, warna.b, warna.a * a);
                it.t.position = Snap(it.pos);
                if (it.haloSr != null)
                {
                    it.haloSr.enabled = true;
                    it.haloSr.color = new Color(warna.r, warna.g, warna.b, 0.6f * a);
                }
            }
        }

        /// <summary>Ngengat berputar tidak beraturan di sekitar cahaya lampu (tengah area).</summary>
        private void Orbit(float t)
        {
            Vector2 c = area.center;
            for (int i = 0; i < items.Length; i++)
            {
                ref Item it = ref items[i];
                float r = 0.35f + 0.5f * Mathf.PerlinNoise(it.phase, t * 0.8f);
                float ang = t * (2.2f + i * 0.4f) + it.phase;
                Vector2 jitter = new(Mathf.PerlinNoise(t * 6f, it.phase) - 0.5f, Mathf.PerlinNoise(it.phase, t * 6f) - 0.5f);
                it.sr.enabled = true;
                it.t.position = Snap(c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.7f) * r + jitter * 0.25f);
            }
        }

        private static readonly RaycastHit2D[] hits = new RaycastHit2D[4];

        private static float CastY(Vector2 from, Vector2 dir, float max)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            int n = Physics2D.Raycast(from, dir, filter, hits, max);
            return n > 0 ? hits[0].point.y : from.y + dir.y * max;
        }

        /// <summary>Tetesan jatuh dari langit-langit sampai lantai, lalu memercik kecil.</summary>
        private void Drips(float dt)
        {
            for (int i = 0; i < items.Length; i++)
            {
                ref Item it = ref items[i];
                if (!it.live)
                {
                    it.sr.enabled = false;
                    it.timer -= dt;
                    if (it.timer > 0f) continue;
                    float x = Random.Range(area.xMin, area.xMax);
                    float mid = area.center.y;
                    float top = CastY(new Vector2(x, mid), Vector2.up, area.height);
                    float floor = CastY(new Vector2(x, mid), Vector2.down, area.height);
                    if (top - floor < 3f) { it.timer = 0.5f; continue; }
                    it.live = true;
                    it.pos = new Vector2(x, top - 0.1f);
                    it.floorY = floor;
                    it.speed = 0f;
                    it.phase = 0f;
                    continue;
                }
                if (it.phase > 0f)
                {
                    // Percikan: titik air memendek lalu hilang.
                    it.phase -= dt;
                    it.sr.color = new Color(warna.r, warna.g, warna.b, warna.a * Mathf.Clamp01(it.phase / 0.15f));
                    if (it.phase <= 0f) { it.live = false; it.timer = Random.Range(jeda.x, jeda.y); }
                    continue;
                }
                it.speed += 22f * dt;
                it.pos.y -= it.speed * dt;
                it.sr.enabled = true;
                it.sr.color = warna;
                if (it.pos.y <= it.floorY)
                {
                    it.pos.y = it.floorY + 0.05f;
                    it.phase = 0.15f;
                    it.t.localScale = new Vector3(2f, 0.5f, 1f);
                }
                else it.t.localScale = Vector3.one;
                it.t.position = Snap(it.pos);
            }
        }

        /// <summary>Kelelawar/burung muncul berkelompok, melintas dari satu sisi area ke sisi lain sambil mengepak.</summary>
        private void Flyers(float dt, float t, Sprite[] frames, float speed, float bob, float flapFps)
        {
            bool anyLive = false;
            for (int i = 0; i < items.Length; i++) anyLive |= items[i].live;
            if (!anyLive)
            {
                foreach (var it in items) it.sr.enabled = false;
                flockTimer -= dt;
                if (flockTimer > 0f) return;
                flockTimer = Random.Range(jeda.x, jeda.y);
                bool right = Random.value < 0.5f;
                float y = Random.Range(area.yMin + 1f, area.yMax - 1f);
                int count = Random.Range(1, items.Length + 1);
                for (int i = 0; i < count; i++)
                {
                    ref Item it = ref items[i];
                    it.live = true;
                    it.pos = new Vector2(right ? area.xMin - 1f - i * 0.9f : area.xMax + 1f + i * 0.9f, y + Random.Range(-0.8f, 0.8f) + (jenis == Jenis.Burung ? -Mathf.Abs(i - count / 2f) * 0.4f : 0f));
                    it.vel = new Vector2((right ? 1f : -1f) * speed * Random.Range(0.85f, 1.15f), 0f);
                    it.phase = Random.value * 10f;
                }
                return;
            }
            for (int i = 0; i < items.Length; i++)
            {
                ref Item it = ref items[i];
                if (!it.live) { it.sr.enabled = false; continue; }
                it.pos += it.vel * dt;
                float yb = Mathf.Sin(t * 3f + it.phase) * bob;
                it.sr.enabled = true;
                it.sr.sprite = frames[(int)((t + it.phase) * flapFps) % frames.Length];
                it.sr.flipX = it.vel.x < 0f;
                it.t.position = Snap(it.pos + new Vector2(0f, yb));
                if (it.pos.x < area.xMin - 6f || it.pos.x > area.xMax + 6f) it.live = false;
            }
        }

        private void UpdateSound(Rect view)
        {
            if (audioSource == null) return;
            Vector2 c = view.center;
            float inside = area.Contains(c) ? 1f : 0f;
            float target = inside * volumeJangkrik * GameAudio.SfxVolume * (GameFlow.MenuOpen ? 0.4f : 1f);
            audioSource.volume = Mathf.MoveTowards(audioSource.volume, target, Time.unscaledDeltaTime * 0.4f);
            if (audioSource.volume > 0.001f && !audioSource.isPlaying) audioSource.Play();
            else if (audioSource.volume <= 0.001f && audioSource.isPlaying) audioSource.Stop();
        }

        private static Vector3 Snap(Vector2 p) =>
            new(Mathf.Round(p.x * Ppu) / Ppu, Mathf.Round(p.y * Ppu) / Ppu, 0f);

        // ---------------- sprite (digambar di Aseprite) ----------------
        // Semua gambar kehidupan latar ada di Resources/Latar_Hidup; berkas sumber .aseprite di
        // Docs/Aset/Sumber_Aseprite/Latar_Hidup. Gambar putih diwarnai oleh kode lewat SpriteRenderer.color.

        private static void BuildSprites()
        {
            if (dot != null) return;
            var tengah = new Vector2(0.5f, 0.5f);
            dot = AsetGambar.Satu("Latar_Hidup/Debu", Ppu, tengah);
            drop = AsetGambar.Satu("Latar_Hidup/Tetes", Ppu, tengah);
            glow = AsetGambar.Satu("Latar_Hidup/Cahaya_Kecil", Ppu, tengah);
            puff = AsetGambar.Satu("Latar_Hidup/Kepulan", Ppu, tengah);
            catFrames = AsetGambar.Lembar("Latar_Hidup/Kucing", 9, Ppu, tengah);
            torchBody = AsetGambar.Satu("Latar_Hidup/Obor_Gagang", Ppu, tengah);
            glowBig = AsetGambar.Satu("Latar_Hidup/Cahaya_Besar", Ppu, tengah);
            flameFrames = AsetGambar.Lembar("Latar_Hidup/Obor_Api", 5, Ppu, tengah);
            batFrames = AsetGambar.Lembar("Latar_Hidup/Kelelawar", 7, Ppu, tengah);
            birdFrames = AsetGambar.Lembar("Latar_Hidup/Burung", 5, Ppu, tengah);
        }

        /// <summary>
        /// Suara jangkrik sintetis (6 detik, berulang): dua ekor jangkrik dengan nada 4,3 kHz dan 4,9 kHz,
        /// masing-masing mengerik tiga denyut pendek dengan jeda tidak teratur. Karya sendiri, tanpa rekaman luar.
        /// </summary>
        private static AudioClip CricketClip()
        {
            if (cricketClip != null) return cricketClip;
            const int rate = 22050;
            const float length = 6f;
            int n = (int)(rate * length);
            var data = new float[n];
            var rng = new System.Random(7);
            void Cricket(float freq, float gain, float start)
            {
                float t0 = start;
                while (t0 < length - 0.3f)
                {
                    for (int p = 0; p < 3; p++)
                    {
                        int s0 = (int)((t0 + p * 0.045f) * rate);
                        int len = (int)(0.028f * rate);
                        for (int k = 0; k < len && s0 + k < n; k++)
                        {
                            float env = Mathf.Sin(Mathf.PI * k / len);
                            data[s0 + k] += Mathf.Sin(2f * Mathf.PI * freq * (s0 + k) / rate) * env * gain;
                        }
                    }
                    t0 += 0.55f + (float)rng.NextDouble() * 0.5f;
                }
            }
            Cricket(4300f, 0.16f, 0.1f);
            Cricket(4900f, 0.10f, 0.37f);
            cricketClip = AudioClip.Create("Jangkrik", n, 1, rate, false);
            cricketClip.SetData(data, 0);
            return cricketClip;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.6f, 1f, 0.6f, 0.35f);
            Gizmos.DrawWireCube(area.center, area.size);
            DesignGizmos.Label(new Vector3(area.xMin + 0.5f, area.yMax - 0.5f, 0f), "Kehidupan: " + jenis, new Color(0.6f, 1f, 0.6f));
        }
    }
}
