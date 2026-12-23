using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Kabut yang menebal mengikuti tingkat panik (<see cref="PanicOverlay.Intensity"/>) dan
    /// bergeser pelan. Kabut tipis saat tenang, tebal saat panik, menipis lagi setiap siklus napas.
    /// </summary>
    public class FogLayer : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer[] renderers;
        [Tooltip("Kepekatan kabut saat tenang dan saat panik penuh (dikalikan alfa asli sprite).")]
        [SerializeField, Range(0f, 1f)] private float calmAlpha = 0.35f;
        [SerializeField, Range(0f, 1f)] private float panicAlpha = 1f;
        [SerializeField] private float drift = 0.6f;

        private float[] baseAlpha;
        private Vector3[] home;

        private void Awake()
        {
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<SpriteRenderer>();
            baseAlpha = new float[renderers.Length];
            home = new Vector3[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                baseAlpha[i] = renderers[i].color.a;
                home[i] = renderers[i].transform.position;
            }
        }

        private void Update()
        {
            float k = Mathf.Lerp(calmAlpha, panicAlpha, PanicOverlay.Intensity);
            float t = Time.unscaledTime;
            for (int i = 0; i < renderers.Length; i++)
            {
                Color c = renderers[i].color;
                c.a = baseAlpha[i] * k;
                renderers[i].color = c;
                renderers[i].transform.position = home[i] + new Vector3(Mathf.Sin(t * 0.25f + i * 1.7f) * drift, Mathf.Sin(t * 0.18f + i) * drift * 0.3f, 0f);
            }
        }
    }
}
