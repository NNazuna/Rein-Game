using Rein.Player;
using UnityEngine;

namespace Rein.Core
{
    /// <summary>
    /// Partikel piksel ringan (pool SpriteRenderer): debu, ledakan dash/mati, kilau, serpihan.
    /// Kode lain cukup memanggil <see cref="Burst"/>.
    /// </summary>
    public class GameFx : MonoBehaviour
    {
        public static readonly Color Gold = new Color32(0xFF, 0xE0, 0x8A, 0xFF);
        public static readonly Color Dust = new Color32(0xC9, 0xC6, 0xD8, 0xFF);
        public static readonly Color Hair = new Color32(0xC9, 0x9A, 0xF3, 0xFF); // rambut Rein (ungu)
        public static readonly Color AnchorTeal = new Color32(0x7F, 0xE0, 0xD0, 0xFF);

        [SerializeField] private PlayerController player;
        [SerializeField] private Sprite pixel;
        [SerializeField] private int maxParticles = 320;
        [SerializeField] private int sortingOrder = 12;

        [Header("Kepulan debu (animasi sprite)")]
        [SerializeField] private Sprite[] landPuff;
        [SerializeField] private Sprite[] jumpPuff;
        [SerializeField] private Sprite[] dashPuff;
        [SerializeField] private float puffFps = 20f;
        [SerializeField] private Color puffColor = new Color(0.86f, 0.84f, 0.93f, 0.8f);

        private struct Puff
        {
            public SpriteRenderer sr;
            public Sprite[] frames;
            public float time;
        }

        private Puff[] puffs;
        private int nextPuff;

        private struct Particle
        {
            public Transform t;
            public SpriteRenderer sr;
            public Vector2 velocity;
            public float life, maxLife, gravity, size;
            public Color color;
        }

        private static GameFx instance;
        private Particle[] particles;
        private int next;

        public static void Burst(Vector2 pos, Color color, int count, float speed, float life = 0.5f, float size = 0.2f,
            float gravity = 0f, float directionDeg = 90f, float spreadDeg = 360f)
        {
            if (instance != null) instance.Emit(pos, color, count, speed, life, size, gravity, directionDeg, spreadDeg);
        }

        private void Awake()
        {
            instance = this;
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            particles = new Particle[maxParticles];
            for (int i = 0; i < maxParticles; i++)
            {
                var go = new GameObject("Fx");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = pixel;
                sr.sortingOrder = sortingOrder;
                sr.enabled = false;
                particles[i].t = go.transform;
                particles[i].sr = sr;
            }
            puffs = new Puff[8];
            for (int i = 0; i < puffs.Length; i++)
            {
                var go = new GameObject("Puff");
                go.transform.SetParent(transform, false);
                puffs[i].sr = go.AddComponent<SpriteRenderer>();
                puffs[i].sr.sortingOrder = sortingOrder - 1;
                puffs[i].sr.enabled = false;
            }
        }

        private void PlayPuff(Sprite[] frames, Vector2 pos, bool flip)
        {
            if (puffs == null || frames == null || frames.Length == 0) return;
            ref Puff p = ref puffs[nextPuff];
            nextPuff = (nextPuff + 1) % puffs.Length;
            p.frames = frames;
            p.time = 0f;
            p.sr.transform.position = pos;
            p.sr.flipX = flip;
            p.sr.sprite = frames[0];
            p.sr.color = puffColor;
            p.sr.enabled = true;
        }

        private void Emit(Vector2 pos, Color color, int count, float speed, float life, float size,
            float gravity = 0f, float dirDeg = 90f, float spreadDeg = 360f)
        {
            if (particles == null) return; // mis. setelah skrip dimuat ulang saat Play di editor
            for (int i = 0; i < count; i++)
            {
                ref Particle p = ref particles[next];
                next = (next + 1) % particles.Length;
                float angle = (dirDeg + Random.Range(-spreadDeg, spreadDeg) * 0.5f) * Mathf.Deg2Rad;
                float s = speed * Random.Range(0.5f, 1f);
                p.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * s;
                p.maxLife = p.life = life * Random.Range(0.7f, 1.1f);
                p.gravity = gravity;
                p.size = size * Random.Range(0.7f, 1.2f);
                p.color = color;
                p.t.position = pos;
                p.sr.enabled = true;
            }
        }

        private float stepTimer;

        /// <summary>Debu kecil di kaki saat Rein berlari di tanah, supaya langkah terasa berbobot.</summary>
        private void RunDust(float dt)
        {
            if (player == null || player.IsDead || !player.OnGround || Mathf.Abs(player.Speed.x) < 120f) { stepTimer = 0.1f; return; }
            stepTimer -= dt;
            if (stepTimer > 0f) return;
            stepTimer = 0.22f;
            float back = player.Speed.x > 0f ? 160f : 20f;
            Emit(Feet, Dust, 2, 1.6f, 0.25f, 0.14f, -0.5f, back, 30f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt > 0f) RunDust(dt);
            if (dt <= 0f || particles == null) return;
            for (int i = 0; i < particles.Length; i++)
            {
                ref Particle p = ref particles[i];
                if (p.life <= 0f) continue;
                p.life -= dt;
                if (p.life <= 0f) { p.sr.enabled = false; continue; }
                p.velocity.y -= p.gravity * dt;
                p.velocity *= 1f - 2f * dt;
                p.t.position += (Vector3)(p.velocity * dt);
                float k = p.life / p.maxLife;
                p.t.localScale = Vector3.one * (p.size * (0.4f + 0.6f * k) * 16f / Mathf.Max(1f, pixel != null ? pixel.rect.width : 1f));
                Color c = p.color;
                c.a = k;
                p.sr.color = c;
            }
            for (int i = 0; puffs != null && i < puffs.Length; i++)
            {
                ref Puff p = ref puffs[i];
                if (!p.sr.enabled) continue;
                p.time += dt;
                int f = (int)(p.time * puffFps);
                if (f >= p.frames.Length) p.sr.enabled = false;
                else p.sr.sprite = p.frames[f];
            }
        }

        // ---------------- umpan balik gerak Rein ----------------

        private void OnEnable()
        {
            if (player == null) return;
            player.Jumped += OnJumped;
            player.WallJumped += OnWallJumped;
            player.Landed += OnLanded;
            player.Dashed += OnDashed;
            player.Died += OnDied;
            player.Respawned += OnRespawned;
            player.AnchorPlaced += OnPlaced;
            player.AnchorArrived += OnArrived;
            player.AnchorBroken += OnBroken;
        }

        private void OnDisable()
        {
            if (player == null) return;
            player.Jumped -= OnJumped;
            player.WallJumped -= OnWallJumped;
            player.Landed -= OnLanded;
            player.Dashed -= OnDashed;
            player.Died -= OnDied;
            player.Respawned -= OnRespawned;
            player.AnchorPlaced -= OnPlaced;
            player.AnchorArrived -= OnArrived;
            player.AnchorBroken -= OnBroken;
        }

        private Vector2 Feet => player.transform.position;

        private void OnJumped()
        {
            Emit(Feet, Dust, 6, 3f, 0.3f, 0.18f, -1f, 90f, 160f);
            PlayPuff(jumpPuff, Feet, player.Facing < 0);
        }
        private void OnWallJumped() => Emit(Feet + Vector2.up * 0.5f, Dust, 6, 3f, 0.3f, 0.18f, -1f, player.Facing > 0 ? 0f : 180f, 120f);

        private void OnLanded(float fallSpeed)
        {
            if (fallSpeed < 150f) return;
            int n = fallSpeed > 350f ? 10 : 6;
            Emit(Feet, Dust, n / 2, 3.5f, 0.3f, 0.18f, -1f, 10f, 30f);
            Emit(Feet, Dust, n / 2, 3.5f, 0.3f, 0.18f, -1f, 170f, 30f);
            PlayPuff(landPuff, Feet, false);
            if (fallSpeed > 350f) CameraShake(0.1f, 0.07f, Vector2.down);
        }

        private void OnDashed(Vector2 dir)
        {
            float back = Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg;
            Emit(player.BodyCenter, Hair, 10, 5f, 0.35f, 0.2f, 0f, back, 70f);
            if (player.OnGround && Mathf.Abs(dir.x) > 0.1f) PlayPuff(dashPuff, Feet, dir.x < 0f);
            CameraShake(0.08f, 0.06f, dir);
        }

        private void OnDied()
        {
            Emit(player.BodyCenter, Hair, 28, 9f, 0.7f, 0.28f);
            Emit(player.BodyCenter, Color.white, 10, 6f, 0.4f, 0.2f);
            CameraShake(0.3f, 0.25f, Vector2.zero);
            StartCoroutine(HitStop(0.08f));
        }

        /// <summary>Jeda sangat singkat saat Rein jatuh: benturan terasa, lalu permainan lanjut.</summary>
        private static System.Collections.IEnumerator HitStop(float seconds)
        {
            // Lewat GameFlow.SlowMotion, karena GameFlow menyetel Time.timeScale setiap bingkai.
            if (!Mathf.Approximately(GameFlow.SlowMotion, 1f)) yield break;
            GameFlow.SlowMotion = 0.05f;
            yield return new WaitForSecondsRealtime(seconds);
            if (Mathf.Approximately(GameFlow.SlowMotion, 0.05f)) GameFlow.SlowMotion = 1f;
        }

        private void OnRespawned() => Emit(player.BodyCenter, Hair, 14, 4f, 0.4f, 0.18f);
        private void OnPlaced(Vector2 at) => Emit(at + Vector2.up * 0.5f, AnchorTeal, 8, 3f, 0.4f, 0.16f);
        private void OnArrived() => Emit(player.BodyCenter, AnchorTeal, 12, 4.5f, 0.35f, 0.18f);
        private void OnBroken() => Emit(player.AnchorPosition + Vector2.up * 0.5f, Dust, 8, 3f, 0.4f, 0.16f, 3f);

        public static void CameraShake(float duration, float magnitude, Vector2 dir)
        {
            var cam = FindAnyObjectByType<CameraSystem.CameraFollow2D>();
            if (cam != null) cam.Shake(duration, magnitude, dir);
        }
    }
}
