using Rein.Core;
using Rein.Player;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Titik akhir permainan (bendera di puncak). Saat disentuh, tampilkan layar tamat.
    /// Butuh trigger collider.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class FinishTrigger : MonoBehaviour, IPlayerContact
    {
        [SerializeField] private SpriteRenderer render;
        [Tooltip("Jeda sebelum layar tamat muncul, agar efeknya sempat terlihat.")]
        [SerializeField] private float delay = 0.8f;

        private float reachedTime = -1f;
        private float sparkleTimer;

        private void Awake() => GetComponent<Collider2D>().isTrigger = true;

        public void OnPlayerContact(PlayerController player)
        {
            if (reachedTime >= 0f || player.IsDead) return;
            reachedTime = Time.unscaledTime;
            GameAudio.Play("starGet");
            GameFx.Burst(transform.position + Vector3.up, GameFx.Gold, 30, 7f, 1f, 0.24f, 2f);
        }

        private void Update()
        {
            // Kilau emas sesekali di ujung bendera, supaya tujuan akhir mudah dikenali.
            sparkleTimer -= Time.deltaTime;
            if (render != null && sparkleTimer <= 0f)
            {
                sparkleTimer = 0.35f;
                Vector2 tip = (Vector2)render.transform.position + new Vector2(0.4f, 1.6f) + Random.insideUnitCircle * 0.5f;
                GameFx.Burst(tip, GameFx.Gold, 1, 0.6f, 0.7f, 0.14f, -0.5f);
            }
            if (reachedTime >= 0f && Time.unscaledTime - reachedTime >= delay && GameFlow.Instance != null && !GameFlow.MenuOpen)
            {
                GameFlow.Instance.ShowEnding();
                enabled = false;
            }
        }
    }
}
