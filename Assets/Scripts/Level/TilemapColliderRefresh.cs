using UnityEngine;
using UnityEngine.Tilemaps;

namespace Rein.Level
{
    /// <summary>
    /// Bangun ulang collider semua tilemap sekali saat scene dimuat. CompositeCollider2D bisa tersimpan dengan bentuk
    /// lama setelah petak diubah di editor (petak baru tidak padat, petak yang dihapus masih padat); dengan ini
    /// collider selalu sama dengan petak yang terlihat, termasuk petak yang dilukis lewat Tile Palette.
    /// </summary>
    public static class TilemapColliderRefresh
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Refresh()
        {
            foreach (var tc in Object.FindObjectsByType<TilemapCollider2D>())
            {
                tc.enabled = false;
                tc.enabled = true;
                tc.ProcessTilemapChanges();
                if (tc.TryGetComponent(out CompositeCollider2D composite)) composite.GenerateGeometry();
            }
        }
    }
}
