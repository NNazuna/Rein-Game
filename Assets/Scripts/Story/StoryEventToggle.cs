using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Mengaktifkan/mematikan collider &amp; sprite saat peristiwa cerita terjadi
    /// (mis. kabut yang menutup jalan pulang selama panik: "panic_start" / "panic_end").
    /// </summary>
    public class StoryEventToggle : MonoBehaviour
    {
        [SerializeField] private string onEvent = "panic_start";
        [SerializeField] private string offEvent = "panic_end";
        [SerializeField] private bool startOn;
        [SerializeField] private float fadeSpeed = 3f;

        private Collider2D[] colliders;
        private SpriteRenderer[] renderers;
        private float[] baseAlpha;
        private float visible;
        private bool on;

        private void Awake()
        {
            colliders = GetComponentsInChildren<Collider2D>();
            renderers = GetComponentsInChildren<SpriteRenderer>();
            baseAlpha = new float[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) baseAlpha[i] = renderers[i].color.a;
            Set(startOn);
            visible = on ? 1f : 0f;
            Apply();
        }

        private void OnEnable() => StoryUI.StoryEvent += OnStoryEvent;
        private void OnDisable() => StoryUI.StoryEvent -= OnStoryEvent;

        private void OnStoryEvent(string name)
        {
            if (name == onEvent) Set(true);
            else if (name == offEvent) Set(false);
        }

        private void Set(bool value)
        {
            on = value;
            foreach (Collider2D c in colliders) c.enabled = value;
        }

        private void Update()
        {
            visible = Mathf.MoveTowards(visible, on ? 1f : 0f, Time.unscaledDeltaTime * fadeSpeed);
            Apply();
        }

        private void Apply()
        {
            float flicker = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 7f);
            for (int i = 0; i < renderers.Length; i++)
            {
                Color c = renderers[i].color;
                c.a = baseAlpha[i] * visible * flicker;
                renderers[i].color = c;
            }
        }
    }
}
