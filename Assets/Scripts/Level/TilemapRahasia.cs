using Rein.Core;
using Rein.Player;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Rein.Level
{
    /// <summary>
    /// Dinding rahasia dari petak tilemap (seperti di Celeste): tampak sama persis dengan dinding candi di sekitarnya,
    /// tidak padat, dan memudar saat Rein masuk ke baliknya. Dipakai untuk ruang rahasia yang menyimpan kenangan
    /// (easter egg cerita). Butuh trigger collider seluas area yang disembunyikan; tilemap-nya digambar di atas Rein.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class TilemapRahasia : MonoBehaviour, IPlayerContact
    {
        [SerializeField] private Tilemap cover;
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
            if (cover == null) return;
            Color c = cover.color;
            c.a = Mathf.MoveTowards(c.a, Revealed ? revealedAlpha : 1f, fadeSpeed * Time.deltaTime);
            cover.color = c;
        }
    }
}
