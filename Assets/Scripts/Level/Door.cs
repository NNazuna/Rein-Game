using Rein.Core;
using Rein.Player;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Pintu padat yang terbuka selama sumber sinyalnya aktif
    /// (<see cref="PressurePlate"/>, <see cref="MemoryFragment"/>, <see cref="RecallRing"/>, atau komponen lain yang
    /// mengimplementasikan <see cref="ISwitchSource"/>).
    /// Pintu tidak akan menutup selama player berada di dalamnya.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class Door : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private SpriteRenderer render;
        [Tooltip("Komponen yang mengimplementasikan ISwitchSource.")]
        [SerializeField] private MonoBehaviour[] sources;
        [Tooltip("true: semua sumber harus aktif. false: cukup salah satu.")]
        [SerializeField] private bool requireAll = true;
        [SerializeField, Range(0f, 1f)] private float openAlpha = 0.15f;

        private BoxCollider2D col;
        private Color baseColor;

        public bool IsOpen { get; private set; }

        private void Awake()
        {
            col = GetComponent<BoxCollider2D>();
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (render != null) baseColor = render.color;
        }

        private void FixedUpdate()
        {
            bool wantOpen = SourcesActive();
            if (wantOpen == IsOpen) return;

            if (!wantOpen && PlayerInside()) return; // tunggu sampai player keluar dari pintu

            IsOpen = wantOpen;
            col.enabled = !IsOpen;
            if (Time.timeSinceLevelLoad < 0.5f) return; // pintu yang terbuka karena simpanan: tanpa efek
            GameAudio.Play("door", 0.6f, IsOpen ? 1f : 0.8f);
            if (IsOpen) GameFx.Burst(transform.position, new Color(0.79f, 0.65f, 0.91f), 8, 2f, 0.5f, 0.16f);
        }

        private void Update()
        {
            if (render == null) return;
            Color c = baseColor;
            if (IsOpen) c.a *= openAlpha;
            render.color = c;
        }

        private bool SourcesActive()
        {
            if (sources == null || sources.Length == 0) return false;
            foreach (MonoBehaviour mb in sources)
            {
                bool active = mb is ISwitchSource s && s.IsActive;
                if (requireAll && !active) return false;
                if (!requireAll && active) return true;
            }
            return requireAll;
        }

        private bool PlayerInside()
        {
            Bounds b = col.bounds;
            return new Rect(b.min, b.size).Overlaps(player.HitboxRect);
        }
    }
}
