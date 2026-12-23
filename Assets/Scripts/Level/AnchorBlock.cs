using Rein.Player;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Blok yang padat atau tembus tergantung jangkar Rein.
    ///   - Blok Tampak (hijau, solidWhileAnchored = true) : padat hanya selama jangkar tertanam.
    ///   - Blok Lenyap (jingga, solidWhileAnchored = false): hilang selama jangkar tertanam.
    /// Saat Rein ditarik ke jangkar, jangkar sudah "terpakai", jadi blok hijau ikut lenyap
    /// dan blok jingga padat selama tarikan. Seperti <see cref="Door"/>, blok tidak menjadi
    /// padat selama tubuh Rein berada di dalamnya.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class AnchorBlock : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private SpriteRenderer render;
        [SerializeField] private bool solidWhileAnchored = true;
        [SerializeField, Range(0f, 1f)] private float goneAlpha = 0.18f;
        [Tooltip("Gambar saat tembus (garis putus-putus). Bila diisi, blok tembus memakai gambar ini, bukan sekadar transparan.")]
        [SerializeField] private Sprite ghostSprite;
        [SerializeField, Range(0f, 1f)] private float ghostAlpha = 0.75f;

        private BoxCollider2D col;
        private Color baseColor;
        private Sprite solidSprite;

        public bool IsSolid { get; private set; } = true;

        private void Awake()
        {
            col = GetComponent<BoxCollider2D>();
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (render != null)
            {
                baseColor = render.color;
                solidSprite = render.sprite;
            }
            IsSolid = WantSolid();
            col.enabled = IsSolid;
        }

        private bool WantSolid() => player.HasAnchor == solidWhileAnchored;

        private void FixedUpdate()
        {
            bool wantSolid = WantSolid();
            if (wantSolid == IsSolid) return;
            if (wantSolid && PlayerInside()) return; // tunggu sampai Rein keluar
            IsSolid = wantSolid;
            col.enabled = IsSolid;
        }

        private void Update()
        {
            if (render == null) return;
            Color c = baseColor;
            if (ghostSprite != null)
            {
                render.sprite = IsSolid ? solidSprite : ghostSprite;
                if (!IsSolid) c.a *= ghostAlpha;
            }
            else if (!IsSolid) c.a *= goneAlpha;
            render.color = c;
        }

        private bool PlayerInside()
        {
            Bounds b = col.bounds;
            return new Rect(b.min, b.size).Overlaps(player.HitboxRect);
        }
    }
}
