using Rein.Player;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Petunjuk tombol di dalam dunia permainan (seperti burung tutorial di Celeste):
    /// muncul selama Rein berada di area pemicu, tanpa menjeda permainan.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class ControlPrompt : MonoBehaviour, IPlayerContact
    {
        [Tooltip("Tombol, ditampilkan dalam kotak. Pisahkan beberapa tombol dengan '|'.")]
        [SerializeField] private string keys = "Space";
        [Tooltip("Tombol gamepad (format sama). Kosongkan untuk dipetakan otomatis dari tombol keyboard.")]
        [SerializeField] private string gamepadKeys = "";
        [SerializeField] private string label = "Lompat";
        [Tooltip("Posisi teks relatif terhadap objek ini (satuan tile).")]
        [SerializeField] private Vector2 displayOffset = new(0f, 3f);

        private float lastContact = -1f;
        private float alpha;
        private GUIStyle keyStyle, labelStyle;

        private void Awake() => GetComponent<BoxCollider2D>().isTrigger = true;

        public void OnPlayerContact(PlayerController player) => lastContact = Time.time;

        private void Update()
        {
            bool inside = Time.time - lastContact < 0.15f;
            alpha = Mathf.MoveTowards(alpha, inside ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        }

        // Tata letak gamepad mengikuti Xbox (A = lompat, X = dash, Y = jangkar, RB = pegang).
        private static readonly System.Collections.Generic.Dictionary<string, string> GamepadMap = new()
        {
            ["Space"] = "A", ["C"] = "A", ["J"] = "A",
            ["X"] = "X", ["K"] = "X", ["Shift"] = "X",
            ["V"] = "Y", ["E"] = "Y",
            ["Z"] = "RB", ["L"] = "RB", ["Ctrl"] = "RB",
            ["A"] = "◀", ["D"] = "▶", ["W"] = "↑", ["S"] = "↓",
            ["←"] = "◀", ["→"] = "▶",
        };

        /// <summary>Ubah tombol keyboard ("C|X") ke tombol gamepad ("A|X") bila pemain memakai gamepad.</summary>
        public static string ForCurrentDevice(string keys)
        {
            if (string.IsNullOrEmpty(keys)) return keys;
            string[] parts = keys.Split('|');
            if (!Rein.Core.GameFlow.UsingGamepad)
            {
                // Papan ketik: tombol bawaan diganti tombol pilihan pemain (menu "Atur tombol").
                for (int i = 0; i < parts.Length; i++) parts[i] = Rein.Core.TombolPilihan.Token(parts[i]);
                return string.Join("|", parts);
            }
            for (int i = 0; i < parts.Length; i++)
                if (GamepadMap.TryGetValue(parts[i], out string g)) parts[i] = g;
            return string.Join("|", parts);
        }

        private string CurrentKeys()
        {
            if (Rein.Core.GameFlow.UsingGamepad && !string.IsNullOrEmpty(gamepadKeys)) return gamepadKeys;
            return ForCurrentDevice(keys);
        }

        private void OnDrawGizmos() =>
            Rein.Core.DesignGizmos.Box(this, new Color(1f, 0.92f, 0.4f), $"Petunjuk: [{keys}] {label}");

        private Texture2D bingkaiTex, tombolTex;

        private void OnGUI()
        {
            if (alpha <= 0.01f || Camera.main == null || Rein.Core.GameFlow.HudHidden || Rein.Core.GameFlow.StoryActive ||
                Rein.Story.ZonaPanik.SedangPanik) return;
            Rein.Core.ReinFont.Apply();
            keyStyle ??= Rein.Core.ReinFont.Fix(new GUIStyle(GUI.skin.label)
            {
                fontSize = 17, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.08f, 0.09f, 0.13f) },
            });
            labelStyle ??= Rein.Core.ReinFont.Fix(new GUIStyle(GUI.skin.label)
            {
                fontSize = 18, alignment = TextAnchor.MiddleLeft, wordWrap = false,
                normal = { textColor = new Color(1f, 0.95f, 0.8f) },
            });

            // Diperbesar 1,5 kali setelah uji coba responden pertama (8 Desember 2026); kelipatan 1,5 menjaga huruf piksel tetap tajam.
            float scale = Screen.height / 540f * 1.5f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            Vector3 sp = Camera.main.WorldToScreenPoint(transform.position + (Vector3)displayOffset);
            float cx = sp.x / scale, cy = (Screen.height - sp.y) / scale;

            string[] parts = CurrentKeys().Split('|');
            float total = 0f;
            var widths = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                widths[i] = Mathf.Max(30f, keyStyle.CalcSize(new GUIContent(parts[i])).x + 14f);
                total += widths[i] + 6f;
            }
            string teks = Rein.Core.TombolPilihan.Teks(label);
            float labelW = labelStyle.CalcSize(new GUIContent(teks)).x;
            total += 6f + labelW;

            // Melayang naik-turun pelan dan berbingkai emas supaya terlihat jelas di atas latar mana pun
            // (uji keterbacaan 19 November 2026: petunjuk lama menyatu dengan latar malam).
            float bob = Mathf.Sin(Time.unscaledTime * 3f) * 2f;
            float x = cx - total * 0.5f, y = cy - 14f + bob;
            Color old = GUI.color;
            var box = new Rect(x - 10, y - 6, total + 20, 40);
            // Bingkai emas dan tuts tombol adalah gambar Aseprite (Resources/UI/Bingkai_Emas, Resources/UI/Tombol),
            // direntang 9 potong; 1 piksel gambar = 2 satuan di matriks 540 ini (= 1 piksel gim).
            bingkaiTex ??= Rein.Core.AsetGambar.Tekstur("UI/Bingkai_Emas");
            tombolTex ??= Rein.Core.AsetGambar.Tekstur("UI/Tombol");
            var luar = new Rect(box.x - 2, box.y - 2, box.width + 4, box.height + 4);
            Rein.Core.AsetGambar.Bingkai9(new Rect(luar.x + 3, luar.y + 4, luar.width, luar.height), bingkaiTex, 3, 2f,
                new Color(0f, 0f, 0f, 0.55f * alpha));
            Rein.Core.AsetGambar.Bingkai9(luar, bingkaiTex, 3, 2f, new Color(1f, 1f, 1f, alpha));
            for (int i = 0; i < parts.Length; i++)
            {
                Rein.Core.AsetGambar.Bingkai9(new Rect(x, y, widths[i], 28), tombolTex, 3, 2f, new Color(0.95f, 0.93f, 0.85f, alpha));
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.Label(new Rect(x, y - 2, widths[i], 28), parts[i], keyStyle);
                x += widths[i] + 6f;
            }
            GUI.Label(new Rect(x + 6f, y, labelW + 4f, 28), teks, labelStyle);
            GUI.color = old;
        }
    }
}
