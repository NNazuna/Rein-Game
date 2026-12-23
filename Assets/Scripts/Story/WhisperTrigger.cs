using Rein.Level;
using Rein.Player;
using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Pemicu bisikan sekali-pakai: teks singkat yang muncul tanpa menjeda permainan,
    /// agar cerita tersampaikan sedikit demi sedikit sambil bermain.
    /// </summary>
    public class WhisperTrigger : MonoBehaviour, IPlayerContact
    {
        private enum When { OnEnter, OnDeathInRoom }

        [SerializeField] private string whisperId = "";
        [SerializeField] private When when = When.OnEnter;
        [Tooltip("Opsional: teks muncul di atas titik ini (mis. dekat duri), bukan di atas kepala Rein.")]
        [SerializeField] private Transform anchor;
        [SerializeField] private PlayerController player;

        private Room room;
        private bool fired;

        private void Awake()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            room = GetComponentInParent<Room>();
            var col = GetComponent<Collider2D>();
            if (col != null) col.isTrigger = true;
            // Setinggi room: bisikan tidak terlewat walau area pemicunya dilompati.
            if (when == When.OnEnter && col is BoxCollider2D box) Room.StretchToRoomHeight(box);
        }

        private void OnEnable() => player.Died += OnDied;
        private void OnDisable() => player.Died -= OnDied;

        public void OnPlayerContact(PlayerController p)
        {
            if (when == When.OnEnter && !p.IsDead) Fire();
        }

        private void OnDied()
        {
            if (when == When.OnDeathInRoom && (room == null || Room.Current == room)) Fire();
        }

        private void OnDrawGizmos() =>
            Rein.Core.DesignGizmos.Box(this, new Color(0.8f, 0.6f, 1f), "Bisikan: " + whisperId);

        private void Fire()
        {
            if (fired || StoryUI.Instance == null || Rein.Core.GameFlow.MenuOpen) return;
            fired = true;
            StoryUI.Instance.Whisper(StoryContent.Whisper(whisperId), anchor);
        }
    }
}
