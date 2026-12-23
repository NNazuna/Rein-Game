using Rein.Core;
using Rein.Player;
using Rein.Story;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Runtuhan beruntun di Kolam Candi: selama candi bergetar, batu runtuh dari langit-langit secara berkala dan
    /// mengincar titik yang akan dilalui Rein (posisi sekarang ditambah arah larinya). Setiap batu didahului debu
    /// dan bayangan di tanah selama <see cref="tandaWaktu"/> detik, sehingga bahaya selalu bisa dibaca dan dihindari.
    ///
    /// Rujukan desain: tanda bahaya yang adil dan rintangan berirama pada platformer 2D (Smith dkk., 2009),
    /// batu runtuh bertanda di Celeste (Maddy Makes Games, 2018), serta kesulitan yang naik bertahap agar pemain
    /// tetap berada di zona flow (Chen, 2007). Pembimbing menyarankan krisis berupa rintangan batu, bukan pertarungan.
    /// </summary>
    public class RuntuhanBeruntun : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [Tooltip("Sprite batu; bila kosong, diambil dari Batu Longsor di room ini.")]
        [SerializeField] private Sprite spriteBatu;
        /// <summary>Incar: satu batu di depan Rein. Berderet: tiga batu berurutan searah lari Rein.
        /// BatuBesar: dua batu berdampingan sekaligus dengan tanda lebih lama.</summary>
        public enum Pola { Incar, Berderet, BatuBesar }
        [SerializeField] private Pola pola = Pola.Incar;
        [SerializeField] private string startFlag = "done:b1_runtuh";
        [SerializeField] private string stopFlag = "done:b1_kolam";
        [Tooltip("Jeda antarbatu di awal (detik). Makin lama Rein di room, makin pendek sampai jedaMin.")]
        [SerializeField] private float jedaAwal = 3.2f;
        [SerializeField] private float jedaMin = 1.8f;
        [Tooltip("Detik sampai jeda mencapai jedaMin.")]
        [SerializeField] private float waktuMemuncak = 40f;
        [Tooltip("Lama debu dan bayangan sebelum batu jatuh (detik).")]
        [SerializeField] private float tandaWaktu = 0.75f;
        [Tooltip("Seberapa jauh ke depan batu mengincar, dikali kecepatan Rein (detik).")]
        [SerializeField] private float incarDepan = 0.45f;
        [Tooltip("Batu tidak runtuh selama sekian detik setelah Rein hidup kembali.")]
        [SerializeField] private float jedaSetelahMati = 2f;
        [SerializeField] private float lebarBatu = 1f;
        [SerializeField] private float gravitasi = 60f;
        [SerializeField] private float lajuMaks = 22f;

        private enum Fase { Diam, Tanda, Jatuh }

        private class Batu
        {
            public Fase fase;
            public float waktu, vy, x, atap, tanah, lebar = 1f;
            public Transform tf;
            public SpriteRenderer sr, bayangan;
        }

        private readonly Batu[] batu = new Batu[4];
        private Room room;
        private float timer, lamaAktif, jedaMati;

        private void Awake()
        {
            room = GetComponentInParent<Room>();
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (spriteBatu == null && room != null)
            {
                var fr = room.GetComponentInChildren<FallingRock>(true);
                var r = fr != null ? fr.GetComponentInChildren<SpriteRenderer>(true) : null;
                if (r != null) spriteBatu = r.sprite;
            }
            for (int i = 0; i < batu.Length; i++)
            {
                var go = new GameObject("Batu_Runtuh_" + (i + 1));
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = spriteBatu;
                sr.sortingOrder = 6;
                sr.enabled = false;
                batu[i] = new Batu { tf = go.transform, sr = sr, bayangan = BayanganJatuh.Buat(transform, lebarBatu + 0.4f), lebar = lebarBatu };
            }
            timer = jedaAwal;
            if (player != null) player.Respawned += () => { jedaMati = jedaSetelahMati; HentikanSemua(); };
        }

        private bool Aktif()
        {
            if (room == null || player == null || Room.Current != room) return false;
            if (!string.IsNullOrEmpty(startFlag) && !StoryManager.HasFlag(startFlag)) return false;
            if (!string.IsNullOrEmpty(stopFlag) && StoryManager.HasFlag(stopFlag)) return false;
            return true;
        }

        private static bool Jeda() => CutscenePlayer.Playing || StoryUI.IsOpen || GameFlow.MenuOpen;

        private void HentikanSemua()
        {
            foreach (var b in batu)
            {
                // Objek buatan saat berjalan hilang bila skrip dikompilasi ulang di tengah Play (hanya di editor).
                if (b == null || b.sr == null || b.bayangan == null) continue;
                b.fase = Fase.Diam;
                b.sr.enabled = false;
                b.bayangan.gameObject.SetActive(false);
            }
        }

        private void FixedUpdate()
        {
            if (!Aktif()) { HentikanSemua(); lamaAktif = 0f; return; }
            // Selama adegan, batu yang sedang jatuh dihilangkan; dulu membeku dan menggantung di udara.
            if (CutscenePlayer.Playing) HentikanSemua();
            if (Jeda()) return;
            float dt = Time.fixedDeltaTime;
            lamaAktif += dt;
            if (jedaMati > 0f) jedaMati -= dt;

            timer -= dt;
            if (timer <= 0f && jedaMati <= 0f && !player.IsDead)
            {
                float k = Mathf.Clamp01(lamaAktif / waktuMemuncak);
                timer = Mathf.Lerp(jedaAwal, jedaMin, k) * Random.Range(0.85f, 1.15f);
                Mulai();
            }

            foreach (var b in batu) Gerak(b, dt);
        }

        private void Mulai()
        {
            float x0 = player.BodyCenter.x + player.Speed.x * incarDepan + Random.Range(-0.5f, 0.5f);
            switch (pola)
            {
                case Pola.Berderet:
                {
                    float arah = Mathf.Abs(player.Speed.x) > 0.5f ? Mathf.Sign(player.Speed.x) : (Random.value < 0.5f ? -1f : 1f);
                    float awal = player.BodyCenter.x + arah * 1.2f;
                    for (int i = 0; i < 3; i++) Jatuhkan(awal + arah * i * 1.7f, lebarBatu, tandaWaktu + i * 0.28f, i == 0);
                    break;
                }
                case Pola.BatuBesar:
                    // Dua batu berdampingan jatuh bersamaan (sprite tidak diperbesar agar piksel tetap konsisten).
                    Jatuhkan(x0 - lebarBatu * 0.55f, lebarBatu, tandaWaktu * 1.5f, true);
                    Jatuhkan(x0 + lebarBatu * 0.55f, lebarBatu, tandaWaktu * 1.5f, false);
                    break;
                default:
                    Jatuhkan(x0, lebarBatu, tandaWaktu, true);
                    break;
            }
        }

        private void Jatuhkan(float x0, float lebar, float tanda, bool bunyi)
        {
            Batu b = null;
            foreach (var x in batu) if (x.fase == Fase.Diam) { b = x; break; }
            if (b == null) return;

            Rect r = room.Bounds;
            x0 = Mathf.Clamp(x0, r.xMin + 1.5f, r.xMax - 1.5f);
            Vector2 asal = new Vector2(x0, player.BodyCenter.y);

            float atap = float.NaN, tanah = float.NaN;
            foreach (var h in Physics2D.RaycastAll(asal, Vector2.up, r.height))
                if (!h.collider.isTrigger && h.collider.GetComponentInParent<PlayerController>() == null) { atap = h.point.y; break; }
            foreach (var h in Physics2D.RaycastAll(asal, Vector2.down, r.height))
                if (!h.collider.isTrigger && h.collider.GetComponentInParent<PlayerController>() == null) { tanah = h.point.y; break; }
            // Hanya runtuh di bawah langit-langit yang nyata dan di atas lantai yang nyata (bukan jurang atau duri).
            if (float.IsNaN(atap) || float.IsNaN(tanah) || atap - tanah < 2.5f) return;

            b.fase = Fase.Tanda;
            b.waktu = tanda; b.lebar = lebar;
            b.x = x0; b.atap = atap; b.tanah = tanah;
            if (bunyi) GameAudio.Play("crumble", tanda > tandaWaktu * 1.2f ? 0.7f : 0.45f, tanda > tandaWaktu * 1.2f ? 0.75f : Random.Range(0.9f, 1.1f));
        }

        private void Gerak(Batu b, float dt)
        {
            float half = b.lebar * 0.5f;
            switch (b.fase)
            {
                case Fase.Tanda:
                    b.waktu -= dt;
                    if (Random.value < 0.5f)
                        GameFx.Burst(new Vector2(b.x + Random.Range(-0.4f, 0.4f), b.atap - 0.1f), GameFx.Dust, 2, 0.6f, 0.8f, 0.12f, 10f, -90f, 40f);
                    BayanganJatuh.Atur(b.bayangan, new Vector2(b.x, b.tanah), b.lebar + 0.4f, Mathf.Clamp01(1f - b.waktu / tandaWaktu) * 0.6f);
                    if (b.waktu <= 0f)
                    {
                        b.fase = Fase.Jatuh; b.vy = 0f;
                        b.tf.position = new Vector3(b.x, b.atap - half, 0f);
                        b.sr.enabled = true;
                    }
                    break;
                case Fase.Jatuh:
                    b.vy = Mathf.Min(lajuMaks, b.vy + gravitasi * dt);
                    Vector3 p = b.tf.position;
                    p.y -= b.vy * dt;
                    BayanganJatuh.Atur(b.bayangan, new Vector2(b.x, b.tanah), b.lebar + 0.4f,
                        Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(b.atap, b.tanah, p.y)));
                    if (p.y - half <= b.tanah)
                    {
                        p.y = b.tanah + half;
                        b.tf.position = p;
                        Pecah(b);
                        break;
                    }
                    b.tf.position = p;
                    Kena(b);
                    break;
            }
        }

        private void Kena(Batu b)
        {
            if (player.IsDead) return;
            var hb = player.HitboxSize;
            var rp = new Rect(player.BodyCenter - hb * 0.5f, hb);
            float s = b.lebar * 0.8f;
            var rb = new Rect((Vector2)b.tf.position - new Vector2(s, s) * 0.5f, new Vector2(s, s));
            if (rp.Overlaps(rb)) player.Die();
        }

        private void Pecah(Batu b)
        {
            b.fase = Fase.Diam;
            b.sr.enabled = false;
            b.bayangan.gameObject.SetActive(false);
            GameAudio.Play("crack", 0.6f);
            GameFx.Burst(b.tf.position, new Color(0.55f, 0.5f, 0.6f), 10, 4f, 0.5f, 0.2f, 14f);
            GameFx.CameraShake(0.12f, 0.08f, Vector2.down);
        }
    }
}
