using System.Collections.Generic;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Hujan bergaya pixel art yang menutupi seluruh layar, untuk suasana dramatis saat konflik.
    /// Tetesan berupa garis pixel miring sesuai arah angin (tanpa rotasi, jadi tetap tajam), sebagian di
    /// belakang dunia (redup) dan sebagian di depan (terang). Tetesan depan memercik saat mengenai tanah.
    /// Intensitas hujan naik-turun acak pelan-pelan. Semua tekstur dibuat otomatis (PPU 16, filter Point).
    /// Hujan hanya turun di <see cref="zone"/> dan rentang X kamera <see cref="visibleX"/>; saat keluar area,
    /// hujan (dan suaranya) mereda perlahan, dan turun lagi perlahan saat kembali.
    /// StopGradually() membuat hujan mereda perlahan sampai berhenti.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class PixelRain : MonoBehaviour
    {
        private class Drop
        {
            public Transform transform;
            public SpriteRenderer renderer;
            public Vector2 position;
            public Vector2 velocity;
            public bool front;
            public float wait;
        }

        private class Splash
        {
            public Transform transform;
            public SpriteRenderer renderer;
            public float age;
        }

        [Header("Area")]
        [Tooltip("Zona room tempat hujan turun (kosong = di mana saja).")]
        [SerializeField] private string zone = "";
        [Tooltip("Hujan hanya turun saat X kamera di antara dua nilai ini.")]
        [SerializeField] private Vector2 visibleX = new(-100000f, 100000f);
        [Tooltip("Lama hujan mulai/mereda saat masuk/keluar area (detik).")]
        [SerializeField] private float fadeTime = 2.5f;

        [Header("Jumlah & Gerak")]
        [SerializeField] private int maxDrops = 160;
        [Range(0f, 1f)]
        [Tooltip("Porsi tetesan yang tampil di depan karakter")]
        [SerializeField] private float frontRatio = 0.3f;
        [SerializeField] private float fallSpeed = 16f;
        [Tooltip("Kecepatan angin ke samping (negatif = ke kiri)")]
        [SerializeField] private float windSpeed = -4f;
        [Tooltip("Seberapa besar intensitas hujan naik-turun (0 = konstan)")]
        [Range(0f, 1f)]
        [SerializeField] private float intensityVariation = 0.35f;

        [Header("Tampilan")]
        [SerializeField] private Color frontColor = new Color(0.78f, 0.86f, 1f, 0.85f);
        [SerializeField] private Color backColor = new Color(0.55f, 0.62f, 0.8f, 0.45f);
        [SerializeField] private int frontSortingOrder = 11;
        [SerializeField] private int backSortingOrder = -4;
        [SerializeField] private int pixelsPerUnit = 16;

        [Header("Percikan")]
        [SerializeField] private LayerMask groundMask;
        [SerializeField] private int maxSplashes = 24;
        [SerializeField] private float splashDuration = 0.14f;

        [Header("Suara")]
        [SerializeField] private AudioClip rainLoop;
        [Range(0f, 1f)]
        [SerializeField] private float rainVolume = 0.35f;

        private readonly List<Drop> drops = new List<Drop>();
        private readonly List<Splash> splashes = new List<Splash>();
        private readonly RaycastHit2D[] hits = new RaycastHit2D[1];
        private readonly Collider2D[] overlaps = new Collider2D[1];
        private ContactFilter2D groundFilter;
        private Sprite frontSprite;
        private Sprite backSprite;
        private Sprite[] splashFrames;
        private Camera cam;
        private AudioSource audioSource;
        private int nextSplash;
        private float strength;
        private bool stopping;

        /// <summary>Hujan mereda perlahan sampai berhenti total dalam waktu 'duration' detik (misal setelah konflik selesai).</summary>
        public void StopGradually(float duration)
        {
            stopping = true;
            fadeTime = Mathf.Max(0.01f, duration);
        }

        [Tooltip("Peristiwa cerita yang membuat hujan reda perlahan (mis. \"hujan_reda\").")]
        [SerializeField] private string stopEvent = "hujan_reda";
        [Tooltip("Setelah flag ini ada, hujan tidak turun lagi (mis. setelah memuat simpanan).")]
        [SerializeField] private string stoppedFlag = "done:b2_pondok";
        [SerializeField] private float stopDuration = 6f;

        private void OnEnable() => Rein.Story.StoryUI.StoryEvent += OnStoryEvent;
        private void OnDisable() => Rein.Story.StoryUI.StoryEvent -= OnStoryEvent;

        private void OnStoryEvent(string name)
        {
            if (!string.IsNullOrEmpty(stopEvent) && name == stopEvent) StopGradually(stopDuration);
        }

        private void Start()
        {
            if (!string.IsNullOrEmpty(stoppedFlag) && Rein.Story.StoryManager.HasFlag(stoppedFlag)) stopping = true;
            cam = Camera.main;
            if (cam == null)
            {
                enabled = false;
                return;
            }

            // Tanah = collider padat saja (pemicu cerita tidak ikut memercikkan hujan).
            groundFilter = new ContactFilter2D { useTriggers = false };
            groundFilter.SetLayerMask(groundMask);

            float slope = windSpeed / fallSpeed;
            // Tetesan dan percikan digambar di Aseprite (Resources/Efek/Hujan_*), miring ke kiri seperti angin di gim
            // (windSpeed negatif). Bila angin dibalik ke kanan, gambar tetesan dicerminkan.
            var bawah = new Vector2(0.5f, 0f);
            frontSprite = Rein.Core.AsetGambar.Satu("Efek/Hujan_Depan", pixelsPerUnit, bawah);
            backSprite = Rein.Core.AsetGambar.Satu("Efek/Hujan_Belakang", pixelsPerUnit, bawah);
            splashFrames = Rein.Core.AsetGambar.Lembar("Efek/Hujan_Percikan", 7, pixelsPerUnit, bawah);
            bool cermin = slope > 0f;

            strength = Target();
            for (int i = 0; i < maxDrops; i++)
            {
                bool front = i < maxDrops * frontRatio;
                var go = new GameObject(front ? "Hujan Depan" : "Hujan Belakang");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = front ? frontSprite : backSprite;
                sr.flipX = cermin;
                sr.color = front ? frontColor : backColor;
                sr.sortingOrder = front ? frontSortingOrder : backSortingOrder;
                var drop = new Drop { transform = go.transform, renderer = sr, front = front };
                Respawn(drop, true);
                if (strength <= 0f) Rest(drop);
                drops.Add(drop);
            }

            for (int i = 0; i < maxSplashes; i++)
            {
                var go = new GameObject("Percikan");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = frontSortingOrder;
                sr.color = frontColor;
                sr.enabled = false;
                splashes.Add(new Splash { transform = go.transform, renderer = sr, age = splashDuration });
            }

            if (rainLoop != null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.clip = rainLoop;
                audioSource.loop = true;
                audioSource.playOnAwake = false;
                audioSource.volume = CurrentVolume();
                audioSource.Play();
            }
        }

        /// <summary>1 = hujan penuh (kamera di area), 0 = reda.</summary>
        private float Target()
        {
            if (stopping || cam == null) return 0f;
            float x = cam.transform.position.x;
            if (x < visibleX.x || x > visibleX.y) return 0f;
            if (string.IsNullOrEmpty(zone)) return 1f;
            return Room.Current != null && Room.Current.Zone == zone ? 1f : 0f;
        }

        private void LateUpdate()
        {
            if (cam == null) return;

            // Hujan tetap turun saat dialog cerita (waktu permainan berhenti), hanya berhenti di menu jeda.
            float dt = Time.timeScale <= 0f && !Rein.Core.GameFlow.MenuOpen ? Mathf.Min(Time.unscaledDeltaTime, 0.05f) : Time.deltaTime;
            strength = Mathf.MoveTowards(strength, Target(), dt / Mathf.Max(0.01f, fadeTime));
            UpdateAudio();
            if (dt <= 0f) return;

            Vector2 camPos = cam.transform.position;
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            float bottom = camPos.y - halfH - 1f;
            float intensity = 1f - intensityVariation * Mathf.PerlinNoise(Time.time * 0.1f, 0.73f);

            foreach (Drop drop in drops)
            {
                if (drop.wait > 0f)
                {
                    drop.wait -= dt;
                    if (drop.wait <= 0f)
                    {
                        // Saat hujan reda, sebagian besar tetesan tetap beristirahat.
                        if (Random.value > strength) Rest(drop);
                        else Respawn(drop, false);
                    }
                    continue;
                }

                Vector2 previous = drop.position;
                drop.position += drop.velocity * dt;

                bool hitGround = false;
                if (drop.front && groundMask.value != 0 &&
                    Physics2D.Linecast(previous, drop.position, groundFilter, hits) > 0)
                {
                    SpawnSplash(hits[0].point);
                    hitGround = true;
                }

                bool outOfView = drop.position.y < bottom || Mathf.Abs(drop.position.x - camPos.x) > halfW + 6f;
                if (hitGround || outOfView)
                {
                    // Tetesan menunggu sebentar sebelum jatuh lagi -> intensitas hujan bervariasi
                    drop.renderer.enabled = false;
                    drop.wait = Random.Range(0f, 0.25f) + (Random.value > intensity ? Random.Range(0.3f, 1.2f) : 0f);
                    if (Random.value > strength) Rest(drop);
                    continue;
                }

                drop.transform.position = new Vector3(Snap(drop.position.x), Snap(drop.position.y), 0f);
            }

            foreach (Splash splash in splashes)
            {
                if (!splash.renderer.enabled) continue;
                splash.age += dt;
                if (splash.age >= splashDuration)
                {
                    splash.renderer.enabled = false;
                    continue;
                }
                splash.renderer.sprite = splashFrames[splash.age < splashDuration * 0.5f ? 0 : 1];
            }
        }

        /// <summary>Tetesan disembunyikan dan dicek lagi sebentar kemudian (supaya hujan bisa turun lagi).</summary>
        private static void Rest(Drop drop)
        {
            drop.renderer.enabled = false;
            drop.wait = Random.Range(0.3f, 1.2f);
        }

        private void Respawn(Drop drop, bool anywhere)
        {
            Vector2 camPos = cam.transform.position;
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            float speedScale = drop.front ? Random.Range(0.9f, 1.1f) : Random.Range(0.6f, 0.8f);
            drop.velocity = new Vector2(windSpeed, -fallSpeed) * speedScale;

            // Mulai di atas layar, digeser berlawanan arah angin supaya seluruh layar tertutup hujan
            float travelTime = (halfH * 2f + 2f) / (fallSpeed * speedScale);
            float windShift = -drop.velocity.x * travelTime;
            float minX = camPos.x - halfW + Mathf.Min(0f, windShift) - 1f;
            float maxX = camPos.x + halfW + Mathf.Max(0f, windShift) + 1f;
            float y = anywhere
                ? Random.Range(camPos.y - halfH, camPos.y + halfH + 2f)
                : camPos.y + halfH + Random.Range(0.5f, 2f);
            drop.position = new Vector2(Random.Range(minX, maxX), y);
            // Jangan mulai di dalam tanah (percikan akan muncul di tempat yang salah)
            if (anywhere && groundMask.value != 0 && Physics2D.OverlapPoint(drop.position, groundFilter, overlaps) > 0)
            {
                drop.position.y = camPos.y + halfH + Random.Range(0.5f, 2f);
            }
            drop.transform.position = new Vector3(Snap(drop.position.x), Snap(drop.position.y), 0f);
            drop.renderer.enabled = true;
            drop.wait = 0f;
        }

        private void SpawnSplash(Vector2 point)
        {
            if (splashes.Count == 0) return;
            Splash splash = splashes[nextSplash];
            nextSplash = (nextSplash + 1) % splashes.Count;
            splash.age = 0f;
            splash.renderer.sprite = splashFrames[0];
            splash.renderer.enabled = true;
            splash.transform.position = new Vector3(Snap(point.x), Snap(point.y), 0f);
        }

        private void UpdateAudio()
        {
            if (audioSource == null) return;
            bool paused = Rein.Core.GameFlow.MenuOpen;
            if (paused && audioSource.isPlaying) audioSource.Pause();
            else if (!paused && !audioSource.isPlaying) audioSource.UnPause();
            audioSource.volume = CurrentVolume();
        }

        private float CurrentVolume() => rainVolume * Rein.Core.GameAudio.SfxVolume * strength;

        private float Snap(float value)
        {
            return Mathf.Round(value * pixelsPerUnit) / pixelsPerUnit;
        }
    }
}
