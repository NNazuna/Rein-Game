using Rein.Level;
using Rein.Player;
using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Area pemicu cerita sekali-pakai. Memutar cutscene dari <see cref="StoryContent"/> bila
    /// id-nya terdaftar sebagai cutscene, atau adegan dialog (beat) biasa.
    /// Adegan yang sudah selesai dicatat di <see cref="StoryManager"/>, jadi tidak diputar ulang
    /// setelah "Lanjutkan". Menjadi sumber sinyal aktif (bisa membuka <see cref="Door"/>) setelah
    /// selesai, atau lebih awal saat naskah memicu peristiwa <see cref="activateOnEvent"/>.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class StoryTrigger : MonoBehaviour, IPlayerContact, ISwitchSource
    {
        [SerializeField] private string beatId = "";
        [SerializeField] private bool requireGround = true;
        [Tooltip("Opsional: aktif (mis. membuka pintu) saat peristiwa ini terjadi di tengah adegan.")]
        [SerializeField] private string activateOnEvent = "";
        [Tooltip("Area pemicu dipanjangkan setinggi room saat bermain, supaya tidak bisa terlewat dengan dilompati.")]
        [SerializeField] private bool fullRoomHeight = true;

        private bool fired;
        private bool activatedByEvent;
        // Area sudah tersentuh (mis. saat melompat) tetapi adegan menunggu Rein menapak.
        private bool pending;
        private Room room;
        private PlayerController player;

        public bool Done { get; private set; }
        public bool IsActive => Done || activatedByEvent;
        /// <summary>Id adegan yang dipicu (dibaca pemeriksa otomatis).</summary>
        public string BeatId => beatId;
        private string DoneFlag => "done:" + beatId;

        private void Awake()
        {
            var col = GetComponent<Collider2D>();
            col.isTrigger = true;
            if (fullRoomHeight && col is BoxCollider2D box) Room.StretchToRoomHeight(box);
            room = Room.At(col.bounds.center);
            player = FindAnyObjectByType<PlayerController>();
        }

        private void Start()
        {
            if (StoryManager.HasFlag(DoneFlag)) fired = Done = true;
        }

        private void OnEnable()
        {
            StoryUI.StoryEvent += OnStoryEvent;
            if (player != null) player.Died += OnPlayerDied;
        }

        private void OnDisable()
        {
            StoryUI.StoryEvent -= OnStoryEvent;
            if (player != null) player.Died -= OnPlayerDied;
        }

        private void OnPlayerDied() => pending = false;

        private void FixedUpdate()
        {
            if (pending && !fired) TryFire(player);
        }

        private void OnStoryEvent(string name)
        {
            if (!string.IsNullOrEmpty(activateOnEvent) && name == activateOnEvent) activatedByEvent = true;
        }

        public void OnPlayerContact(PlayerController p)
        {
            if (fired || p.IsDead) return;
            pending = true;
            TryFire(p);
        }

        private void TryFire(PlayerController p)
        {
            if (fired || p == null || p.IsDead || CutscenePlayer.Playing || StoryUI.IsOpen || Rein.Core.GameFlow.MenuOpen ||
                (requireGround && !p.OnGround) || (room != null && Room.Current != room)) return;
            fired = true;
            pending = false;

            Step[] cutscene = StoryContent.Cutscene(beatId);
            if (cutscene != null && CutscenePlayer.Instance != null)
                CutscenePlayer.Instance.Play(beatId, cutscene, Finish);
            else if (StoryUI.Instance != null && StoryContent.Beat(beatId) != null)
                StoryUI.Instance.PlayBeat(beatId, StoryContent.Beat(beatId), Finish);
            else
            {
                Debug.LogWarning($"StoryTrigger: adegan \"{beatId}\" tidak ada di naskah JSON.");
                Finish();
            }
        }

        private void OnDrawGizmos() =>
            Rein.Core.DesignGizmos.Box(this, new Color(0.4f, 1f, 0.5f), "Adegan: " + beatId);

        private void Finish()
        {
            Done = true;
            StoryManager.SetFlag(DoneFlag);
        }
    }
}
