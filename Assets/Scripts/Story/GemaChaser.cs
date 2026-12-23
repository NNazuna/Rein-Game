using System.Collections.Generic;
using Rein.Core;
using Rein.Level;
using Rein.Player;
using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Gema yang mengejar (seperti Badeline di Celeste): merekam jejak Rein setiap langkah fisika
    /// (posisi, arah hadap, skala, sprite), lalu memutarnya ulang dengan jeda. Menyentuh Gema =
    /// mati dan respawn lewat sistem yang sudah ada; setelah respawn jejak direkam ulang dan Gema
    /// muncul lagi dari titik awal setelah jeda.
    ///
    /// Aktif hanya bila flag <see cref="activeFlag"/> sudah ada, <see cref="endFlag"/> belum ada,
    /// dan Rein berada di salah satu <see cref="rooms"/>. Saat <see cref="endFlag"/> dipasang
    /// (mis. lewat naskah "flag:..."), Gema berhenti dan berdiri di <see cref="cornerPoint"/>,
    /// lalu bisa digerakkan/dipudarkan sebagai aktor cutscene.
    ///
    /// Dalam cerita: pikiran cemas yang terus membuntuti (pikiran otomatis negatif).
    /// </summary>
    public class GemaChaser : MonoBehaviour
    {
        // Daftar yang aktif, dibaca GameFlow agar kartu Kemampuan baru tidak muncul di tengah adegan ini.
        private static readonly System.Collections.Generic.List<GemaChaser> aktif = new();
        public static bool SedangMengejar { get { foreach (var x in aktif) if (x != null && x.isActiveAndEnabled && (x.Chasing)) return true; return false; } }
        private struct Frame
        {
            public Vector2 Pos;
            public Vector3 Scale;
            public Sprite Body, Hair;
            public bool Visible;
        }

        private enum Mode { Idle, Chasing, Standing }

        [SerializeField] private PlayerController player;
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private SpriteRenderer hair;
        [SerializeField] private Room[] rooms;
        [SerializeField] private string activeFlag = "b2_kejar";
        [SerializeField] private string endFlag = "b2_kejar_selesai";
        [Tooltip("Jeda (detik) antara gerakan Rein dan gerakan Gema di room pertama.")]
        [SerializeField] private float delay = 1.2f;
        [Tooltip("Jeda di room kejaran terakhir: Gema makin dekat di tiap room (jeda mengecil bertahap).")]
        [SerializeField] private float delayEnd = 0.7f;
        [Tooltip("Getar kamera saat Gema tepat di belakang Rein.")]
        [SerializeField] private float closeShake = 0.035f;
        [SerializeField] private Color vignetteColor = new(0.22f, 0.08f, 0.32f, 1f);
        [Tooltip("Tempat Gema muncul pertama kali (adegan pembuka); Gema berjalan dari sini ke jejak Rein.")]
        [SerializeField] private Transform introPoint;
        [Tooltip("Tempat Gema berdiri saat pengejaran berakhir (adegan Rein terpojok).")]
        [SerializeField] private Transform cornerPoint;
        [Tooltip("Hitbox Gema diperkecil sebanyak ini (piksel) di tiap sisi, supaya tidak terasa curang.")]
        [SerializeField] private float hitShrinkPx = 3f;
        [Tooltip("Gema baru bisa menangkap setelah terlihat selama ini (detik).")]
        [SerializeField] private float graceTime = 0.3f;
        [SerializeField] private Color trailColor = new(0.55f, 0.4f, 0.8f, 1f);

        private readonly Queue<Frame> buffer = new();
        private Mode mode;
        private bool seedFromIntro;
        private float visibleTime;
        private float trailTimer;
        private float alpha;
        private float fadeTarget;
        private Transform playerVisual;
        private SpriteRenderer playerBody, playerHair;
        private Color bodyColor, hairColor;

        public bool Chasing => mode == Mode.Chasing;

        private Rein.CameraSystem.CameraFollow2D cam;
        private float shakeCooldown;
        private float closeness;
        [Tooltip("Vinyet kejaran (Art/Efek/Vinyet_Kejaran): putih di tepi, bening di tengah. Diwarnai Vignette Color.")]
        [SerializeField] private Texture2D vignette;

        /// <summary>Jeda untuk room kejaran saat ini: makin jauh pengejaran, makin dekat Gema.</summary>
        private int DelayFrames
        {
            get
            {
                int index = rooms != null ? System.Array.IndexOf(rooms, Room.Current) : -1;
                float t = rooms != null && rooms.Length > 1 && index >= 0 ? index / (rooms.Length - 1f) : 0f;
                return Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(delay, delayEnd, t) / Time.fixedDeltaTime));
            }
        }

        private void Awake()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            var visuals = player.GetComponentInChildren<PlayerVisuals>();
            playerVisual = visuals != null ? visuals.transform : player.transform;
            foreach (SpriteRenderer sr in playerVisual.GetComponentsInChildren<SpriteRenderer>())
            {
                if (sr.name == "Body") playerBody = sr;
                else if (sr.name == "Hair") playerHair = sr;
            }
            bodyColor = body.color;
            hairColor = hair != null ? hair.color : Color.white;
            if (introPoint != null) transform.position = introPoint.position;
            SetAlpha(0f);
            cam = FindAnyObjectByType<Rein.CameraSystem.CameraFollow2D>();
        }

        /// <summary>Vinyet ungu di tepi layar yang menebal saat Gema mendekat.</summary>
        private void OnGUI()
        {
            if (mode != Mode.Chasing || Event.current.type != EventType.Repaint || vignette == null) return;
            float a = 0.18f + 0.5f * closeness;
            GUI.color = new Color(vignetteColor.r, vignetteColor.g, vignetteColor.b, a);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), vignette);
            GUI.color = Color.white;
        }

        private void OnEnable()
        {
            if (!aktif.Contains(this)) aktif.Add(this);
            player.Died += OnPlayerDied;
            StoryUI.StoryEvent += OnStoryEvent;
            if (body != null && !StoryUI.SosokGema.Contains(body)) StoryUI.SosokGema.Add(body);
        }

        private void OnDisable()
        {
            aktif.Remove(this);
            player.Died -= OnPlayerDied;
            StoryUI.StoryEvent -= OnStoryEvent;
            StoryUI.SosokGema.Remove(body);
        }

        private void Start()
        {
            if (StoryManager.HasFlag(endFlag)) mode = Mode.Standing;
        }

        private void OnStoryEvent(string name)
        {
            // Adegan pembuka memasang flag aktif: Gema berangkat dari titik kemunculannya.
            if (name == "flag:" + activeFlag) seedFromIntro = true;
            else if (name == "flag:" + endFlag) Stand();
            else if (name == "gema_kejar_show") { FacePlayer(); fadeTarget = 1f; }
            else if (name == "gema_kejar_hide") fadeTarget = 0f;
        }

        private void Update()
        {
            // Di luar pengejaran, Gema muncul/menghilang perlahan (waktu tanpa skala: tetap jalan saat dialog).
            if (mode == Mode.Chasing) return;
            if (!Mathf.Approximately(alpha, fadeTarget))
                SetAlpha(Mathf.MoveTowards(alpha, fadeTarget, Time.unscaledDeltaTime / 0.9f));
        }

        private void FacePlayer()
        {
            float dir = player.transform.position.x >= transform.position.x ? 1f : -1f;
            transform.localScale = new Vector3(dir, 1f, 1f);
        }

        private void OnPlayerDied()
        {
            if (mode != Mode.Chasing) return;
            buffer.Clear();
            SetAlpha(0f);
            fadeTarget = 0f;
            visibleTime = 0f;
            closeness = 0f;
            mode = Mode.Idle;
        }

        private bool InChaseRoom()
        {
            Room current = Room.Current;
            if (current == null) return false;
            foreach (Room r in rooms) if (r == current) return true;
            return false;
        }

        private void FixedUpdate()
        {
            // Jeda bersama cerita: saat dialog, catatan, atau adegan berjalan, Rein diam, jadi Gema juga diam.
            if (mode == Mode.Standing || GameFlow.StoryActive) return;
            bool shouldChase = StoryManager.HasFlag(activeFlag) && !StoryManager.HasFlag(endFlag) && InChaseRoom();
            if (!shouldChase)
            {
                if (mode == Mode.Chasing) { buffer.Clear(); SetAlpha(0f); fadeTarget = 0f; mode = Mode.Idle; }
                return;
            }
            if (player.IsDead) return;
            if (mode == Mode.Idle) Begin();

            buffer.Enqueue(Capture(true));
            // Jeda mengecil di room berikutnya: Gema "melompat" maju beberapa langkah.
            int target = DelayFrames;
            while (buffer.Count > target + 1) buffer.Dequeue();
            Frame f = buffer.Dequeue();
            Apply(f);

            float dt = Time.fixedDeltaTime;
            if (!f.Visible) { visibleTime = 0f; closeness = Mathf.MoveTowards(closeness, 0f, dt); return; }
            visibleTime += dt;

            float dist = Vector2.Distance(f.Pos, player.transform.position);
            closeness = Mathf.MoveTowards(closeness, Mathf.Clamp01(1f - dist / 6f), dt * 2f);
            shakeCooldown -= dt;
            if (dist < 1.6f && shakeCooldown <= 0f && cam != null)
            {
                cam.Shake(0.15f, closeShake);
                shakeCooldown = 0.45f;
            }

            trailTimer -= dt;
            if (trailTimer <= 0f)
            {
                trailTimer = 0.07f;
                GameFx.Burst(f.Pos + Vector2.up * 0.6f, trailColor, 1, 0.6f, 0.45f, 0.14f);
            }

            if (visibleTime >= graceTime && Touches(f.Pos)) player.Die();
        }

        /// <summary>Mulai merekam. Jejak awal: berjalan dari titik kemunculan, atau tersembunyi selama jeda.</summary>
        private void Begin()
        {
            buffer.Clear();
            int n = DelayFrames;
            Frame now = Capture(true);
            if (seedFromIntro && introPoint != null)
            {
                Vector2 from = introPoint.position;
                for (int i = 0; i < n; i++)
                {
                    Frame f = now;
                    f.Pos = Vector2.Lerp(from, now.Pos, (i + 1f) / n);
                    f.Scale = new Vector3(Mathf.Abs(now.Scale.x) * (now.Pos.x >= from.x ? 1f : -1f), now.Scale.y, 1f);
                    buffer.Enqueue(f);
                }
            }
            else
            {
                Frame hidden = now;
                hidden.Visible = false;
                for (int i = 0; i < n; i++) buffer.Enqueue(hidden);
            }
            seedFromIntro = false;
            visibleTime = 0f;
            mode = Mode.Chasing;
        }

        private Frame Capture(bool visible) => new()
        {
            Pos = player.transform.position,
            Scale = playerVisual.localScale,
            Body = playerBody != null ? playerBody.sprite : body.sprite,
            Hair = playerHair != null ? playerHair.sprite : (hair != null ? hair.sprite : null),
            Visible = visible,
        };

        private void Apply(Frame f)
        {
            transform.position = f.Pos;
            transform.localScale = f.Scale;
            if (f.Body != null) body.sprite = f.Body;
            if (hair != null && f.Hair != null) hair.sprite = f.Hair;
            // Berkedip halus agar terasa seperti bayangan, bukan tubuh padat.
            float flicker = 0.85f + 0.15f * Mathf.Sin(Time.time * 11f);
            SetAlpha(f.Visible ? flicker : 0f);
        }

        private void SetAlpha(float a)
        {
            alpha = a;
            Color c = bodyColor; c.a *= a; body.color = c;
            if (hair != null) { Color h = hairColor; h.a *= a; hair.color = h; }
        }

        private bool Touches(Vector2 gemaFeet)
        {
            Vector2 size = player.NormalHitboxSize;
            float shrink = hitShrinkPx / player.PixelsPerUnit;
            var gema = new Rect(gemaFeet.x - size.x * 0.5f + shrink, gemaFeet.y + shrink, size.x - shrink * 2f, size.y - shrink * 2f);
            return gema.Overlaps(player.HitboxRect);
        }

        /// <summary>Pengejaran berakhir: Gema berhenti, berdiri di titik akhir menghadap Rein, dan tetap terlihat.</summary>
        private void Stand()
        {
            mode = Mode.Standing;
            buffer.Clear();
            if (cornerPoint != null) transform.position = cornerPoint.position;
            FacePlayer();
            SetAlpha(1f);
            fadeTarget = 1f;
        }
    }
}
