using Rein.Core;
using Rein.Level;
using Rein.Player;
using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Tutorial bertahap di satu room (teks dari JSON, bagian "tutorials"). Panel di atas layar menunjukkan
    /// satu langkah: tombol, aksi, dan penjelasan. Langkah dicentang saat pemain benar-benar melakukannya
    /// (dipantau lewat event controller), lalu berlanjut ke langkah berikutnya. Tidak menjeda permainan.
    ///
    /// Opsional: <see cref="unlockFlag"/> mengunci jangkar sampai flag itu dipasang naskah (mis. setelah
    /// adegan Rein mengeluarkan pasak), supaya pasak diperkenalkan lewat cerita seperti dash.
    /// </summary>
    public class TutorialSteps : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [Tooltip("Id tutorial di JSON.")]
        [SerializeField] private string tutorialId = "";
        [Tooltip("Room tempat tutorial berlaku. Kosong = room induk.")]
        [SerializeField] private Room room;
        [Tooltip("Tutorial baru mulai setelah flag ini ada (mis. done:b1_pasak). Kosong = langsung.")]
        [SerializeField] private string startAfterFlag = "";
        [Tooltip("Bila diisi: jangkar dikunci sampai flag ini dipasang (lewat event naskah flag:...).")]
        [SerializeField] private string unlockFlag = "";

        private Tutorial data;
        private int index;
        private float doneAt = -1f;
        private bool anchorActive;
        private float arrivedAt = -10f;
        private bool showing;
        private readonly System.Collections.Generic.HashSet<TutorialGoal> pending = new();
        private string DoneFlag => "tut:" + tutorialId;

        private void Awake()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (room == null) room = GetComponentInParent<Room>();
        }

        private void OnEnable()
        {
            player.AnchorPlaced += OnPlaced;
            player.AnchorRecalled += OnRecalled;
            player.AnchorArrived += OnArrived;
            player.AnchorBroken += OnBroken;
            player.Jumped += OnJumped;
            player.Respawned += OnRespawned;
            StoryUI.StoryEvent += OnStoryEvent;
        }

        private void OnDisable()
        {
            player.AnchorPlaced -= OnPlaced;
            player.AnchorRecalled -= OnRecalled;
            player.AnchorArrived -= OnArrived;
            player.AnchorBroken -= OnBroken;
            player.Jumped -= OnJumped;
            player.Respawned -= OnRespawned;
            StoryUI.StoryEvent -= OnStoryEvent;
        }

        private void Start()
        {
            data = StoryContent.Tutorial(tutorialId);
            if (data == null) Debug.LogWarning($"TutorialSteps: tutorial \"{tutorialId}\" tidak ada di naskah JSON.");
            // Pasak belum diperkenalkan: kunci sampai adegannya (simpanan lama / bab >= 2 langsung terbuka).
            if (!string.IsNullOrEmpty(unlockFlag) && !StoryManager.HasFlag(unlockFlag) && StoryManager.Chapter < 2)
                player.AnchorLocked = true;
        }

        private void OnStoryEvent(string name)
        {
            if (!string.IsNullOrEmpty(unlockFlag) && name == "flag:" + unlockFlag) player.AnchorLocked = false;
        }

        private bool Active =>
            data != null && data.Steps.Length > 0 && Room.Current == room && !StoryManager.HasFlag(DoneFlag) &&
            (string.IsNullOrEmpty(startAfterFlag) || StoryManager.HasFlag(startAfterFlag));

        private void Update()
        {
            if (StoryUI.Instance == null) return;
            // Kartu pengenalan dibaca lebih dulu; panel latihan baru muncul setelah kartu ditutup.
            if (!Active || Rein.Core.GameFlow.TutorialMenungguKartu(tutorialId) || Rein.Core.GameFlow.MenuOpen)
            {
                // Keluar room / belum mulai: sembunyikan panel milik tutorial ini saja.
                if (showing) { StoryUI.Instance.HideTutorial(); showing = false; }
                return;
            }
            showing = true;

            // Centang ditahan sebentar, lalu lanjut ke langkah berikutnya. Aksi yang sudah dilakukan
            // selama centang tampil (mis. langsung menarik pasak setelah menanam) ikut dihitung.
            if (doneAt >= 0f && Time.unscaledTime - doneAt > 0.8f)
            {
                doneAt = -1f;
                index++;
                if (index >= data.Steps.Length) { Finish(); return; }
                if (pending.Contains(data.Steps[index].Goal)) { doneAt = Time.unscaledTime; GameAudio.Play("uiSelect"); }
                pending.Clear();
            }
            TutorialStep s = data.Steps[index];
            StoryUI.Instance.ShowTutorial(data.Header, s.Keys, s.Title, s.Detail, index, data.Steps.Length, doneAt >= 0f);
        }

        private void Complete(TutorialGoal goal)
        {
            if (!Active) return;
            if (doneAt >= 0f) { pending.Add(goal); return; }
            if (data.Steps[index].Goal != goal) return;
            doneAt = Time.unscaledTime;
            GameAudio.Play("uiSelect");
        }

        private void Finish()
        {
            StoryManager.SetFlag(DoneFlag);
            StoryUI.Instance.HideTutorial();
            showing = false;
            if (!string.IsNullOrEmpty(data.DoneWhisper)) StoryUI.Instance.Whisper(StoryContent.Whisper(data.DoneWhisper));
            if (!string.IsNullOrEmpty(data.DoneToastHeader)) StoryUI.Instance.Toast(data.DoneToastText ?? "", data.DoneToastHeader, "");
        }

        private void OnPlaced(Vector2 at)
        {
            // Memindahkan pasak juga berarti menancapkannya di tanah.
            if (anchorActive && player.OnGround) { Complete(TutorialGoal.MoveAnchor); Complete(TutorialGoal.PlantGround); }
            else if (player.OnGround) Complete(TutorialGoal.PlantGround);
            else Complete(TutorialGoal.PlantAir);
            anchorActive = true;
        }

        private void OnRecalled()
        {
            anchorActive = false;
            Complete(TutorialGoal.Recall);
        }

        private void OnDrawGizmos() =>
            Rein.Core.DesignGizmos.Label(transform.position + Vector3.up * 2f, "Tutorial: " + tutorialId, new Color(0.5f, 0.9f, 1f));

        private void OnArrived() => arrivedAt = Time.time;
        private void OnBroken() => anchorActive = false;
        private void OnRespawned() => anchorActive = false;

        private void OnJumped()
        {
            if (Time.time - arrivedAt < 0.7f) Complete(TutorialGoal.JumpAfterArrive);
        }
    }
}
