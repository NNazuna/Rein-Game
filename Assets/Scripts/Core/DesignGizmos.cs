using UnityEngine;

namespace Rein.Core
{
    /// <summary>
    /// Penanda di Scene view (hanya di editor, tidak tampil di gim) supaya objek cerita yang tak terlihat
    /// (pemicu adegan, bisikan, petunjuk tombol, zona dash) bisa dilihat, dipilih, digeser, dan diubah ukurannya.
    /// Warna: hijau = adegan, ungu = bisikan, kuning = petunjuk tombol, biru = zona dash, oranye = room.
    /// </summary>
    public static class DesignGizmos
    {
        /// <summary>Kotak semi-transparan seukuran BoxCollider2D objek, plus label di atasnya.</summary>
        public static void Box(Component c, Color color, string label)
        {
            if (c == null) return;
            var col = c.GetComponent<BoxCollider2D>();
            Vector3 center = c.transform.position;
            Vector3 size = Vector3.one;
            if (col != null)
            {
                center = c.transform.TransformPoint(col.offset);
                size = Vector2.Scale(col.size, c.transform.lossyScale);
            }
            Gizmos.color = new Color(color.r, color.g, color.b, 0.12f);
            Gizmos.DrawCube(center, size);
            Gizmos.color = color;
            Gizmos.DrawWireCube(center, size);
            Label(center + Vector3.up * (size.y * 0.5f + 0.5f), label, color);
        }

        public static void Label(Vector3 position, string text, Color color)
        {
#if UNITY_EDITOR
            if (string.IsNullOrEmpty(text)) return;
            var style = new GUIStyle(UnityEditor.EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = color;
            UnityEditor.Handles.Label(position, text, style);
#endif
        }
    }
}
