using Rein.Core;
using Rein.Player;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Blok retak: padat, tetapi hancur permanen saat Rein menabraknya sambil dash
    /// atau menembusnya saat ditarik jangkar. Dipakai untuk jalan rahasia dan jalan pintas.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class CrackedBlock : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private SpriteRenderer render;
        [SerializeField] private bool breakByDash = true;
        [SerializeField] private bool breakByRecall = true;
        [Tooltip("Jarak (px) dari hitbox Rein yang sudah dianggap menabrak, agar blok pecah sebelum tarikan terhenti.")]
        [SerializeField] private float reachPx = 8f;

        private BoxCollider2D col;
        private float brokenTime = -1f;

        public bool Broken => brokenTime >= 0f;

        private void Awake()
        {
            col = GetComponent<BoxCollider2D>();
            if (player == null) player = FindAnyObjectByType<PlayerController>();
        }

        private void FixedUpdate()
        {
            if (Broken || player == null) return;
            bool smashing = (breakByDash && player.State == PlayerController.PlayerState.Dash) ||
                            (breakByRecall && player.State == PlayerController.PlayerState.Recall);
            if (!smashing) return;

            float reach = reachPx / 16f;
            Rect hit = player.HitboxRect;
            hit.xMin -= reach; hit.xMax += reach; hit.yMin -= reach; hit.yMax += reach;
            Bounds b = col.bounds;
            if (new Rect(b.min, b.size).Overlaps(hit)) Break();
        }

        private void Break()
        {
            brokenTime = Time.time;
            col.enabled = false;
            GameAudio.Play("crack");
            GameFx.Burst(col.bounds.center, new Color(0.61f, 0.56f, 0.66f), 16, 6f, 0.7f, 0.28f, 16f);
            GameFx.CameraShake(0.15f, 0.12f, Vector2.zero);
        }

        private void Update()
        {
            if (!Broken || render == null) return;
            float t = (Time.time - brokenTime) / 0.35f;
            Color c = render.color;
            c.a = Mathf.Clamp01(1f - t);
            render.color = c;
            render.transform.localScale = Vector3.one * (1f + t * 0.3f);
            if (t >= 1f) render.enabled = false;
        }
    }
}
