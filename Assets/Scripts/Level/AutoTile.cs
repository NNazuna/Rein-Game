using UnityEngine;
using UnityEngine.Tilemaps;

namespace Rein.Level
{
    /// <summary>
    /// Petak batu yang memilih gambarnya sendiri sesuai tetangga (atas, kanan, bawah, kiri), sehingga permukaan atas,
    /// sisi, bawah, dan sudut level selalu rapi tanpa dilukis satu per satu. Bagian dalam memakai beberapa varian
    /// (dipilih dari posisi petak, jadi selalu sama setiap kali dibuka) supaya tidak tampak berulang.
    /// Mode blok (candi): petak 2×2 yang penuh kadang digambar sebagai satu blok batu besar.
    /// Gambarnya disusun oleh menu Rein > Bangun Ulang Petak Otomatis. Collider selalu satu kotak penuh.
    /// </summary>
    public class AutoTile : TileBase
    {
        [Tooltip("16 gambar per varian. Indeks = varian × 16 + atas(1) + kanan(2) + bawah(4) + kiri(8) yang ada tetangganya.")]
        public Sprite[] sprites = new Sprite[16];
        [Tooltip("Jumlah varian bagian dalam (panjang Sprites = 16 × Variants).")]
        [Min(1)] public int variants = 1;
        [Tooltip("Mode blok: 4 potongan blok besar 2×2 (kiri-bawah, kanan-bawah, kiri-atas, kanan-atas). Kosongkan bila tidak dipakai.")]
        public Sprite[] bigBlock = new Sprite[0];
        [Range(0f, 1f)] public float bigBlockChance = 0.5f;
        public Color color = Color.white;

        private static readonly Vector3Int[] Sides = { Vector3Int.up, Vector3Int.right, Vector3Int.down, Vector3Int.left };

        public override void RefreshTile(Vector3Int position, ITilemap tilemap)
        {
            // Tetangga diagonal ikut diperbarui karena blok besar 2×2 bergantung pada keempat petaknya.
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    tilemap.RefreshTile(position + new Vector3Int(dx, dy, 0));
        }

        public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
        {
            int mask = 0;
            for (int i = 0; i < 4; i++)
                if (tilemap.GetTile(position + Sides[i]) != null) mask |= 1 << i;
            int count = Mathf.Max(1, variants);
            int index = (count > 1 ? (int)(Hash(position.x, position.y) % (uint)count) : 0) * 16 + mask;
            tileData.sprite = sprites != null && index < sprites.Length ? sprites[index] : null;

            if (bigBlock != null && bigBlock.Length == 4)
            {
                int gx = position.x - Mod2(position.x), gy = position.y - Mod2(position.y);
                if (Hash(gx * 7 + 3, gy * 13 + 1) % 100 < bigBlockChance * 100 && SameGroup(tilemap, gx, gy, position.z))
                    tileData.sprite = bigBlock[(position.y - gy) * 2 + (position.x - gx)];
            }

            tileData.color = color;
            tileData.flags = TileFlags.LockColor;
            tileData.colliderType = Tile.ColliderType.Grid;
            tileData.transform = Matrix4x4.identity;
        }

        private bool SameGroup(ITilemap tilemap, int gx, int gy, int z)
        {
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 2; x++)
                    if (tilemap.GetTile(new Vector3Int(gx + x, gy + y, z)) != this) return false;
            return true;
        }

        private static int Mod2(int v) => ((v % 2) + 2) % 2;

        private static uint Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return h;
            }
        }
    }
}
