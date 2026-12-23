using Rein.Level;
using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Kabut kejaran Bab 2: mulai naik pelan-pelan saat Gema mulai mengejar, makin pekat menjelang tepi lereng,
    /// dan segumpal kabut tebal ikut menyeret di belakang Gema. Tetap ada sampai bab 2 selesai, lalu memudar.
    /// Anak <see cref="ambient"/> = gumpalan diam di sepanjang lereng; anak <see cref="trailing"/> = gumpalan yang
    /// mengikuti Gema.
    /// </summary>
    public class ChaseFog : MonoBehaviour
    {
        [SerializeField] private GemaChaser gema;
        [SerializeField] private Transform ambient;
        [SerializeField] private Transform trailing;
        [SerializeField] private string startFlag = "b2_kejar";
        [SerializeField] private string endFlag = "bab2_selesai";
        [Tooltip("Rentang x pengejaran: kabut menebal dari awal ke akhir rentang ini.")]
        [SerializeField] private Vector2 spanX = new(240f, 400f);
        [SerializeField, Range(0f, 1f)] private float startDensity = 0.35f;
        [SerializeField, Range(0f, 1f)] private float endDensity = 0.85f;
        [Tooltip("Kecepatan kabut menebal/menipis (per detik).")]
        [SerializeField] private float fadeSpeed = 0.35f;
        [SerializeField] private float drift = 0.8f;

        private SpriteRenderer[] ambientRenderers, trailRenderers;
        private float[] ambientBase, trailBase;
        private Vector3[] ambientHome, trailOffset;
        private float level;
        private Transform player;

        private void Awake()
        {
            if (gema == null) gema = FindAnyObjectByType<GemaChaser>(FindObjectsInactive.Include);
            var pc = FindAnyObjectByType<Rein.Player.PlayerController>();
            if (pc != null) player = pc.transform;
            Collect(ambient, out ambientRenderers, out ambientBase, out ambientHome);
            Collect(trailing, out trailRenderers, out trailBase, out trailOffset);
            if (trailing != null)
                for (int i = 0; i < trailOffset.Length; i++) trailOffset[i] -= trailing.position;
            Apply(0f, 0f);
        }

        private static void Collect(Transform root, out SpriteRenderer[] r, out float[] a, out Vector3[] p)
        {
            r = root != null ? root.GetComponentsInChildren<SpriteRenderer>(true) : new SpriteRenderer[0];
            a = new float[r.Length];
            p = new Vector3[r.Length];
            for (int i = 0; i < r.Length; i++) { a[i] = r[i].color.a; p[i] = r[i].transform.position; }
        }

        private void Update()
        {
            bool on = StoryManager.HasFlag(startFlag) && !StoryManager.HasFlag(endFlag) &&
                      player != null && player.position.x >= spanX.x - 2f && player.position.x <= spanX.y + 2f;
            float progress = player != null ? Mathf.InverseLerp(spanX.x, spanX.y, player.position.x) : 0f;
            float target = on ? Mathf.Lerp(startDensity, endDensity, progress) : 0f;
            level = Mathf.MoveTowards(level, target, Time.unscaledDeltaTime * fadeSpeed);
            float trail = gema != null && gema.Chasing ? level : Mathf.MoveTowards(TrailLevel, 0f, Time.unscaledDeltaTime * fadeSpeed);
            Apply(level, trail);
        }

        private float TrailLevel => trailRenderers.Length > 0 && trailBase[0] > 0f ? trailRenderers[0].color.a / trailBase[0] : 0f;

        private void Apply(float k, float trail)
        {
            float t = Time.unscaledTime;
            for (int i = 0; i < ambientRenderers.Length; i++)
            {
                SpriteRenderer sr = ambientRenderers[i];
                Color c = sr.color; c.a = ambientBase[i] * k; sr.color = c;
                sr.transform.position = ambientHome[i] + new Vector3(Mathf.Sin(t * 0.22f + i * 1.7f) * drift, Mathf.Sin(t * 0.17f + i) * drift * 0.3f, 0f);
            }
            Vector3 anchor = gema != null && gema.Chasing ? gema.transform.position : (trailing != null ? trailing.position : Vector3.zero);
            if (trailing != null && gema != null && gema.Chasing)
                trailing.position = Vector3.Lerp(trailing.position, anchor, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 3f));
            for (int i = 0; i < trailRenderers.Length; i++)
            {
                SpriteRenderer sr = trailRenderers[i];
                Color c = sr.color; c.a = trailBase[i] * trail; sr.color = c;
                if (trailing != null)
                    sr.transform.position = trailing.position + trailOffset[i] + new Vector3(Mathf.Sin(t * 0.5f + i) * 0.4f, Mathf.Sin(t * 0.4f + i * 2f) * 0.3f, 0f);
            }
        }
    }
}
