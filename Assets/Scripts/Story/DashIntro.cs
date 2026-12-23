using Rein.Core;
using Rein.Player;
using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Pengenalan dash ala Celeste. Sampai momen ini dash belum bisa dipakai. Saat Rein melompat dari
    /// jembatan papan yang runtuh (masuk <see cref="zone"/> di udara), waktu nyaris berhenti, ingatan pesan
    /// Mbah Sum muncul ("jangan berhenti di tengah... melesat aja"), dan petunjuk tombol dash tampil.
    /// Begitu pemain menekan dash, waktu kembali normal dan Rein melesat ke seberang.
    /// Makna: dash = melangkah maju walau takut (lawan dari berhenti/menghindar di tengah jalan).
    /// Tidak mengubah controller selain flag <see cref="PlayerController.DashLocked"/>.
    /// </summary>
    public class DashIntro : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private string learnedFlag = "dash_dibuka";
        [Tooltip("Cadangan bila objek ini tidak punya BoxCollider2D. Cara yang disarankan: atur area lewat " +
                 "BoxCollider2D di objek ini (tarik kotak biru di Scene view).")]
        [SerializeField] private Rect zone = new(-21.5f, 4f, 6.5f, 6f);
        [Tooltip("Bila Rein sudah melewati x ini tanpa momen (mis. lompat room), dash tetap dibuka.")]
        [SerializeField] private float safetyX = -12f;
        [SerializeField, Range(0.005f, 0.2f)] private float slowMotion = 0.03f;
        [Header("Naskah (id bisikan di JSON)")]
        [SerializeField] private string memoryWhisperId = "b1_ingat_mbah";
        [SerializeField] private string afterWhisperId = "b1_bisa";

        private PlayerInputHandler input;
        private bool learned, waiting, justLearned;

        private BoxCollider2D area;

        /// <summary>Area waktu berhenti: dari BoxCollider2D (bisa diatur di Scene view) atau dari <see cref="zone"/>.</summary>
        private Rect Zone
        {
            get
            {
                if (area == null) return zone;
                Vector2 c = transform.TransformPoint(area.offset);
                Vector2 s = Vector2.Scale(area.size, transform.lossyScale);
                return new Rect(c - s * 0.5f, s);
            }
        }

        private void Awake()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            input = player.GetComponent<PlayerInputHandler>();
            area = GetComponent<BoxCollider2D>();
            if (area != null) area.isTrigger = true;
        }

        private void OnEnable() => player.Dashed += OnDashed;
        private void OnDisable()
        {
            player.Dashed -= OnDashed;
            if (waiting) GameFlow.SlowMotion = 1f;
        }

        private void Start()
        {
            // Simpanan lama / sudah lewat Bab 1: dash langsung tersedia.
            if (StoryManager.HasFlag(learnedFlag) || StoryManager.Chapter >= 2) Learn(false);
            else player.DashLocked = true;
        }

        /// <summary>Desa Sauh dan ruang kenangan: Rein belum bisa melesat, walau simpanan sudah membuka dash.</summary>
        private static bool DiLuarCandi()
        {
            var r = Rein.Level.Room.Current;
            if (r == null || string.IsNullOrEmpty(r.Title)) return false;
            return r.Title.StartsWith("Prolog") || r.Title.StartsWith("Kenangan") || r.Title.StartsWith("Epilog");
        }

        private void Update()
        {
            if (!waiting)
            {
                bool kunci = DiLuarCandi() || !learned;
                if (player.DashLocked != kunci) player.DashLocked = kunci;
            }
            if (learned && !waiting) return;
            Vector2 p = player.transform.position;

            if (waiting)
            {
                if (input != null && input.DashBuffered) Release();
                return;
            }
            // Cadangan "sudah lewat" hanya berlaku saat Rein benar-benar berjalan di dalam candi atau sesudahnya. Ruang
            // kenangan (kilas balik ruang ujian di x ±846) berada jauh di kanan safetyX, jadi tanpa syarat ini dash sudah
            // terbuka sejak adegan pembuka, sebelum Rein melewati papan rapuh.
            if (CutscenePlayer.Playing || DiLuarCandi()) return;
            if (p.x > safetyX) { Learn(true); return; }
            if (player.IsDead || player.OnGround || GameFlow.MenuOpen || StoryUI.IsOpen || CutscenePlayer.Playing) return;
            if (!Zone.Contains(p)) return;

            waiting = true;
            player.DashLocked = false;
            GameFlow.SlowMotion = slowMotion;
            GameAudio.Play("starTouch"); // denting lembut tanda kemampuan baru (sentuh_bintang.ogg, sudah dipakai di gim)
            DialogueLine memory = First(memoryWhisperId);
            StoryUI.Instance?.ShowActionPrompt("X", "Melesat  →", memory?.Speaker ?? "", memory?.Text ?? "");
        }

        private void Release()
        {
            waiting = false;
            GameFlow.SlowMotion = 1f;
            StoryUI.Instance?.HideActionPrompt();
            Learn(true);
        }

        private void Learn(bool announce)
        {
            learned = true;
            player.DashLocked = false;
            StoryManager.SetFlag(learnedFlag);
            justLearned = announce;
        }

        private void OnDashed(Vector2 dir)
        {
            // Controller bisa memakai tombol dash lebih dulu daripada Update di sini: lepas gerak lambat
            // tepat saat dash dimulai, supaya dash berjalan dengan kecepatan normal.
            if (waiting) Release();
            if (!justLearned) return;
            justLearned = false;
            if (StoryUI.Instance == null) return;
            StoryUI.Instance.Whisper(StoryContent.Whisper(afterWhisperId));
            StoryUI.Instance.Toast("Tekan X + arah", "Kemampuan baru: Melesat", "Terisi lagi saat menyentuh tanah");
        }

        private static DialogueLine First(string whisperId)
        {
            DialogueLine[] lines = StoryContent.Whisper(whisperId);
            return lines != null && lines.Length > 0 ? lines[0] : null;
        }

        private void OnDrawGizmos()
        {
            if (GetComponent<BoxCollider2D>() != null)
            {
                Rein.Core.DesignGizmos.Box(this, new Color(0.5f, 0.9f, 1f), "Zona dash: waktu melambat");
                return;
            }
            Gizmos.color = new Color(0.5f, 0.9f, 1f, 0.5f);
            Gizmos.DrawWireCube(zone.center, zone.size);
            Rein.Core.DesignGizmos.Label(zone.center, "Zona dash: waktu melambat", new Color(0.5f, 0.9f, 1f));
        }
    }
}
