using Rein.Core;
using Rein.Player;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Pelat tekan. Aktif selama Rein berdiri di atasnya ATAU jangkar tertanam di atasnya.
    /// Posisikan transform di permukaan lantai (tengah-bawah pelat).
    /// </summary>
    public class PressurePlate : MonoBehaviour, ISwitchSource
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private SpriteRenderer render;
        [Tooltip("Lebar pelat dalam tile.")]
        [SerializeField] private float width = 2f;
        [SerializeField] private Color idleColor = new Color32(0x8A, 0x86, 0xA8, 0xFF);
        [SerializeField] private Color pressedColor = new Color32(0x7F, 0xE0, 0xD0, 0xFF);

        private const float VerticalTolerance = 0.2f;

        public bool IsActive { get; private set; }

        private void Awake()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
        }

        private void Update()
        {
            bool active = !player.IsDead && (AnchorOnPlate() || PlayerOnPlate());
            if (active != IsActive) GameAudio.Play("plate", 0.5f, active ? 1f : 0.8f);
            IsActive = active;

            if (render != null)
            {
                render.color = IsActive ? pressedColor : idleColor;
                render.transform.localScale = new Vector3(1f, IsActive ? 0.5f : 1f, 1f);
            }
        }

        private bool AnchorOnPlate() => player.HasAnchor && Contains(player.AnchorPosition);

        private bool PlayerOnPlate() => player.OnGround && Contains(player.transform.position);

        private bool Contains(Vector2 feet)
        {
            Vector2 p = transform.position;
            return Mathf.Abs(feet.x - p.x) <= width * 0.5f && Mathf.Abs(feet.y - p.y) <= VerticalTolerance;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.5f, 0.9f, 0.8f, 0.6f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.1f, new Vector3(width, 0.2f, 0f));
        }
    }
}
