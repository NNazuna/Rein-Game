using Rein.CameraSystem;
using Rein.Player;
using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Efek serangan panik yang diatur oleh satu nilai intensitas 0–1:
    /// vinyet gelap + detak jantung (digambar oleh <see cref="StoryUI"/>), getaran kamera kecil,
    /// dan tubuh Rein yang terasa berat (pengali gerak menurun sampai 45%).
    /// Naskah mengaturnya lewat langkah "panic" (nilai 0–1); <see cref="BreathingMiniGame"/>
    /// menurunkannya setiap siklus napas berhasil.
    /// </summary>
    public class PanicOverlay : MonoBehaviour
    {
        [Tooltip("Pengali gerak Rein saat panik penuh (1 = normal).")]
        [SerializeField, Range(0.2f, 1f)] private float heaviestMove = 0.45f;
        [Tooltip("Kekuatan getar kamera saat panik penuh.")]
        [SerializeField] private float shakeMagnitude = 0.035f;
        [Tooltip("Kecepatan perubahan intensitas per detik.")]
        [SerializeField] private float changeSpeed = 0.6f;

        public static PanicOverlay Instance { get; private set; }
        /// <summary>Intensitas panik saat ini (0–1).</summary>
        public static float Intensity => Instance != null ? Instance.intensity : 0f;

        private float intensity;
        private float target;
        private float shakeTimer;
        private bool applied;
        private PlayerController player;
        private CameraFollow2D cam;

        private void Awake()
        {
            Instance = this;
            player = FindAnyObjectByType<PlayerController>();
            cam = FindAnyObjectByType<CameraFollow2D>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Atur tingkat panik yang dituju (0–1); berubah perlahan.</summary>
        public void SetTarget(float value) => target = Mathf.Clamp01(value);

        /// <summary>Langsung ke tingkat tertentu (tanpa transisi).</summary>
        public void SetImmediate(float value) => intensity = target = Mathf.Clamp01(value);

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            intensity = Mathf.MoveTowards(intensity, target, changeSpeed * dt);

            if (StoryUI.Instance != null) StoryUI.Instance.PanicLevel = intensity;

            if (player != null)
            {
                if (intensity > 0.001f)
                {
                    player.MoveMultiplier = Mathf.Lerp(1f, heaviestMove, intensity);
                    applied = true;
                }
                else if (applied)
                {
                    player.MoveMultiplier = 1f;
                    applied = false;
                }
            }

            if (intensity > 0.05f && cam != null)
            {
                shakeTimer -= dt;
                if (shakeTimer <= 0f)
                {
                    shakeTimer = Mathf.Lerp(0.9f, 0.35f, intensity);
                    cam.Shake(0.12f, shakeMagnitude * intensity);
                }
            }
        }
    }
}
