using Rein.Player;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Batu Napas: blok yang padat dan hilang berirama, seperti tarikan dan hembusan napas.
    /// Berkedip sebelum hilang (<see cref="warnTime"/>) dan menyala samar sebelum muncul, supaya pemain bisa
    /// membaca iramanya. Blok tidak akan muncul di dalam tubuh Rein (menunggu Rein keluar dulu).
    /// Dua blok dengan <see cref="phase"/> berbeda setengah siklus = bergantian (pola "kiri-kanan").
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class TimedBlock : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private SpriteRenderer render;
        [Tooltip("Lama padat (detik).")]
        [SerializeField] private float onTime = 2f;
        [Tooltip("Lama hilang (detik).")]
        [SerializeField] private float offTime = 2f;
        [Tooltip("Geser siklus (detik). Setengah siklus = kebalikan blok lain.")]
        [SerializeField] private float phase;
        [SerializeField] private float warnTime = 0.6f;
        [SerializeField, Range(0f, 1f)] private float goneAlpha = 0.15f;

        private BoxCollider2D col;
        private float clock;
        private Color baseColor;

        public bool Solid { get; private set; }
        private float Cycle => onTime + offTime;
        /// <summary>Waktu di dalam siklus (0 = baru muncul).</summary>
        private float T => Mathf.Repeat(clock + phase, Cycle);

        public void Configure(float on, float off, float phaseOffset)
        {
            onTime = on; offTime = off; phase = phaseOffset;
        }

        /// <summary>Mulai ulang siklus (dipakai bot uji agar waktu bisa diulang persis).</summary>
        public void ResetCycle()
        {
            clock = 0f;
            Apply(T < onTime);
        }

        private void Awake()
        {
            col = GetComponent<BoxCollider2D>();
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (render == null) render = GetComponentInChildren<SpriteRenderer>();
            if (render != null) baseColor = render.color;
            Apply(T < onTime);
        }

        private void FixedUpdate()
        {
            clock += Time.fixedDeltaTime;
            bool want = T < onTime;
            if (want == Solid) return;
            if (want && player != null && Rect().Overlaps(player.HitboxRect)) return; // tunggu Rein keluar
            Apply(want);
        }

        private void Apply(bool solid)
        {
            Solid = solid;
            if (col != null) col.enabled = solid;
        }

        private Rect Rect()
        {
            Vector2 size = Vector2.Scale(col.size, transform.lossyScale);
            Vector2 c = (Vector2)transform.TransformPoint(col.offset);
            return new Rect(c - size * 0.5f, size);
        }

        private void Update()
        {
            if (render == null) return;
            float t = T;
            Color c = baseColor;
            if (Solid)
            {
                float left = onTime - t;
                if (left < warnTime) c.a *= Mathf.Repeat(left * 10f, 1f) < 0.5f ? 0.45f : 1f;
            }
            else
            {
                float untilOn = Cycle - t;
                c.a *= untilOn < warnTime ? Mathf.Lerp(0.55f, goneAlpha, untilOn / warnTime) : goneAlpha;
            }
            render.color = c;
        }

        private void OnDrawGizmos()
        {
            var b = GetComponent<BoxCollider2D>();
            if (b == null) return;
            Gizmos.color = new Color(0.5f, 0.9f, 1f, 0.6f);
            Gizmos.DrawWireCube(b.bounds.center, b.bounds.size);
        }
    }
}
