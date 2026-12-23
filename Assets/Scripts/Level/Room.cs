using Rein.CameraSystem;
using Rein.Player;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Satu bagian level. Saat titik tengah tubuh Rein masuk, titik respawn dipindahkan ke spawn room ini.
    /// Kamera dibatasi ke gabungan semua room dengan <see cref="Zone"/> yang sama, jadi room-room yang
    /// bersambung terasa seperti satu tempat yang luas (kamera mengikuti Rein melewati batas room).
    /// Room tanpa zona dibatasi ke dirinya sendiri. Butuh trigger BoxCollider2D seukuran room.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class Room : MonoBehaviour, IPlayerContact
    {
        [SerializeField] private string title = "";
        [SerializeField, TextArea] private string hint = "";
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private CameraFollow2D cameraFollow;
        [Tooltip("Room dengan zona yang sama berbagi batas kamera (gabungan semuanya). Kosong = room ini saja.")]
        [SerializeField] private string zone = "";

        private BoxCollider2D area;

        public static Room Current { get; private set; }
        /// <summary>
        /// Room terjauh yang pernah dicapai pada permainan ini. Titik respawn selalu milik room ini, supaya pemain
        /// yang kembali ke room sebelumnya lalu jatuh tidak terlempar ke titik cek lama (keluhan uji coba responden
        /// pertama, 8 Desember 2026). Room tanpa zona (kenangan, ruang konseling) diatur cerita dan tidak dihitung.
        /// Objek yang hancur saat scene dimuat ulang (Mulai Baru, kembali ke judul) otomatis bernilai null.
        /// </summary>
        private static Room terjauh;
        private static PlayerController pemainDipantau;
        public string Title => title;
        public string Hint => hint;
        public string Zone => zone;
        public Vector2 SpawnPosition => spawnPoint != null ? spawnPoint.position : Bounds.center;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Current = null; terjauh = null; pemainDipantau = null; }

        private void Awake()
        {
            area = GetComponent<BoxCollider2D>();
            area.isTrigger = true;
            if (cameraFollow == null) cameraFollow = FindAnyObjectByType<CameraFollow2D>();
        }

        public Rect Bounds
        {
            get
            {
                Bounds b = area.bounds;
                return new Rect(b.min, b.size);
            }
        }

        /// <summary>Batas kamera: gabungan semua room di zona yang sama (atau room ini saja).</summary>
        public Rect CameraBounds
        {
            get
            {
                Rect r = Bounds;
                if (string.IsNullOrEmpty(zone)) return r;
                // Profil ketinggian (19 November 2026): gabungan zona hanya untuk arah MENDATAR, supaya kamera tetap
                // menggeser mulus antar-room. Arah TEGAK memakai room ini saja; dulu gabungan tegak membuat kamera di
                // desa (y 20–43) boleh turun sampai dasar candi (y 0) sehingga separuh layar berisi tanah kosong.
                float xMin = r.xMin, xMax = r.xMax;
                foreach (Room other in FindObjectsByType<Room>())
                {
                    if (other == this || other.zone != zone || other.area == null) continue;
                    Rect o = other.Bounds;
                    xMin = Mathf.Min(xMin, o.xMin);
                    xMax = Mathf.Max(xMax, o.xMax);
                }
                return Rect.MinMaxRect(xMin, r.yMin, xMax, r.yMax);
            }
        }

        /// <summary>Room yang memuat titik ini (bisa dipanggil sebelum Awake room berjalan).</summary>
        public static Room At(Vector2 point)
        {
            foreach (Room r in FindObjectsByType<Room>())
                if (WorldRect(r.GetComponent<BoxCollider2D>()).Contains(point)) return r;
            return null;
        }

        /// <summary>
        /// Panjangkan collider pemicu (adegan/bisikan) setinggi room yang memuatnya, supaya pemicu
        /// tidak bisa terlewat dengan melompatinya.
        /// </summary>
        public static void StretchToRoomHeight(BoxCollider2D trigger)
        {
            Rect t = WorldRect(trigger);
            Room room = At(t.center);
            if (room == null) return;
            Rect r = WorldRect(room.GetComponent<BoxCollider2D>());
            Transform tr = trigger.transform;
            float bottom = tr.InverseTransformPoint(new Vector3(t.center.x, r.yMin, 0f)).y;
            float top = tr.InverseTransformPoint(new Vector3(t.center.x, r.yMax, 0f)).y;
            trigger.offset = new Vector2(trigger.offset.x, (bottom + top) * 0.5f);
            trigger.size = new Vector2(trigger.size.x, Mathf.Abs(top - bottom));
        }

        private static Rect WorldRect(BoxCollider2D box)
        {
            if (box == null) return Rect.zero;
            Vector2 size = Vector2.Scale(box.size, box.transform.lossyScale);
            Vector2 center = box.transform.TransformPoint(box.offset);
            return new Rect(center - new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y)) * 0.5f, new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y)));
        }

        public void OnPlayerContact(PlayerController player)
        {
            if (Current == this || !Bounds.Contains(player.BodyCenter)) return;
            Enter(player);
        }

        public void Enter(PlayerController player)
        {
            Current = this;
            PantauRespawn(player);
            if (string.IsNullOrEmpty(zone))
            {
                // Room cerita (kenangan, konseling): respawn di sini selama Rein berada di dalamnya.
                if (spawnPoint != null) player.SetSpawnPoint(spawnPoint.position);
            }
            else if (terjauh == null || !LebihAwal(this, terjauh))
            {
                terjauh = this;
                if (spawnPoint != null) player.SetSpawnPoint(spawnPoint.position);
            }
            else if (terjauh.spawnPoint != null)
            {
                // Kembali ke room yang sudah dilewati: titik respawn tetap di room terjauh.
                player.SetSpawnPoint(terjauh.spawnPoint.position);
            }
            if (cameraFollow != null) cameraFollow.SetBounds(CameraBounds);
        }

        /// <summary>
        /// Urutan perjalanan: room di kiri lebih awal; pada kolom yang sama (tebing, puncak) room di bawah lebih awal.
        /// </summary>
        private static bool LebihAwal(Room a, Room b)
        {
            Rect ra = a.Bounds, rb = b.Bounds;
            if (!Mathf.Approximately(ra.xMin, rb.xMin)) return ra.xMin < rb.xMin;
            return ra.yMin < rb.yMin;
        }

        /// <summary>Setelah respawn di room lain, masuki room itu dan pindahkan kamera seketika (layar sedang gelap).</summary>
        private static void PantauRespawn(PlayerController player)
        {
            if (pemainDipantau == player || player == null) return;
            pemainDipantau = player;
            player.Respawned += () =>
            {
                Room di = At(player.BodyCenter);
                if (di == null || di == Current) return;
                di.Enter(player);
                if (di.cameraFollow != null) di.cameraFollow.Snap();
            };
        }

        private void OnDrawGizmos()
        {
            var b = GetComponent<BoxCollider2D>();
            if (b == null) return;
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.5f);
            Gizmos.DrawWireCube(b.bounds.center, b.bounds.size);
            Rein.Core.DesignGizmos.Label(new Vector3(b.bounds.center.x, b.bounds.max.y - 0.8f, 0f),
                $"{name}  ·  {title}", new Color(1f, 0.8f, 0.3f));
        }
    }
}
