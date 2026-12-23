using Rein.Core;
using Rein.Player;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Platform runtuh: bergetar saat diinjak/dipanjat, lenyap, lalu muncul kembali.
    /// Jangkar yang ditanam di atasnya tetap tergantung di udara setelah platform lenyap.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class CrumbleBlock : MonoBehaviour
    {
        private enum Phase { Idle, Shaking, Gone }

        [SerializeField] private PlayerController player;
        [SerializeField] private SpriteRenderer render;
        [SerializeField] private float shakeTime = 0.4f;
        [SerializeField] private float respawnTime = 2f;
        [SerializeField] private float shakeAmount = 1f / 16f;
        [SerializeField, Range(0f, 1f)] private float goneAlpha = 0.15f;

        private BoxCollider2D col;
        private Phase phase;
        private float timer;
        private Vector3 renderHome;
        private Color baseColor;

        private void Awake()
        {
            col = GetComponent<BoxCollider2D>();
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (render != null)
            {
                renderHome = render.transform.localPosition;
                baseColor = render.color;
            }
        }

        private void FixedUpdate()
        {
            switch (phase)
            {
                case Phase.Idle:
                    if (player.IsTouching(col))
                    {
                        phase = Phase.Shaking;
                        timer = shakeTime;
                        GameAudio.Play("crumble", 0.7f);
                        GameFx.Burst((Vector2)transform.position + Vector2.down * 0.4f, GameFx.Dust, 4, 1.5f, 0.4f, 0.14f, 3f);
                    }
                    break;

                case Phase.Shaking:
                    timer -= Time.fixedDeltaTime;
                    if (timer <= 0f)
                    {
                        phase = Phase.Gone;
                        timer = respawnTime;
                        col.enabled = false;
                        GameFx.Burst(transform.position, new Color(0.62f, 0.59f, 0.6f), 8, 2f, 0.6f, 0.2f, 12f);
                    }
                    break;

                case Phase.Gone:
                    timer -= Time.fixedDeltaTime;
                    // Jangan muncul kembali di dalam tubuh player.
                    if (timer <= 0f && !BlockRect().Overlaps(player.HitboxRect))
                    {
                        phase = Phase.Idle;
                        col.enabled = true;
                    }
                    break;
            }
        }

        private void Update()
        {
            if (render == null) return;

            Vector3 offset = Vector3.zero;
            if (phase == Phase.Shaking)
                offset = new Vector3(Random.Range(-1, 2), Random.Range(-1, 2), 0f) * shakeAmount;
            render.transform.localPosition = renderHome + offset;

            Color c = baseColor;
            if (phase == Phase.Gone) c.a *= goneAlpha;
            render.color = c;
        }

        private Rect BlockRect()
        {
            Bounds b = col.bounds;
            return new Rect(b.min, b.size);
        }
    }
}
