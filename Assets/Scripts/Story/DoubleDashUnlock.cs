using Rein.Player;
using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Dash kedua: terbuka setelah Rein berdamai dengan Gema (flag <see cref="flag"/>, dipasang naskah
    /// lewat "flag:dash_kedua"). Dash kedua di udara meninggalkan afterimage berwarna terang (Gema),
    /// tanda bahwa kecemasan yang dipahami kini membantu, bukan menghalangi.
    /// Tidak mengubah controller: hanya mengatur jumlah dash maksimum dan warna afterimage.
    /// </summary>
    public class DoubleDashUnlock : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private string flag = "dash_kedua";
        [Tooltip("Flag saat pasak hilang (dipakai mengikat Gema lalu tebing runtuh): jangkar tidak bisa dipakai lagi.")]
        [SerializeField] private string anchorLostFlag = "pasak_hilang";
        [SerializeField] private Color gemaAfterimage = new(0.86f, 0.78f, 1f, 0.75f);

        private PlayerVisuals visuals;
        private Color normalAfterimage;
        private bool unlocked;

        private void Awake()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            visuals = player.GetComponentInChildren<PlayerVisuals>();
            if (visuals != null) normalAfterimage = visuals.AfterimageColor;
        }

        private void OnEnable()
        {
            StoryUI.StoryEvent += OnStoryEvent;
            player.Dashed += OnDashed;
        }

        private void OnDisable()
        {
            StoryUI.StoryEvent -= OnStoryEvent;
            player.Dashed -= OnDashed;
        }

        private void Start()
        {
            if (StoryManager.HasFlag(flag)) Unlock();
            if (StoryManager.HasFlag(anchorLostFlag)) player.AnchorLocked = true;
        }

        private void OnStoryEvent(string name)
        {
            if (name == "flag:" + flag) Unlock();
            else if (name == "flag:" + anchorLostFlag) player.AnchorLocked = true;
        }

        private void Unlock()
        {
            if (unlocked) return;
            unlocked = true;
            player.SetMaxDashes(2);
        }

        private void OnDashed(Vector2 dir)
        {
            if (visuals == null) return;
            // Dash yang menghabiskan jatah terakhir dari dua = dash kedua (dibantu Gema).
            bool second = unlocked && player.Dashes == 0;
            visuals.AfterimageColor = second ? gemaAfterimage : normalAfterimage;
        }
    }
}
