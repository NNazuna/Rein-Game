using Rein.Core;
using Rein.Player;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Dinding rahasia (seperti di Celeste): tampak seperti dinding biasa, tetapi bisa ditembus.
    /// Saat Rein masuk, dinding memudar dan memperlihatkan ruang di baliknya, lalu tetap terbuka.
    /// Gambar dinding digambar di atas Rein supaya ruang rahasia benar-benar tersembunyi.
    /// Butuh trigger collider seukuran area yang disembunyikan.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class SecretWall : MonoBehaviour, IPlayerContact
    {
        [SerializeField] private SpriteRenderer render;
        [SerializeField, Range(0f, 1f)] private float revealedAlpha = 0.2f;
        [SerializeField] private float fadeSpeed = 3f;

        public bool Revealed { get; private set; }

        private void Awake() => GetComponent<BoxCollider2D>().isTrigger = true;

        public void OnPlayerContact(PlayerController player)
        {
            if (Revealed) return;
            Revealed = true;
            GameAudio.Play("secret");
            GameFx.Burst(player.BodyCenter, GameFx.Gold, 10, 3f, 0.8f, 0.16f, -1f);
        }

        private void Update()
        {
            if (render == null) return;
            Color c = render.color;
            c.a = Mathf.MoveTowards(c.a, Revealed ? revealedAlpha : 1f, fadeSpeed * Time.deltaTime);
            render.color = c;
        }
    }
}
