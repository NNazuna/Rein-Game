using UnityEngine;
using UnityEngine.Tilemaps;

namespace Rein.Level
{
    /// <summary>
    /// Petak latar untuk Tile Palette: satu warna dasar dengan sedikit variasi terang-gelap per sel,
    /// dan (opsional) campuran dua gambar (mis. bata dengan sesekali batu). Variasinya ditentukan oleh
    /// posisi sel, jadi hasilnya selalu sama dan petak yang dilukis langsung berwarna benar.
    /// Buat yang baru lewat Project > Create > Rein > Petak Latar.
    /// </summary>
    [CreateAssetMenu(menuName = "Rein/Petak Latar (warna bervariasi)", fileName = "Latar_Baru")]
    public class ShadeTile : TileBase
    {
        [Tooltip("Gambar utama petak.")]
        public Sprite mainSprite;
        [Tooltip("Gambar kedua yang sesekali muncul (boleh kosong).")]
        public Sprite altSprite;
        [Range(0f, 1f)] public float altChance = 0.15f;
        [Tooltip("Pola berulang (mis. susunan bata selang-seling). Bila diisi, dipakai menggantikan gambar utama/kedua. " +
                 "Urutan: baris bawah dulu, kiri ke kanan.")]
        public Sprite[] pattern;
        [Min(1)] public int patternColumns = 1;
        public Color color = Color.white;
        [Tooltip("Seberapa besar beda terang-gelap antar sel (0 = rata).")]
        [Range(0f, 0.25f)] public float variation = 0.08f;

        public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
        {
            uint h = Hash(position);
            float pick = (h & 0xFFFF) / 65535f;
            float shade = ((h >> 16) & 0xFFFF) / 65535f;
            if (pattern != null && pattern.Length > 0)
            {
                int cols = Mathf.Max(1, patternColumns), rows = Mathf.Max(1, pattern.Length / cols);
                int px = ((position.x % cols) + cols) % cols, py = ((position.y % rows) + rows) % rows;
                tileData.sprite = pattern[Mathf.Min(pattern.Length - 1, px + py * cols)];
            }
            else tileData.sprite = altSprite != null && pick < altChance ? altSprite : mainSprite;
            float k = 1f + (shade - 0.5f) * 2f * variation;
            tileData.color = new Color(color.r * k, color.g * k, color.b * k, color.a);
            tileData.flags = TileFlags.LockColor;
            tileData.colliderType = Tile.ColliderType.None;
            tileData.transform = Matrix4x4.identity;
        }

        private static uint Hash(Vector3Int p)
        {
            unchecked
            {
                uint h = (uint)(p.x * 73856093) ^ (uint)(p.y * 19349663);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return h;
            }
        }
    }
}
