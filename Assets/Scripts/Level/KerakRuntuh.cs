using Rein.Core;
using Rein.Story;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Rein.Level
{
    /// <summary>
    /// Kerak tanah tipis yang menutupi jurang di tepi bukit (Prolog). Petaknya ada di tilemap padat yang sama dengan
    /// jalan setapak, jadi dari atas tampak seperti tanah biasa dan lubangnya tidak terlihat. Saat adegan
    /// <c>b1_terperosok</c> memunculkan peristiwa <see cref="eventRuntuh"/>, semua petak di <see cref="area"/>
    /// dihapus sehingga Rein terperosok karena lengah, bukan karena melompat. Setelah adegan selesai (bendera
    /// <see cref="flagSelesai"/>), kerak sudah tidak ada sejak awal pemuatan.
    /// </summary>
    public class KerakRuntuh : MonoBehaviour
    {
        [Tooltip("Tilemap yang petaknya dihapus (padat, hiasan rumput, dan sebagainya).")]
        [SerializeField] private Tilemap[] tilemaps;
        [Tooltip("Petak yang runtuh (koordinat sel dunia).")]
        [SerializeField] private RectInt area = new(-126, 31, 5, 3);
        [Tooltip("Peristiwa naskah yang meruntuhkan kerak.")]
        [SerializeField] private string eventRuntuh = "fx:debris";
        [Tooltip("Bila bendera ini ada, kerak langsung dihapus saat permainan dimuat.")]
        [SerializeField] private string flagSelesai = "done:b1_terperosok";

        private bool runtuh;

        private void OnEnable() => StoryUI.StoryEvent += OnStoryEvent;
        private void OnDisable() => StoryUI.StoryEvent -= OnStoryEvent;

        private void Start()
        {
            if (StoryManager.HasFlag(flagSelesai)) Runtuhkan(false);
        }

        private void OnStoryEvent(string name)
        {
            if (name == eventRuntuh && Room.Current != null && Room.Current.Bounds.Overlaps(new Rect(area.x, area.y, area.width, area.height)))
                Runtuhkan(true);
        }

        private void Runtuhkan(bool efek)
        {
            if (runtuh) return;
            runtuh = true;
            foreach (var tm in tilemaps)
            {
                if (tm == null) continue;
                for (int x = area.xMin; x < area.xMax; x++)
                    for (int y = area.yMin; y < area.yMax; y++)
                        tm.SetTile(new Vector3Int(x, y, 0), null);
                if (tm.TryGetComponent(out TilemapCollider2D tc)) tc.ProcessTilemapChanges();
                if (tm.TryGetComponent(out CompositeCollider2D cc)) cc.GenerateGeometry();
            }
            if (efek)
                GameFx.Burst(new Vector2(area.center.x, area.yMax), new Color(0.45f, 0.34f, 0.26f), 24, 5f, 0.9f, 0.18f, 16f);
        }

        private void OnDrawGizmos() =>
            DesignGizmos.Box(this, new Color(0.9f, 0.5f, 0.2f), "Kerak runtuh (lubang tersembunyi)");
    }
}
