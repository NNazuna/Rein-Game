using Rein.Core;
using Rein.Player;
using Rein.Story;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Rein.Level
{
    /// <summary>
    /// Ujung lorong Candi Tua. Selama Rein masih di dalam candi (atau adegan keluar candi berjalan), lorong candi
    /// menutupi dunia luar dan di ujungnya tampak cahaya bulan. Saat Rein berjalan ke ujung lorong, layar perlahan memutih
    /// kebiruan (silau cahaya bulan, tidak seterang matahari). Event cerita "silau_on" memutihkan penuh, "silau_off"
    /// memudarkannya lagi sehingga dunia luar terlihat.
    /// Gambar cahaya: Resources/Efek/Cahaya_Celah (Aseprite, sumber di Docs/Aset/Sumber_Aseprite/Efek).
    /// </summary>
    public class CahayaCelah : MonoBehaviour
    {
        [Tooltip("Room tempat lorong terlihat (bagian dalam candi).")]
        [SerializeField] private Room ruangDalam;
        [Tooltip("Lapisan petak lorong candi yang menutupi dunia luar.")]
        [SerializeField] private TilemapRenderer lorong;
        [SerializeField] private Vector2 ukuranCahaya = new(8f, 6f);
        [SerializeField] private int urutan = 6;
        [Tooltip("Rentang x tempat layar mulai dan selesai memutih saat Rein berjalan di lorong.")]
        [SerializeField] private Vector2 rentangSilau = new(239f, 242.8f);
        [SerializeField] private float silauJalanMaks = 0.55f;

        private static readonly Color WarnaBulan = new(0.86f, 0.9f, 1f);

        private SpriteRenderer sr;
        private PlayerController player;
        private float tampil, silauEvent, silauTarget;

        private void Awake()
        {
            sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = AsetGambar.Satu("Efek/Cahaya_Celah", 4f, new Vector2(0f, 0.5f));
            sr.sortingOrder = urutan + 1;
            if (sr.sprite != null)
            {
                Vector2 asli = sr.sprite.bounds.size;
                transform.localScale = new Vector3(ukuranCahaya.x / asli.x, ukuranCahaya.y / asli.y, 1f);
            }
            if (lorong != null) lorong.sortingOrder = urutan;
            player = FindAnyObjectByType<PlayerController>();
        }

        private void OnEnable() => StoryUI.StoryEvent += OnStoryEvent;
        private void OnDisable() => StoryUI.StoryEvent -= OnStoryEvent;

        private void OnStoryEvent(string nama)
        {
            if (nama == "silau_on") silauTarget = 0.92f;
            else if (nama == "silau_off") silauTarget = 0f;
        }

        private void LateUpdate()
        {
            // Cahaya celah hanya tampil selama Rein masih di dalam candi: di luar candi tidak ada dinding dan atap
            // yang memotongnya, sehingga ia akan terlihat sebagai pilar putih besar.
            bool diDalam = ruangDalam == null || Room.Current == ruangDalam &&
                           (player == null || player.transform.position.x < rentangSilau.x + 1f);
            tampil = Mathf.MoveTowards(tampil, diDalam ? 1f : 0f, Time.deltaTime * (diDalam ? 3f : 8f));
            sr.color = new Color(WarnaBulan.r, WarnaBulan.g, WarnaBulan.b, tampil);
            sr.enabled = tampil > 0.001f;
            if (lorong != null) lorong.enabled = diDalam;

            float kecepatan = silauTarget > silauEvent ? 0.7f : 0.8f;
            silauEvent = Mathf.MoveTowards(silauEvent, silauTarget, Time.deltaTime * kecepatan);
        }

        private float SilauJalan()
        {
            if (player == null || !CutscenePlayer.Playing || Room.Current != ruangDalam && player.transform.position.x > rentangSilau.y + 4f) return 0f;
            return Mathf.InverseLerp(rentangSilau.x, rentangSilau.y, player.transform.position.x) * silauJalanMaks;
        }

        private void OnGUI()
        {
            float a = Mathf.Max(silauEvent, SilauJalan());
            if (a <= 0.001f || Event.current.type != EventType.Repaint) return;
            GUI.depth = 50;
            Color lama = GUI.color;
            GUI.color = new Color(WarnaBulan.r, WarnaBulan.g, WarnaBulan.b, a);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = lama;
        }
    }
}
