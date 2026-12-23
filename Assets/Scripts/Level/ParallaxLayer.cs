using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Lapisan latar yang bergeser lebih lambat dari kamera sehingga terasa jauh (parallax).
    /// Hanya tampil ketika kamera berada di room dengan <see cref="zone"/> yang sama, jadi beberapa
    /// set latar bisa berdampingan di satu scene. Gambar dipasang dengan Draw Mode "Tiled" yang lebar
    /// supaya tidak pernah terlihat ujungnya.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(SpriteRenderer))]
    public class ParallaxLayer : MonoBehaviour
    {
        [Tooltip("Zona room tempat lapisan ini tampil (sama dengan isian 'zone' di Room).")]
        public string zone;
        [Tooltip("Seberapa ikut kamera secara mendatar: 0 = diam di dunia (dekat), 1 = ikut penuh (sangat jauh).")]
        [Range(0f, 1f)] public float followX = 0.8f;
        [Tooltip("Seberapa ikut kamera secara tegak. Kurang dari 1 = lapisan perlahan turun saat Rein naik.")]
        [Range(0f, 1f)] public float followY = 1f;
        [Tooltip("Titik acuan (dunia). Saat kamera tepat di titik ini, lapisan berada di 'offset' dari kamera.")]
        public Vector2 anchor;
        [Tooltip("Posisi lapisan relatif terhadap kamera ketika kamera berada di titik acuan.")]
        public Vector2 offset;
        [Tooltip("Gerak sendiri ke samping (unit per detik), mis. kabut atau awan yang hanyut.")]
        public float driftSpeed;
        [Tooltip("Hanya tampil saat posisi X kamera di antara dua nilai ini (mis. rumah-rumah desa hanya di sekitar desa).")]
        public Vector2 visibleX = new(-100000f, 100000f);
        [Tooltip("Hanya tampil saat posisi Y kamera di antara dua nilai ini (mis. lautan awan hanya di puncak).")]
        public Vector2 visibleY = new(-100000f, 100000f);

        private const float PixelsPerUnit = 16f;
        private SpriteRenderer sr;
        private float drift;

        [Tooltip("Lama memudar (detik) saat berpindah zona, supaya latar tidak berganti mendadak.")]
        public float fadeTime = 1.5f;

        private float visible = -1f; // -1 = belum diatur (bingkai pertama langsung tampil/tersembunyi tanpa memudar)
        private float baseAlpha = 1f;

        private void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            baseAlpha = sr.color.a;
            // Lapisan yang hanyut (awan, langit fajar, kabut) bergeser sejauh satu lebar gambar. Lebarkan bidang ubin
            // dua lebar gambar supaya tepinya tidak pernah masuk layar (dulu tepi langit terlihat sebagai kotak polos).
            if (driftSpeed != 0f && sr.drawMode == SpriteDrawMode.Tiled && sr.sprite != null)
                sr.size = new Vector2(sr.size.x + sr.sprite.bounds.size.x * 2f, sr.size.y);
        }

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            float camX = cam.transform.position.x, camY = cam.transform.position.y;
            bool show = Room.Current != null && Room.Current.Zone == zone && camX >= visibleX.x && camX <= visibleX.y
                        && camY >= visibleY.x && camY <= visibleY.y;
            float target = show ? 1f : 0f;
            visible = visible < 0f ? target : Mathf.MoveTowards(visible, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime));
            sr.enabled = visible > 0.001f;
            Color c = sr.color;
            c.a = baseAlpha * visible;
            sr.color = c;
            if (driftSpeed != 0f && sr.sprite != null)
                drift = Mathf.Repeat(drift + driftSpeed * Time.deltaTime, sr.sprite.bounds.size.x * transform.lossyScale.x);
            if (sr.enabled) Snap(cam);
        }

        /// <summary>Tempatkan lapisan untuk posisi kamera ini (dipakai juga untuk render pratinjau di editor).</summary>
        public void Snap(Camera cam)
        {
            Vector2 c = cam.transform.position;
            Vector2 d = c - anchor;
            // Hanyutan dipusatkan (−½ sampai +½ lebar gambar), bukan 0 sampai 1 lebar, agar lapisan tidak bergeser ke satu sisi.
            float period = sr != null && sr.sprite != null ? sr.sprite.bounds.size.x * transform.lossyScale.x : 0f;
            float driftPusat = period > 0f ? drift - period * 0.5f : drift;
            Vector2 rel = offset - new Vector2(d.x * (1f - followX) - driftPusat, d.y * (1f - followY));
            rel = new Vector2(Mathf.Round(rel.x * PixelsPerUnit), Mathf.Round(rel.y * PixelsPerUnit)) / PixelsPerUnit;
            transform.position = new Vector3(c.x + rel.x, c.y + rel.y, transform.position.z);
        }
    }
}
