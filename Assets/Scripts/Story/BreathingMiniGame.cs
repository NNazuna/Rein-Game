using System;
using System.Collections;
using System.Globalization;
using Rein.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rein.Story
{
    /// <summary>
    /// Latihan napas pelan (teknik napas lambat untuk meredakan serangan panik).
    /// Tahan tombol = tarik napas, lingkaran mengembang; lepas = buang napas, lingkaran mengempis perlahan.
    /// Pemain mengikuti cincin panduan yang mengembang ±4 detik (tarik) dan mengempis ±6 detik (buang),
    /// ±6 napas per menit (Zaccaro dkk., 2018), dengan buang napas lebih panjang (Balban dkk., 2023).
    /// Pemandu napas visual mengikuti gim sejenis DEEP (van Rooij dkk., 2016) dan Celeste (Madeline mengikuti
    /// gerak bulu dengan napasnya saat panik).
    /// Satu siklus berhasil bila lingkaran cukup lama dekat dengan panduan. Tidak bisa gagal total:
    /// siklus yang meleset diulang dengan sabar. Setiap siklus berhasil menurunkan
    /// <see cref="PanicOverlay"/> (dan kabut ikut menipis).
    /// </summary>
    public class BreathingMiniGame : MonoBehaviour
    {
        [SerializeField] private float inhaleSeconds = 4f;
        [SerializeField] private float exhaleSeconds = 6f;
        [Tooltip("Jarak (0–1) layangan ke panduan yang masih dianggap pas.")]
        [SerializeField] private float tolerance = 0.18f;
        [Tooltip("Bagian siklus (0–1) yang harus pas agar siklus dihitung berhasil.")]
        [SerializeField, Range(0.2f, 1f)] private float passRatio = 0.55f;

        [Header("Gambar (Art/UI/Napas, boleh diedit di Aseprite); kosong = gambar bawaan")]
        [Tooltip("Panel 132×178 (latar + bingkai). Teks & langit digambar di atasnya.")]
        [SerializeField] private Texture2D panelArt;
        [Tooltip("Ikon kemajuan per siklus, putih (diwarnai gim: jingga = berhasil, samar = belum).")]
        [SerializeField] private Texture2D iconArt;

        public static BreathingMiniGame Instance { get; private set; }
        public static bool Running => Instance != null && Instance.running;
        /// <summary>Untuk bot uji: layangan otomatis mengikuti panduan.</summary>
        public static bool AutoBreathe { get; set; }

        private enum Stage { Ready, Breathing, Feedback }

        private bool running;
        private Stage stage;
        private float stageTime;
        private float kite, guide;
        private int completed, cycles, attempt;
        private float goodTime, cycleTime;
        private string feedback;
        private bool feedbackGood;
        private float shownAt;

        private float CycleLength => inhaleSeconds + exhaleSeconds;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; AutoBreathe = false; }

        private void Awake() => Instance = this;
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            // Hanya tekstur bawaan yang dibuat saat jalan yang dihapus, aset PNG tidak.
        }

        /// <summary>Jalankan latihan sampai <paramref name="targetCycles"/> siklus berhasil.</summary>
        public IEnumerator Run(int targetCycles, Action onDone = null)
        {
            running = true;
            shownAt = Time.unscaledTime;
            cycles = Mathf.Max(1, targetCycles);
            completed = 0;
            attempt = 0;
            kite = guide = 0f;
            SetStage(Stage.Ready);
            while (completed < cycles) yield return null;
            // Biarkan pemain melihat siklus terakhir berhasil.
            float end = Time.unscaledTime + 1.2f;
            while (Time.unscaledTime < end) yield return null;
            running = false;
            onDone?.Invoke();
        }

        private void SetStage(Stage s)
        {
            stage = s;
            stageTime = 0f;
            if (s == Stage.Breathing) { goodTime = 0f; cycleTime = 0f; attempt++; }
        }

        private static bool Held()
        {
            var k = Keyboard.current; var g = Gamepad.current; var m = Mouse.current;
            return (k != null && (k.spaceKey.isPressed || k.cKey.isPressed || k.jKey.isPressed || k.enterKey.isPressed ||
                                  k[Rein.Core.TombolPilihan.Get(Rein.Core.TombolPilihan.Aksi.Lompat)].isPressed)) ||
                   (g != null && g.buttonSouth.isPressed) || (m != null && m.leftButton.isPressed);
        }

        private void Update()
        {
            if (!running) return;
            float dt = Time.unscaledDeltaTime;
            stageTime += dt;

            switch (stage)
            {
                case Stage.Ready:
                    guide = 0f;
                    kite = Mathf.MoveTowards(kite, 0f, dt / exhaleSeconds);
                    if (stageTime > 2.2f) SetStage(Stage.Breathing);
                    break;

                case Stage.Breathing:
                    cycleTime += dt;
                    guide = cycleTime < inhaleSeconds
                        ? Mathf.SmoothStep(0f, 1f, cycleTime / inhaleSeconds)
                        : 1f - Mathf.SmoothStep(0f, 1f, (cycleTime - inhaleSeconds) / exhaleSeconds);
                    bool inhale = AutoBreathe ? cycleTime < inhaleSeconds : Held();
                    kite = Mathf.Clamp01(kite + (inhale ? dt / inhaleSeconds : -dt / exhaleSeconds));
                    if (Mathf.Abs(kite - guide) <= tolerance) goodTime += dt;
                    if (cycleTime >= CycleLength) EndCycle();
                    break;

                case Stage.Feedback:
                    guide = 0f;
                    kite = Mathf.MoveTowards(kite, 0f, dt / exhaleSeconds);
                    if (stageTime > 1.6f && completed < cycles) SetStage(Stage.Breathing);
                    break;
            }
        }

        private void EndCycle()
        {
            float ratio = goodTime / CycleLength;
            bool ok = ratio >= passRatio;
            if (ok) completed++;
            feedbackGood = ok;
            feedback = ok
                ? (completed >= cycles ? "Bagus. Napasmu lebih tenang." : "Bagus. Sekali lagi.")
                : "Tidak apa-apa, ulangi.";
            if (ok && PanicOverlay.Instance != null) PanicOverlay.Instance.SetTarget(1f - (float)completed / cycles);
            SetStage(Stage.Feedback);
        }

        // ---------------- tampilan ----------------
        // Semua digambar dalam "piksel gim" (1 piksel gim = u piksel layar, u bilangan bulat), sama seperti
        // kamera pixel perfect, supaya panel tetap tajam dan senada dengan pixel art. Tidak ada rotasi IMGUI:
        // layangan, langit, dan benang adalah tekstur/piksel yang sudah tegak.

        private const int PanelW = 132, PanelH = 178, SkyW = 120, SkyH = 96;

        private static readonly Color Teal = new(0.5f, 0.88f, 0.82f);
        private static readonly Color Accent = new(0.88f, 0.64f, 0.35f); // jingga Rein (sama dengan StoryUI)
        private static readonly Color Quiet = new(1f, 1f, 1f, 0.55f);

        private Texture2D circleTex, guideRingTex, tombolTex;
        private const int CircleSize = 91, CircleFrames = 19;

        /// <summary>Menggambar satu frame lembar lingkaran (frame ke-k berjari-jari 7 + 2k) yang paling dekat dengan r.</summary>
        private void Frame(Texture2D sheet, int cx, int cy, float r, Color c)
        {
            if (sheet == null) return;
            int k = Mathf.Clamp(Mathf.RoundToInt((r - 7f) / 2f), 0, CircleFrames - 1);
            c.a *= fade; GUI.color = c;
            int h = CircleSize / 2;
            GUI.DrawTextureWithTexCoords(new Rect((ox + cx - h) * u, (oy + cy - h) * u, CircleSize * u, CircleSize * u),
                sheet, new Rect((float)k / CircleFrames, 0f, 1f / CircleFrames, 1f));
            GUI.color = Color.white;
        }
        private GUIStyle textStyle;
        private float u; private int ox, oy;
        private float fade = 1f;

        private void OnGUI()
        {
            GUI.depth = -5; // harus diatur di setiap event, kalau tidak panel tertutup tepi gelap efek panik
            if (!running || Event.current.type != EventType.Repaint) return;
            GUI.matrix = Matrix4x4.identity;
            ReinFont.Apply();
            EnsureAssets();

            // Panel ±86% tinggi layar di semua resolusi: latihan napas adalah inti psikoedukasi, jadi dibuat besar dan
            // jelas. Panel tetap di sisi kanan agar Rein yang sedang bernapas masih terlihat di kiri.
            u = Mathf.Max(1f, Screen.height * 0.86f / PanelH);
            int w = Mathf.FloorToInt(Screen.width / u), h = Mathf.FloorToInt(Screen.height / u);
            ox = Mathf.Clamp(w / 2 + 8, 4, Mathf.Max(4, w - PanelW - 4));
            oy = Mathf.Max(4, (h - PanelH) / 2 - 4);
            fade = Mathf.Clamp01((Time.unscaledTime - shownAt) / 0.35f);

            if (panelArt != null) Tex(0, 0, PanelW, PanelH, panelArt, Color.white);

            string phase = stage switch
            {
                Stage.Ready => "Bersiap...",
                Stage.Feedback => feedback,
                _ => cycleTime < inhaleSeconds ? "Tarik napas..." : "Buang pelan-pelan...",
            };
            Color phaseColor = stage == Stage.Feedback
                ? (feedbackGood ? new Color(0.6f, 0.95f, 0.65f) : new Color(1f, 0.8f, 0.55f))
                : Color.white;
            Text(0, 4, PanelW, 10, "Napas pelan", Teal, false);
            Text(0, 16, PanelW, 14, phase, phaseColor, true);

            // Pemandu napas: lingkaran yang mengembang saat tarik napas dan mengempis saat buang napas.
            // Bentuk pemandu napas visual ini mengikuti gim biofeedback napas DEEP (van Rooij dkk., 2016;
            // Weerdmeester dkk., 2022) dan latihan napas lambat ±6 kali per menit (Zaccaro dkk., 2018).
            int sx = 6, sy = 34;
            // Jendela pemandu: gambar Aseprite Resources/Napas/Napas_Jendela (9 potong).
            Kotak(jendelaTex, 2, sx - 1, sy - 1, SkyW + 2, SkyH + 2, Color.white);
            int cx = sx + SkyW / 2, cy = sy + SkyH / 2;
            const float rMin = 7f, rMax = 43f;
            float rPlayer = Mathf.Lerp(rMin, rMax, kite), rGuide = Mathf.Lerp(rMin, rMax, guide);
            bool close = stage == Stage.Breathing && Mathf.Abs(kite - guide) <= tolerance;

            // Lingkaran pemain dan cincin panduan adalah aset gambar (Resources/Napas, 19 ukuran jari-jari 7-43 piksel,
            // sumber Aseprite di Docs/Aset/Sumber_Aseprite/Napas).
            Frame(circleTex, cx, cy, rPlayer, Color.white);
            if (stage == Stage.Breathing)
            {
                Color gc = close ? new Color(1f, 0.86f, 0.45f, 0.95f) : new Color(1f, 1f, 1f, 0.7f);
                Frame(guideRingTex, cx, cy, rGuide, gc);
                // Petunjuk besar di tengah lingkaran: aba-aba dan hitungan mundur detik fase ini.
                bool tarik = cycleTime < inhaleSeconds;
                float sisa = tarik ? inhaleSeconds - cycleTime : CycleLength - cycleTime;
                Text(sx, cy - 12, SkyW, 14, tarik ? "TARIK" : "BUANG", tarik ? Teal : new Color(0.7f, 0.78f, 1f), true);
                Text(sx, cy + 2, SkyW, 12, Mathf.CeilToInt(Mathf.Max(0.01f, sisa)).ToString(), Color.white, true);
            }
            else Frame(circleTex, cx, cy, rMin, Color.white);

            // Irama: tarik 4 detik, buang 6 detik.
            int by = sy + SkyH + 6;
            int inW = Mathf.RoundToInt(SkyW * inhaleSeconds / CycleLength);
            float t = stage == Stage.Breathing ? cycleTime / CycleLength : stage == Stage.Feedback ? 1f : 0f;
            int fill = Mathf.RoundToInt(SkyW * Mathf.Clamp01(t));
            // Bilah irama dan penandanya: gambar Aseprite Resources/Napas/Napas_Bilah dan Napas_Penanda.
            Kotak(bilahTex, 2, sx, by, inW - 1, 6, new Color(Teal.r, Teal.g, Teal.b, 0.25f));
            Kotak(bilahTex, 2, sx + inW, by, SkyW - inW, 6, new Color(0.55f, 0.65f, 0.95f, 0.25f));
            Kotak(bilahTex, 2, sx, by, Mathf.Min(fill, inW - 1), 6, Teal);
            if (fill > inW) Kotak(bilahTex, 2, sx + inW, by, fill - inW, 6, new Color(0.55f, 0.65f, 0.95f));
            if (stage == Stage.Breathing && penandaTex != null) Tex(sx + fill - 1, by - 1, 1, 8, penandaTex, Color.white);
            Text(sx, by + 8, inW, 9, $"tarik {inhaleSeconds:0}", Quiet, false, TextAnchor.UpperLeft);
            Text(sx + inW, by + 8, SkyW - inW, 9, $"buang {exhaleSeconds:0}", Quiet, false, TextAnchor.UpperRight);

            // Kemajuan: satu layangan kecil per siklus.
            int step = (iconArt != null ? iconArt.width : 5) + 4;
            int iconY = by + 17, iconX = PanelW / 2 - (cycles * step - 4) / 2;
            for (int i = 0; i < cycles; i++) MiniKite(iconX + i * step, iconY, i < completed);

            // Petunjuk tombol berbentuk tuts: berdenyut kuning saat pemain seharusnya menahan tombol tetapi belum.
            bool pad = Gamepad.current != null && GameFlow.UsingGamepad;
            string tombol = pad ? "A" : "C";
            bool harusTahan = stage == Stage.Breathing && cycleTime < inhaleSeconds && !Held() && !AutoBreathe;
            float denyut = harusTahan ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f) : 0f;
            Color kunci = Color.Lerp(new Color(0.85f, 0.88f, 0.95f), new Color(1f, 0.86f, 0.45f), denyut);
            int ky = PanelH - 17;
            // Tuts tombol: gambar Aseprite Resources/UI/Tombol (putih, diwarnai), direntang 9 potong.
            Color kunciTampil = kunci; kunciTampil.a *= fade;
            Rein.Core.AsetGambar.Bingkai9(new Rect((ox + 8) * u, (oy + ky - 1) * u, 16 * u, 14 * u), tombolTex, 3, u, kunciTampil);
            Text(9, ky, 14, 10, tombol, new Color(0.1f, 0.1f, 0.14f), false);
            Text(28, ky, PanelW - 34, 12, harusTahan ? "Tahan untuk tarik napas" : "Tahan: tarik · Lepas: buang",
                harusTahan ? kunci : new Color(1f, 1f, 1f, 0.8f), false, TextAnchor.MiddleLeft);
        }








        private void MiniKite(int x, int y, bool done)
        {
            Color c = done ? Accent : new Color(1f, 1f, 1f, 0.25f);
            if (iconArt != null) Tex(x, y, iconArt.width, iconArt.height, iconArt, c);
        }

        private Texture2D jendelaTex, bilahTex, penandaTex;

        /// <summary>Kotak 9 potong dari gambar Aseprite, dalam satuan piksel panel.</summary>
        private void Kotak(Texture2D tex, int tepi, int x, int y, int w, int h, Color c)
        {
            if (w <= 0 || h <= 0) return;
            if (tex == null) { Px(x, y, w, h, c); return; }
            c.a *= fade;
            Rein.Core.AsetGambar.Bingkai9(new Rect((ox + x) * u, (oy + y) * u, w * u, h * u), tex, Mathf.Min(tepi, w / 2, h / 2), u, c);
        }

        private void Px(int x, int y, int w, int h, Color c)
        {
            if (w <= 0 || h <= 0) return;
            c.a *= fade;
            GUI.color = c;
            GUI.DrawTexture(new Rect((ox + x) * u, (oy + y) * u, w * u, h * u), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void Tex(int x, int y, int w, int h, Texture2D tex, Color c)
        {
            c.a *= fade;
            GUI.color = c;
            GUI.DrawTexture(new Rect((ox + x) * u, (oy + y) * u, w * u, h * u), tex);
            GUI.color = Color.white;
        }

        private void Text(int x, int y, int w, int h, string s, Color c, bool big, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            // Ukuran font kelipatan 16 (grid BoldPixels); diperkecil bila teks tidak muat.
            int ui = Mathf.Max(1, Mathf.RoundToInt(u));
            int size = 16 * Mathf.Max(1, big ? (ui * 3) / 4 : ui / 2);
            var rect = new Rect((ox + x) * u, (oy + y) * u, w * u, h * u);
            textStyle.alignment = anchor;
            textStyle.fontSize = size;
            while (size > 16 && textStyle.CalcSize(new GUIContent(s)).x > rect.width) textStyle.fontSize = size -= 16;
            c.a *= fade;
            textStyle.normal.textColor = c;
            GUI.Label(rect, s, textStyle);
        }

        private void EnsureAssets()
        {
            if (textStyle == null)
            {
                textStyle = new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow, padding = new RectOffset() };
                ReinFont.Fix(textStyle);
            }
            if (circleTex != null) return;
            circleTex = AsetGambar.Tekstur("Napas/Napas_Lingkaran");
            guideRingTex = AsetGambar.Tekstur("Napas/Napas_Cincin");
            tombolTex = AsetGambar.Tekstur("UI/Tombol");
            jendelaTex = AsetGambar.Tekstur("Napas/Napas_Jendela");
            bilahTex = AsetGambar.Tekstur("Napas/Napas_Bilah");
            penandaTex = AsetGambar.Tekstur("Napas/Napas_Penanda");
            foreach (var t in new[] { jendelaTex, bilahTex, penandaTex }) if (t != null) t.filterMode = FilterMode.Point;
        }




    }
}
