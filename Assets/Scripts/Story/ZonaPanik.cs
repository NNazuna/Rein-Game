using System.Collections;
using Rein.Core;
using Rein.Level;
using Rein.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rein.Story
{
    /// <summary>
    /// Napas di dalam level (Bab 4). Saat Rein memasuki room ini untuk pertama kali, serangan panik datang lagi:
    /// gerak menjadi berat dan layar menggelap. Kali ini tidak ada Bagas; pemain sendiri yang harus berhenti dan memakai
    /// latihan napas pelan (tekan B atau tombol Y pada gamepad saat berdiri). Setelah napas berhasil, panik reda dan
    /// tidak kembali lagi di room ini. Ini latihan mandiri atas keterampilan yang diajarkan di Bab 3.
    /// </summary>
    public class ZonaPanik : MonoBehaviour
    {
        [Tooltip("Flag yang harus ada agar panik bisa muncul. Dikosongkan (29 Nov 2026): room ini baru dicapai sesudah kenangan\n" +
                 "ruang ujian, dan panik tetap muncul saat demo melompat bab lewat mode developer.")]
        [SerializeField] private string activeFlag = "";
        [Tooltip("Flag yang dicatat setelah pemain berhasil bernapas; panik tidak muncul lagi.")]
        [SerializeField] private string doneFlag = "napas_mandiri";
        [SerializeField, Range(0f, 1f)] private float panicLevel = 0.75f;
        [SerializeField] private int cycles = 2;

        private Room room;
        private PlayerController player;
        private PlayerInputHandler input;
        private bool panicking, breathing;

        public bool Panicking => panicking;
        /// <summary>Rein sedang panik di room ini: petunjuk tombol lain disembunyikan supaya ajakan bernapas terbaca.</summary>
        public static bool SedangPanik { get; private set; }

        private void LateUpdate() => SedangPanik = panicking && room != null && Room.Current == room;
        private void OnDisable() => SedangPanik = false;

        private void Awake()
        {
            room = GetComponentInParent<Room>();
            player = FindAnyObjectByType<PlayerController>();
            if (player != null) input = player.GetComponent<PlayerInputHandler>();
        }

        private void Update()
        {
            if (player == null || breathing) return;
            if (!string.IsNullOrEmpty(doneFlag) && StoryManager.HasFlag(doneFlag)) return;

            if (!panicking)
            {
                // Kartu "Bernapas saat panik" dibaca dulu, baru serangan panik dimulai.
                if (room != null && Room.Current == room && !CutscenePlayer.Playing && !GameFlow.MenuOpen && !player.IsDead &&
                    GameFlow.SudahKenal(CaraBermain.Demo.Napas) &&
                    (string.IsNullOrEmpty(activeFlag) || StoryManager.HasFlag(activeFlag)))
                    StartPanic();
                return;
            }

            if (CutscenePlayer.Playing || GameFlow.MenuOpen || StoryUI.IsOpen) return;
            if (player.OnGround && Mathf.Abs(player.Speed.x) < 0.1f && BreathPressed()) StartCoroutine(Breathe());
        }

        private static bool BreathPressed()
        {
            var k = Keyboard.current; var g = Gamepad.current;
            return (k != null && k[TombolPilihan.Get(TombolPilihan.Aksi.Napas)].wasPressedThisFrame) || (g != null && g.buttonNorth.wasPressedThisFrame);
        }

        private void StartPanic()
        {
            panicking = true;
            if (PanicOverlay.Instance != null) PanicOverlay.Instance.SetTarget(panicLevel);
            StoryUI.RaiseEvent("panic_start");
            if (StoryUI.Instance != null)
            {
                StoryUI.Instance.Whisper(new[]
                {
                    new DialogueLine("Rein", "Tinggi sekali... napasku mulai sesak lagi."),
                });
            }
        }

        private IEnumerator Breathe()
        {
            breathing = true;
            player.AbilitiesLocked = true;
            bool prevVirtual = input != null && input.VirtualMode;
            if (input != null) { input.VirtualMode = true; input.SetVirtual(Vector2Int.zero, false, false); }

            if (BreathingMiniGame.Instance != null) yield return BreathingMiniGame.Instance.Run(cycles);

            if (input != null) input.VirtualMode = prevVirtual;
            player.AbilitiesLocked = false;
            if (PanicOverlay.Instance != null) PanicOverlay.Instance.SetTarget(0f);
            if (!string.IsNullOrEmpty(doneFlag)) StoryManager.SetFlag(doneFlag);
            panicking = false;
            breathing = false;
            if (StoryUI.Instance != null)
                StoryUI.Instance.Whisper(new[] { new DialogueLine("Rein", "Masih takut. Tapi aku yang memilih untuk terus naik.") });
        }

        // ---------------- ajakan bernapas ----------------
        // Selama Rein panik dan belum bernapas, ajakan tetap tampil (tidak hilang seperti toast): lingkaran napas berdenyut
        // dengan tombol di atas kepala Rein, dan pita di bawah layar yang menjelaskan langkahnya. Bila Rein masih bergerak,
        // pita meminta berhenti dulu, karena napas hanya bisa dimulai saat berdiri diam.
        private GUIStyle ajakStyle;

        private void OnGUI()
        {
            GUI.depth = -4;
            if (!panicking || breathing || player == null || Camera.main == null) return;
            if (Event.current.type != EventType.Repaint || CutscenePlayer.Playing || GameFlow.MenuOpen || StoryUI.IsOpen) return;
            ReinFont.Apply();
            if (ajakStyle == null)
            {
                ajakStyle = ReinFont.Fix(new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, padding = new RectOffset() });
            }
            float s = Mathf.Max(1f, Screen.height / 270f);   // 1 piksel gim di layar
            float t = Time.unscaledTime;
            bool pad = Gamepad.current != null && GameFlow.UsingGamepad;
            string tombol = pad ? "Y" : TombolPilihan.Label(TombolPilihan.Aksi.Napas);   // ikut menu "Atur tombol"
            bool diam = player.OnGround && Mathf.Abs(player.Speed.x) < 0.1f;

            // 1. Di atas kepala Rein: lingkaran napas yang mengembang-mengempis pelan (irama 4 detik) dan tuts tombol.
            Vector3 sp = Camera.main.WorldToScreenPoint((Vector3)(player.BodyCenter + Vector2.up * 2.6f));
            float cx = sp.x, cy = Screen.height - sp.y;
            float napas = 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f / 4f);
            float r = Mathf.Lerp(7f, 12f, napas) * s;
            Color teal = new Color(0.5f, 0.88f, 0.82f);
            // Lingkaran napas, tuts, dan pita memakai gambar Aseprite: Resources/Napas/Napas_Cincin (lembar 19 ukuran),
            // Resources/UI/Tombol, dan Resources/UI/Bingkai_Toska.
            cincinTex ??= AsetGambar.Tekstur("Napas/Napas_Cincin");
            tombolTex ??= AsetGambar.Tekstur("UI/Tombol");
            pitaTex ??= AsetGambar.Tekstur("UI/Bingkai_Toska");
            Cincin(cx, cy, r / s, s, new Color(teal.r, teal.g, teal.b, 0.9f));
            Cincin(cx, cy, r / s + 2f, s, new Color(teal.r, teal.g, teal.b, 0.35f));
            float k = 9f * s;
            AsetGambar.Bingkai9(new Rect(cx - k * 0.5f - s, cy - k * 0.5f - s, k + 2 * s, k + 2 * s), tombolTex, 3, s,
                diam ? new Color(1f, 0.86f, 0.45f) : new Color(0.85f, 0.88f, 0.95f));
            ajakStyle.fontSize = ReinFont.Px(7f * s);
            ajakStyle.normal.textColor = new Color(0.1f, 0.1f, 0.14f);
            GUI.Label(new Rect(cx - k, cy - k, k * 2, k * 2), tombol, ajakStyle);

            // 2. Pita di bawah layar: apa yang terjadi dan apa yang harus dilakukan.
            string judul = "Rein cemas. Napasnya pendek dan tubuhnya berat.";
            string ajak = diam ? $"Tekan {tombol} untuk bernapas pelan seperti yang diajarkan Bagas"
                               : "Berhenti dulu. Berdiri diam supaya bisa bernapas";
            float denyut = 0.75f + 0.25f * Mathf.Sin(t * 4f);
            float ph = 30f * s, pw = Mathf.Min(Screen.width - 24f * s, 300f * s);
            var pita = new Rect((Screen.width - pw) * 0.5f, Screen.height - ph - 10f * s, pw, ph);
            AsetGambar.Bingkai9(new Rect(pita.x - s, pita.y - s, pita.width + 2 * s, pita.height + 2 * s), pitaTex, 3, s, Color.white);
            ajakStyle.fontSize = ReinFont.Px(7f * s);
            ajakStyle.normal.textColor = new Color(0.82f, 0.8f, 0.92f);
            GUI.Label(new Rect(pita.x, pita.y + 2 * s, pita.width, ph * 0.45f), judul, ajakStyle);
            ajakStyle.fontSize = ReinFont.Px(8f * s);
            Color c = diam ? new Color(1f, 0.86f, 0.45f) : Color.white;
            ajakStyle.normal.textColor = new Color(c.r, c.g, c.b, denyut);
            GUI.Label(new Rect(pita.x, pita.y + ph * 0.45f, pita.width, ph * 0.5f), ajak, ajakStyle);
            GUI.color = Color.white;
        }

        private Texture2D cincinTex, tombolTex, pitaTex;

        /// <summary>Satu bingkai lembar Napas_Cincin (bingkai ke-k berjari-jari 7 + 2k piksel gim) yang terdekat dengan r.</summary>
        private void Cincin(float cx, float cy, float r, float s, Color c)
        {
            if (cincinTex == null) return;
            const int ukuran = 91, jumlah = 19;
            int k = Mathf.Clamp(Mathf.RoundToInt((r - 7f) / 2f), 0, jumlah - 1);
            float h = ukuran * s * 0.5f;
            GUI.color = c;
            GUI.DrawTextureWithTexCoords(new Rect(Mathf.Round(cx - h), Mathf.Round(cy - h), ukuran * s, ukuran * s), cincinTex,
                new Rect((float)k / jumlah, 0f, 1f / jumlah, 1f));
            GUI.color = Color.white;
        }

        /// <summary>Untuk pemeriksa otomatis: jalankan napas tanpa menunggu tombol.</summary>
        public void TestBreathe()
        {
            if (panicking && !breathing) StartCoroutine(Breathe());
        }
    }
}
