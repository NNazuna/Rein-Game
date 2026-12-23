using Rein.Core;
using Rein.Player;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Cincin tarikan: menyala (dan tetap menyala) saat Rein melewatinya SAMBIL ditarik
    /// ke jangkar. Melompat atau jatuh melewatinya tidak berpengaruh.
    /// Bisa dipakai sebagai sumber sinyal <see cref="Door"/>. Butuh trigger collider.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class RecallRing : MonoBehaviour, IPlayerContact, ISwitchSource
    {
        [SerializeField] private SpriteRenderer render;
        [SerializeField] private Color idleColor = new Color32(0x9A, 0x8C, 0x5A, 0xFF);
        [SerializeField] private Color litColor = new Color32(0xFF, 0xE0, 0x8A, 0xFF);
        [SerializeField] private float spinSpeed = 40f;

        public bool IsActive { get; private set; }

        private void Awake() => GetComponent<Collider2D>().isTrigger = true;

        public void OnPlayerContact(PlayerController player)
        {
            if (IsActive || player.State != PlayerController.PlayerState.Recall) return;
            IsActive = true;
            GameAudio.Play("ring");
            GameFx.Burst(transform.position, GameFx.Gold, 14, 5f, 0.5f, 0.2f);
        }

        private void Update()
        {
            if (render == null) return;
            render.color = IsActive ? litColor : idleColor;
            float speed = IsActive ? spinSpeed * 4f : spinSpeed;
            render.transform.Rotate(0f, 0f, speed * Time.deltaTime);
            float pulse = IsActive ? 1f + Mathf.Sin(Time.time * 6f) * 0.06f : 1f;
            render.transform.localScale = Vector3.one * pulse;
        }
    }
}
