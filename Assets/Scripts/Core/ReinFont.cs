using UnityEngine;

namespace Rein.Core
{
    /// <summary>
    /// Font piksel gim (BoldPixels, YukiPixels, CC BY-SA 4.0) untuk semua teks IMGUI.
    /// Font ini digambar di grid 16 px, jadi ukuran teks selalu dibulatkan ke kelipatan 16 dan teksturnya
    /// difilter Point supaya tetap tajam saat UI diperbesar. Pasang komponen ini di objek "Game" dan isi kolom Font.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class ReinFont : MonoBehaviour
    {
        [SerializeField] private Font font;

        public static Font Font { get; private set; }

        private void Awake()
        {
            if (font == null) return;
            Font = font;
            UsePointFilter(font);
            Font.textureRebuilt += UsePointFilter;
        }

        private void OnDestroy()
        {
            if (Font == font) Font.textureRebuilt -= UsePointFilter;
        }

        private static void UsePointFilter(Font f)
        {
            if (f != null && f.material != null && f.material.mainTexture != null)
                f.material.mainTexture.filterMode = FilterMode.Point;
        }

        /// <summary>
        /// Ukuran teks yang tajam untuk ukuran lama (yang dulu dipilih untuk font Arial): disetarakan dulu
        /// (huruf kecil BoldPixels ±0,84× Arial pada ukuran yang sama), lalu dibulatkan ke kelipatan 16.
        /// Contoh: 13–20 → 16, 21–33 → 32, 34–47 → 48.
        /// </summary>
        public static int Px(float size) => Mathf.Max(16, Mathf.RoundToInt(size * 1.19f / 16f) * 16);

        /// <summary>Pasang font ke skin aktif. Panggil di awal setiap OnGUI, sebelum style dibuat.</summary>
        public static void Apply()
        {
            if (Font == null) return;
            GUISkin skin = GUI.skin;
            if (skin.font == Font) return;
            skin.font = Font;
            skin.label.font = skin.box.font = skin.button.font = Font;
        }

        /// <summary>Rapikan style: font piksel, ukuran kelipatan 16, tanpa tebal sintetis.</summary>
        public static GUIStyle Fix(GUIStyle s)
        {
            if (Font == null) return s;
            s.font = Font;
            s.fontSize = Px(s.fontSize > 0 ? s.fontSize : 16);
            s.fontStyle = FontStyle.Normal;
            return s;
        }
    }
}
