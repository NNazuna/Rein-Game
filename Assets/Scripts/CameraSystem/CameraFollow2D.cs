using Rein.Player;
using UnityEngine;

namespace Rein.CameraSystem
{
    /// <summary>
    /// Kamera follow sederhana dengan screen shake saat dash.
    /// (Celeste memakai kamera per-room; ini bisa dikembangkan nanti.)
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow2D : MonoBehaviour
    {
        [SerializeField] private PlayerController target;
        [SerializeField] private Vector2 offset = new Vector2(0f, 1f);
        [SerializeField] private float smoothTime = 0.15f;

        [Header("Batas (opsional)")]
        [SerializeField] private bool useBounds;
        [SerializeField] private Rect bounds = new Rect(-20f, -10f, 40f, 20f);

        [Header("Shake")]
        [SerializeField] private float dashShakeDuration = 0.15f;
        [SerializeField] private float dashShakeMagnitude = 0.12f;

        [Header("Zoom sinematik (cutscene & dialog)")]
        [Tooltip("Pembesaran saat cutscene / dialog. 1 = tanpa zoom.")]
        [SerializeField] private float cinematicZoom = 1.25f;
        [SerializeField] private float zoomSpeed = 2.5f;
        [Tooltip("Saat kotak dialog tampil, kaki tokoh ditempatkan sejauh ini di bawah tengah layar " +
                 "(dalam proporsi setengah tinggi layar), supaya tokoh berdiri tepat di atas kotak teks.")]
        [SerializeField, Range(0f, 1f)] private float dialogueFeetFraction = 0.3f;

        [Header("Penutup di luar room")]
        [Tooltip("Area di luar room yang sedang aktif ditutup warna ini, supaya room tetangga yang letaknya " +
                 "berdempetan tidak ikut terlihat. Saat pindah room, kedua room terlihat selama kamera bergeser.")]
        [SerializeField] private bool maskOutsideRoom = true;
        [SerializeField] private Color maskColor = Color.black;

        /// <summary>Diatur oleh UI cerita: cutscene/dialog sedang berlangsung (kamera zoom in).</summary>
        public bool ZoomWanted { get; set; }

        /// <summary>Pembesaran khusus dari cutscene (langkah "zoom"); 0 = pakai zoom sinematik biasa.</summary>
        public float ZoomOverride { get; set; }
        /// <summary>Diatur oleh UI cerita: kotak dialog sedang tampil (tokoh dinaikkan di atas kotak).</summary>
        public bool DialogueFraming { get; set; }

        private float zoom = 1f;
        private float zoomClampTimer;
        private float pixelPerfectSize;
        private Behaviour pixelPerfect;

        private Camera cam;
        private Vector3 velocity;
        private Vector3 basePosition;
        private float shakeTimer;
        private float shakeMagnitude;
        private Vector2 shakeDir;

        private Rect previousBounds;
        private bool roomTransition;
        private float roomTransitionTimer;
        private Transform[] masks;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            basePosition = transform.position;
            // Pixel Perfect Camera dimatikan sementara selama zoom agar zoom bisa halus.
            pixelPerfect = GetComponent("PixelPerfectCamera") as Behaviour;
            if (maskOutsideRoom) CreateMasks();
        }

        private void UpdateZoom(float dt)
        {
            float target = ZoomOverride > 0f ? ZoomOverride : ZoomWanted ? cinematicZoom : 1f;
            zoom = Mathf.MoveTowards(zoom, target, dt * zoomSpeed);

            bool zoomed = zoom > 1.001f;
            if (!zoomed)
            {
                if (pixelPerfect != null && !pixelPerfect.enabled) pixelPerfect.enabled = true;
                return;
            }
            if (pixelPerfect != null && pixelPerfect.enabled) pixelPerfect.enabled = false;
            if (pixelPerfectSize <= 0f) pixelPerfectSize = UkuranDasar();
            cam.orthographicSize = pixelPerfectSize / zoom;
        }

        /// <summary>
        /// Ukuran kamera tanpa zoom, dihitung dari pengaturan Pixel Perfect Camera (tinggi resolusi acuan / (2 x PPU), mis. 270 / 32 =
        /// 8,4375 unit). Dulu ukuran dasar dibaca dari cam.orthographicSize; dengan Crop Frame + Stretch Fill nilai itu tidak tetap
        /// (tersimpan 5 di scene dan berubah menurut resolusi layar), sehingga di build layar penuh cutscene ter-zoom terlalu dekat.
        /// </summary>
        private float UkuranDasar()
        {
            if (pixelPerfect != null)
            {
                var t = pixelPerfect.GetType();
                var ry = t.GetProperty("refResolutionY"); var ppu = t.GetProperty("assetsPPU");
                if (ry != null && ppu != null)
                {
                    float tinggi = System.Convert.ToSingle(ry.GetValue(pixelPerfect)), p = System.Convert.ToSingle(ppu.GetValue(pixelPerfect));
                    if (tinggi > 0f && p > 0f) return tinggi / (2f * p);
                }
            }
            return 8.4375f; // 270 / (2 x 16): resolusi acuan Rein
        }

        private void OnEnable()
        {
            if (target == null) return;
            target.Dashed += OnDash;
            target.Died += OnDied;
        }

        private void OnDisable()
        {
            if (target == null) return;
            target.Dashed -= OnDash;
            target.Died -= OnDied;
        }

        private void OnDash(Vector2 dir) => Shake(dashShakeDuration, dashShakeMagnitude, dir);

        private void OnDied() => Shake(0.25f, 0.2f);

        /// <summary>Batasi kamera ke area room (dipanggil oleh Room saat player masuk).</summary>
        public void SetBounds(Rect roomBounds)
        {
            if (useBounds && roomBounds != bounds)
            {
                previousBounds = bounds;
                roomTransition = true;
                roomTransitionTimer = 1.5f;
            }
            bounds = roomBounds;
            useBounds = true;
        }

        public void Shake(float duration, float magnitude, Vector2 direction = default)
        {
            shakeTimer = duration;
            shakeMagnitude = magnitude;
            shakeDir = direction;
        }

        /// <summary>Titik yang diikuti kamera selama cutscene (null = ikuti player).</summary>
        public Vector2? Focus { get; set; }

        /// <summary>Langsung lompat ke posisi tujuan tanpa transisi (mis. setelah teleport).</summary>
        public void Snap()
        {
            if (target == null) return;
            Vector3 desired = Focus ?? (Vector2)target.transform.position + offset;
            desired.z = transform.position.z;
            if (useBounds) desired = ClampToBounds(desired);
            basePosition = desired;
            velocity = Vector3.zero;
            transform.position = basePosition;
            roomTransition = false;
            UpdateMasks(0f);
        }

        private void LateUpdate()
        {
            if (target == null) return;

            // Waktu tanpa skala: kamera tetap bisa bergeser/bergoyang saat dialog menjeda permainan.
            float dt = Time.unscaledDeltaTime;
            UpdateZoom(dt);
            Vector3 desired = Focus ?? (Vector2)target.transform.position + offset;
            // Pembingkaian dialog menjaga Rein tetap terlihat di atas kotak teks. Kalau adegan menyorot benda yang jauh
            // dari Rein (mis. pintu terkunci di ujung ruangan, Rein sendiri di luar layar), titik sorot itu dipakai utuh.
            bool sorotJauh = Focus.HasValue &&
                             Mathf.Abs(Focus.Value.x - target.transform.position.x) > cam.orthographicSize * cam.aspect;
            bool framing = DialogueFraming && zoom > 1.001f && !sorotJauh;
            if (framing)
                desired.y = target.transform.position.y + cam.orthographicSize * dialogueFeetFraction;
            desired.z = transform.position.z;
            if (useBounds)
            {
                float framedY = desired.y;
                desired = ClampToBounds(desired);
                // Saat dialog, kamera boleh turun melewati dasar ruangan: bagian itu tertutup kotak teks,
                // dan tokoh tetap terlihat utuh di atasnya.
                if (framing && framedY < desired.y) desired.y = framedY;
            }

            float smooth = Focus.HasValue ? smoothTime * 4f : smoothTime;
            basePosition = Vector3.SmoothDamp(basePosition, desired, ref velocity, smooth, Mathf.Infinity, dt);
            // Saat & sesaat setelah zoom, posisi yang dihaluskan juga dijaga di dalam room, supaya
            // ketika zoom kembali normal (mis. selesai cutscene) area di luar room tidak sempat terlihat.
            // Di luar itu tidak di-clamp, agar perpindahan antar-room tetap bergeser halus.
            zoomClampTimer = zoom > 1.001f ? 0.6f : zoomClampTimer - dt;
            if (useBounds && !framing && zoomClampTimer > 0f) basePosition = ClampToBounds(basePosition);

            Vector3 shake = Vector3.zero;
            if (shakeTimer > 0f)
            {
                shakeTimer -= dt;
                // Shake searah dash jika ada arah, acak jika tidak.
                Vector2 dir = shakeDir == Vector2.zero ? Random.insideUnitCircle : shakeDir * Random.Range(-1f, 1f);
                shake = dir * shakeMagnitude;
            }

            transform.position = basePosition + shake;
            UpdateMasks(dt);
        }

        private void CreateMasks()
        {
            var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            masks = new Transform[4];
            for (int i = 0; i < masks.Length; i++)
            {
                var go = new GameObject("PenutupLuarRoom");
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = maskColor;
                sr.sortingOrder = 900;
                masks[i] = go.transform;
                go.SetActive(false);
            }
        }

        /// <summary>Tutup semua yang ada di luar room aktif (atau gabungan dua room selama perpindahan).</summary>
        private void UpdateMasks(float dt)
        {
            if (masks == null) return;
            if (!useBounds)
            {
                foreach (Transform m in masks) m.gameObject.SetActive(false);
                return;
            }

            if (roomTransition)
            {
                roomTransitionTimer -= dt;
                if (roomTransitionTimer <= 0f || ViewInside(basePosition, bounds)) roomTransition = false;
            }
            Rect r = bounds;
            if (roomTransition)
                r = Rect.MinMaxRect(Mathf.Min(bounds.xMin, previousBounds.xMin), Mathf.Min(bounds.yMin, previousBounds.yMin),
                                    Mathf.Max(bounds.xMax, previousBounds.xMax), Mathf.Max(bounds.yMax, previousBounds.yMax));

            const float far = 200f;
            Place(masks[0], r.xMin - far, r.yMin - far, r.xMin, r.yMax + far);   // kiri
            Place(masks[1], r.xMax, r.yMin - far, r.xMax + far, r.yMax + far);   // kanan
            Place(masks[2], r.xMin, r.yMax, r.xMax, r.yMax + far);               // atas
            Place(masks[3], r.xMin, r.yMin - far, r.xMax, r.yMin);               // bawah
        }

        private static void Place(Transform m, float xMin, float yMin, float xMax, float yMax)
        {
            m.gameObject.SetActive(true);
            m.position = new Vector3((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, 0f);
            m.localScale = new Vector3(xMax - xMin, yMax - yMin, 1f);
        }

        private bool ViewInside(Vector3 center, Rect r)
        {
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            const float eps = 0.05f;
            return center.x - halfW >= r.xMin - eps && center.x + halfW <= r.xMax + eps &&
                   center.y - halfH >= r.yMin - eps && center.y + halfH <= r.yMax + eps;
        }

        private Vector3 ClampToBounds(Vector3 p)
        {
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            p.x = bounds.width > halfW * 2f ? Mathf.Clamp(p.x, bounds.xMin + halfW, bounds.xMax - halfW) : bounds.center.x;
            p.y = bounds.height > halfH * 2f ? Mathf.Clamp(p.y, bounds.yMin + halfH, bounds.yMax - halfH) : bounds.center.y;
            return p;
        }
    }
}
