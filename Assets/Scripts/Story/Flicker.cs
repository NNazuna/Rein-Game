using UnityEngine;

namespace Rein.Story
{
    /// <summary>Kedip lembut untuk api unggun / cahaya: skala dan kecerahan bergoyang.</summary>
    public class Flicker : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer[] renderers;
        [SerializeField] private float scaleAmount = 0.08f;
        [SerializeField] private float alphaAmount = 0.15f;
        [SerializeField] private float speed = 9f;

        private Vector3 baseScale;
        private float[] baseAlpha;
        private float seed;

        private void Awake()
        {
            baseScale = transform.localScale;
            seed = Random.value * 10f;
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<SpriteRenderer>();
            baseAlpha = new float[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) baseAlpha[i] = renderers[i].color.a;
        }

        private void Update()
        {
            float n = Mathf.PerlinNoise(Time.time * speed, seed) - 0.5f;
            transform.localScale = new Vector3(baseScale.x * (1f - n * scaleAmount), baseScale.y * (1f + n * scaleAmount * 2f), baseScale.z);
            for (int i = 0; i < renderers.Length; i++)
            {
                Color c = renderers[i].color;
                c.a = baseAlpha[i] * (1f - alphaAmount * 0.5f + n * alphaAmount);
                renderers[i].color = c;
            }
        }
    }
}
