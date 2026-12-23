using UnityEditor;

namespace Rein.EditorTools
{
    /// <summary>
    /// Alat bantu desain stage di menu "Rein" (bagian atas Unity Editor).
    /// Stage dilukis dengan Tile Palette (Assets/Art/Petak/Palette). Warna tiap petak sudah melekat
    /// pada petaknya, jadi petak yang baru dilukis langsung berwarna benar.
    /// </summary>
    public static class ReinStageTools
    {
        [MenuItem("Rein/Buka Tile Palette (melukis stage)")]
        private static void OpenTilePalette()
        {
            EditorApplication.ExecuteMenuItem("Window/2D/Tile Palette");
            EditorUtility.DisplayDialog("Rein",
                "Pilih palette di kiri atas jendela Tile Palette, lalu pilih lapisan yang SAMA di kolom \"Active Tilemap\":\n\n" +
                "• 1 Batu            → Solid (lantai & dinding)\n" +
                "• 2 Latar           → Background\n" +
                "• 3 Lantai Licin    → Licin\n" +
                "• 4 Dinding Licin   → Slippery (tak bisa dipanjat)\n" +
                "• 5 Duri            → Duri\n" +
                "• 6 Hiasan          → Decor\n\n" +
                "Tombol: B = kuas, D = hapus (Shift+klik juga menghapus), U = kotak, G = ember.\n" +
                "Objek (papan runtuh, blok jangkar, bintang, pintu, room baru) ada di Assets/Prefabs/Stage: seret ke Scene.\n\n" +
                "Simpan scene dengan Ctrl+S setelah selesai.", "OK");
        }

        [MenuItem("Rein/Tampilkan penanda objek cerita (Gizmos)")]
        private static void ShowGizmosHelp()
        {
            EditorUtility.DisplayDialog("Rein",
                "Di Scene view, pastikan tombol \"Gizmos\" (kanan atas Scene view) menyala.\n\n" +
                "Warna penanda:\n" +
                "• Oranye  = batas room (kamera)\n" +
                "• Hijau   = pemicu adegan / cutscene\n" +
                "• Ungu    = bisikan (pikiran melayang)\n" +
                "• Kuning  = petunjuk tombol\n" +
                "• Biru    = zona dash & tutorial\n\n" +
                "Klik penandanya untuk memilih objek, geser dengan alat Move (W), ubah ukuran lewat " +
                "komponen Box Collider 2D > Edit Collider.", "OK");
        }
    }
}
