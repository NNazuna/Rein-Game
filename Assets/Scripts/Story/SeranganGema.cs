using System.Collections.Generic;
using Rein.Core;
using Rein.Level;
using Rein.Player;
using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Tahap krisis (boss) Bab 4 di ujung tebing. Gema muncul dan menghadang (adegan <c>b4_serangan_mulai</c>), lalu
    /// melempar bola-bola pikiran otomatis Rein ("Aku pasti gagal", "Ibu akan malu", ...). Pertarungan berlangsung tiga fase
    /// yang makin sulit dengan pola acak: bola rendah dilompati, bola tinggi dilewati dengan tetap di tanah atau merunduk,
    /// bola ganda, dan pada fase terakhir "hujan pikiran" yang jatuh dari atas dengan bayangan sebagai tanda. Tertabrak =
    /// mati dan mengulang dari awal fase yang sedang berjalan. Rein keluar dari lubang di ujung kiri lorong dan harus maju
    /// sambil menghindar: fase naik setiap sepertiga lorong, dan pertarungan selesai saat Rein sampai di depan Gema.
    /// Setelah itu, adegan <c>b4_serangan_akhir</c>
    /// menjembatani ke debat di tebing. Ini bukan pertarungan: Rein tidak menyerang Gema, ia hanya melalui pikirannya.
    /// </summary>
    public class SeranganGema : MonoBehaviour
    {
        // Daftar yang aktif, dibaca GameFlow agar kartu Kemampuan baru tidak muncul di tengah adegan ini.
        private static readonly System.Collections.Generic.List<SeranganGema> aktif = new();
        public static bool SedangBertarung { get { foreach (var x in aktif) if (x != null && x.isActiveAndEnabled && (x.Running || x.tahap == Tahap.Pembuka || x.tahap == Tahap.Penutup)) return true; return false; } }
        [Tooltip("Aktif setelah flag ini ada. Dikosongkan (29 Nov 2026) supaya serangan selalu berjalan saat Rein masuk arena tebing,\n" +
                 "termasuk saat demo melompat bab lewat mode developer; urutan cerita normal sudah menjamin kenangan ruang ujian lebih dulu.")]
        [SerializeField] private string activeFlag = "";
        [Tooltip("Berhenti untuk selamanya setelah flag ini ada (adegan tebing selesai).")]
        [SerializeField] private string stopFlag = "done:b4_tebing";
        [Tooltip("Titik asal bola (ujung tebing, tangan Gema).")]
        [SerializeField] private Vector2 origin = new(719.5f, 70.6f);
        [Tooltip("Bola hilang setelah melewati x ini (tepi lubang dari lantai bawah).")]
        [SerializeField] private float vanishX = 698f;
        [Tooltip("Serangan baru dimulai setelah Rein melewati x ini.")]
        [SerializeField] private float startX = 698.5f;
        [SerializeField] private float highOffset = 1.6f;
        [Tooltip("Penghalang tak terlihat (Gema menghadang) selama serangan berlangsung.")]
        [SerializeField] private float blockX = 713.5f;
        [Tooltip("Flag yang dicatat setelah Rein berhasil bertahan; serangan tidak diulang.")]
        [SerializeField] private string clearedFlag = "gema_bertahan";
        [SerializeField] private string introBeat = "b4_serangan_mulai";
        [SerializeField] private string outroBeat = "b4_serangan_akhir";

        /// <summary>Satu fase pertarungan. Jeda dan jenis bola diacak di dalam batas ini.</summary>
        [System.Serializable]
        private class Fase
        {
            public float lama = 10f, kecepatan = 6f, jedaMin = 1.4f, jedaMaks = 1.9f;
            [Range(0f, 1f)] public float peluangTinggi = 0.3f, peluangGanda;
            [Tooltip("0 = tanpa hujan pikiran dari atas.")] public float jedaHujanMin, jedaHujanMaks;
            public string ejekan = "";
        }

        [SerializeField] private Fase[] fase =
        {
            new() { lama = 10f, kecepatan = 3.6f, jedaMin = 1.6f, jedaMaks = 2.2f, peluangTinggi = 0.3f },
            new() { lama = 11f, kecepatan = 4.4f, jedaMin = 1.3f, jedaMaks = 1.8f, peluangTinggi = 0.35f, peluangGanda = 0.3f,
                    ejekan = "Lebih cepat! Ingat surel beasiswa itu?" },
            new() { lama = 12f, kecepatan = 5f, jedaMin = 1.3f, jedaMaks = 1.75f, peluangTinggi = 0.35f, peluangGanda = 0.2f,
                    jedaHujanMin = 1.7f, jedaHujanMaks = 2.6f, ejekan = "Semua yang kamu sembunyikan akan jatuh menimpamu!" },
        };

        /// <summary>Pikiran otomatis Rein yang terbawa bola (sesuai cerita: ujian, beasiswa, Ibu, Nala, berbohong).</summary>
        private static readonly string[] Pikiran =
        {
            "Aku pasti gagal", "Semua orang kecewa", "Beasiswaku dicabut", "Ibu akan malu", "Aku tidak cukup pintar",
            "Mereka menertawakanku", "Aku pembohong", "Aku tidak akan kuat", "Lebih baik kabur", "Aku cuma bikin susah",
            "Nala akan tahu", "Aku tidak berguna",
        };

        private enum Tahap { Menunggu, Pembuka, Bertarung, JedaFase, Penutup, Selesai }

        private Room room;
        private PlayerController player;
        private readonly List<Bola> orbs = new();
        private Tahap tahap = Tahap.Menunggu;
        private static Texture2D panahTujuan;
        private int indeksFase;
        private float waktuFase, timer, timerHujan, jeda;
        private BoxCollider2D block;
        private static Sprite orbSprite;
        private SpriteRenderer gemaBody, gemaHair;
        private float gemaAlpha, gemaAlphaTarget;
        private GUIStyle teksStyle;
        private bool pindahKeCekpoin;

        private class Bola
        {
            public Transform t;
            public Vector2 arah;
            public float kecepatan;
            public string pikiran;
            public bool jatuh;
            public SpriteRenderer bayangan;
            public float tanahY, tunda;
        }

        public bool Running => tahap == Tahap.Bertarung || tahap == Tahap.JedaFase;
        public bool Cleared => !string.IsNullOrEmpty(clearedFlag) && StoryManager.HasFlag(clearedFlag);
        public int OrbCount => orbs.Count;

        private void Awake()
        {
            room = GetComponentInParent<Room>();
            player = FindAnyObjectByType<PlayerController>();
            var b = new GameObject("Penghalang_Gema");
            b.transform.SetParent(transform, false);
            b.transform.position = new Vector3(blockX, origin.y + 3.4f, 0f);
            block = b.AddComponent<BoxCollider2D>();
            block.size = new Vector2(0.5f, 8f);
            block.enabled = false;
            BuatSosokGema();
        }

        private void OnEnable()
        {
            if (!aktif.Contains(this)) aktif.Add(this);
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (player != null) player.Died += SaatMati;
            if (gemaBody != null && !StoryUI.SosokGema.Contains(gemaBody)) StoryUI.SosokGema.Add(gemaBody);
        }

        private void OnDisable()
        {
            aktif.Remove(this);
            if (player != null) player.Died -= SaatMati;
            StoryUI.SosokGema.Remove(gemaBody);
            HapusBola();
        }

        private bool DiTempat =>
            player != null && room != null && Room.Current == room &&
            (string.IsNullOrEmpty(activeFlag) || StoryManager.HasFlag(activeFlag)) &&
            (string.IsNullOrEmpty(stopFlag) || !StoryManager.HasFlag(stopFlag)) && !Cleared;

        private bool Bebas => !player.IsDead && !CutscenePlayer.Playing && !StoryUI.IsOpen && !GameFlow.MenuOpen;

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            AturSosokGema(dt);

            if (tahap != Tahap.Selesai && tahap != Tahap.Penutup && !DiTempat)
            {
                if (Running || tahap == Tahap.Pembuka) { HapusBola(); tahap = Cleared ? Tahap.Selesai : Tahap.Menunggu; }
                if (StoryManager.HasFlag(stopFlag) || Cleared) gemaAlphaTarget = 0f;
                if (block != null) block.enabled = false;
                return;
            }

            // Sampai di depan Gema = bertahan; berlaku juga saat jeda sesudah mati atau antarfase.
            if ((tahap == Tahap.Bertarung || tahap == Tahap.JedaFase) && Bebas && player.transform.position.x >= BatasSampai)
            {
                HapusBola();
                Selesai();
            }

            switch (tahap)
            {
                case Tahap.Menunggu:
                    if (Bebas && player.transform.position.x >= startX) MulaiPembuka();
                    break;
                case Tahap.Bertarung:
                    // Waktu fase hanya berjalan saat Rein ada di arena (setelah muncul lagi, Rein harus kembali masuk).
                    if (!Bebas || player.transform.position.x < startX) break;
                    Bertarung(dt);
                    break;
                case Tahap.JedaFase:
                    if (pindahKeCekpoin && !player.IsDead && !CutscenePlayer.Playing)
                    {
                        pindahKeCekpoin = false;
                        if (indeksFase > 0) player.Teleport(new Vector2(TitikFase(indeksFase), origin.y - 0.6f));
                    }
                    if (!Bebas || player.transform.position.x < startX) break;
                    jeda -= dt;
                    if (jeda <= 0f) { tahap = Tahap.Bertarung; MulaiFase(indeksFase); }
                    break;
            }

            // Dinding tak terlihat hanya selama adegan pembuka dan penutup (supaya Rein tidak berjalan ke adegan tebing);
            // selama bertarung tidak ada dinding: Gema sendiri tujuannya, dan sampai di dekatnya mengakhiri pertarungan.
            if (block != null) block.enabled = tahap is Tahap.Pembuka or Tahap.Penutup;
            GerakkanBola(dt);
        }

        // ---------------- alur ----------------

        private void MulaiPembuka()
        {
            tahap = Tahap.Pembuka;
            gemaAlphaTarget = 1f;
            GameFx.Burst(PosisiGema() + Vector2.up, new Color(0.45f, 0.3f, 0.6f), 14, 3f, 0.5f, 0.2f);
            bool sudah = StoryManager.HasFlag("done:" + introBeat);
            Step[] steps = sudah ? null : StoryContent.Cutscene(introBeat);
            if (steps != null && CutscenePlayer.Instance != null)
                CutscenePlayer.Instance.Play(introBeat, steps, () => { StoryManager.SetFlag("done:" + introBeat); MulaiPertarungan(); });
            else MulaiPertarungan();
        }

        private void MulaiPertarungan()
        {
            indeksFase = 0;
            tahap = Tahap.Bertarung;
            MulaiFase(0);
        }

        private void MulaiFase(int i)
        {
            indeksFase = i;
            waktuFase = 0f;
            timer = 0.6f;
            Fase f = fase[i];
            timerHujan = f.jedaHujanMaks > 0f ? Random.Range(f.jedaHujanMin, f.jedaHujanMaks) : float.MaxValue;
        }

        /// <summary>Panjang lorong dari lubang masuk sampai di depan Gema.</summary>
        private float BatasSampai => blockX - 1.5f;
        private float PanjangLorong => Mathf.Max(1f, BatasSampai - startX);

        private void Bertarung(float dt)
        {
            float x = player.transform.position.x;

            // Fase naik setiap Rein melewati sepertiga lorong (tidak turun lagi).
            int target = Mathf.Clamp(Mathf.FloorToInt((x - startX) / PanjangLorong * fase.Length), 0, fase.Length - 1);
            if (target > indeksFase)
            {
                MulaiFase(target);
                string ejek = fase[target].ejekan;
                if (!string.IsNullOrEmpty(ejek) && StoryUI.Instance != null)
                    StoryUI.Instance.Whisper(new[] { new DialogueLine("Gema", ejek) });
                FindAnyObjectByType<Rein.CameraSystem.CameraFollow2D>()?.Shake(0.4f, 0.08f);
                GameAudio.Play("crack", 0.5f, 0.8f);
            }

            Fase f = fase[indeksFase];
            waktuFase += dt;
            timer -= dt;
            if (timer <= 0f)
            {
                bool tinggi = Random.value < f.peluangTinggi;
                Lempar(tinggi, f.kecepatan, 0f);
                // Bola ganda: dua bola rendah beruntun (lompat dua kali), atau rendah lalu tinggi (lompat, lalu tetap di tanah).
                if (!tinggi && Random.value < f.peluangGanda) Lempar(Random.value < 0.5f, f.kecepatan, 0.55f);
                timer = Random.Range(f.jedaMin, f.jedaMaks);
            }
            timerHujan -= dt;
            if (timerHujan <= 0f)
            {
                HujanPikiran();
                timerHujan = Random.Range(f.jedaHujanMin, f.jedaHujanMaks);
            }
        }

        private void Selesai()
        {
            tahap = Tahap.Penutup;
            if (!string.IsNullOrEmpty(clearedFlag)) StoryManager.SetFlag(clearedFlag);
            Step[] steps = StoryContent.Cutscene(outroBeat);
            void Akhir() { tahap = Tahap.Selesai; gemaAlphaTarget = 0f; if (block != null) block.enabled = false; }
            if (steps != null && CutscenePlayer.Instance != null)
                CutscenePlayer.Instance.Play(outroBeat, steps, () => { StoryManager.SetFlag("done:" + outroBeat); Akhir(); });
            else Akhir();
        }

        private void SaatMati()
        {
            HapusBola();
            // Muncul lagi di awal fase yang sedang berjalan (bukan di lubang masuk), lalu jeda sebentar.
            if (tahap is Tahap.Bertarung or Tahap.JedaFase) { tahap = Tahap.JedaFase; jeda = 1.2f; pindahKeCekpoin = true; }
        }

        private float TitikFase(int i) => startX + 0.3f + PanjangLorong * i / fase.Length;

        // ---------------- bola ----------------

        private void Lempar(bool tinggi, float kecepatan, float tunda)
        {
            var b = BuatBola(Tangan + (tinggi ? Vector2.up * highOffset : Vector2.zero));
            b.arah = Vector2.left;
            b.kecepatan = kecepatan;
            b.tunda = tunda;
            b.t.gameObject.SetActive(tunda <= 0f);
            if (tunda <= 0f) GameAudio.Play("crack", 0.3f, 1.4f);
        }

        private void HujanPikiran()
        {
            float tanah = player.transform.position.y;
            float x = Mathf.Clamp(player.transform.position.x + Random.Range(-1.2f, 1.2f), vanishX + 1f, blockX - 0.8f);
            var b = BuatBola(new Vector2(x, tanah + 11f));
            b.jatuh = true;
            b.arah = Vector2.down;
            b.kecepatan = 8f;   // diperlambat supaya kata pikirannya sempat terbaca
            b.tanahY = tanah;
            b.tunda = 0.75f; // bayangan muncul dulu sebagai tanda
            b.t.gameObject.SetActive(false);
            b.bayangan = BayanganJatuh.Buat(transform, 1.2f);
        }

        private Bola BuatBola(Vector2 pos)
        {
            var go = new GameObject("BolaPikiran");
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = OrbSprite();
            sr.sortingOrder = 12;
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.32f;
            go.AddComponent<BolaPikiran>();
            var b = new Bola { t = go.transform, pikiran = Pikiran[Random.Range(0, Pikiran.Length)] };
            orbs.Add(b);
            return b;
        }

        private void GerakkanBola(float dt)
        {
            for (int i = orbs.Count - 1; i >= 0; i--)
            {
                Bola b = orbs[i];
                if (b.t == null) { orbs.RemoveAt(i); continue; }
                if (b.tunda > 0f)
                {
                    b.tunda -= dt;
                    if (b.jatuh) BayanganJatuh.Atur(b.bayangan, new Vector2(b.t.position.x, b.tanahY), 1.2f, 1f - b.tunda / 0.75f);
                    if (b.tunda <= 0f) { b.t.gameObject.SetActive(true); GameAudio.Play("crack", 0.3f, b.jatuh ? 1.1f : 1.4f); }
                    continue;
                }
                b.t.position += (Vector3)(b.arah * b.kecepatan * dt);
                bool habis = b.jatuh ? b.t.position.y <= b.tanahY + 0.3f : b.t.position.x < vanishX;
                if (b.jatuh) BayanganJatuh.Atur(b.bayangan, new Vector2(b.t.position.x, b.tanahY), 1.2f, 1f);
                if (habis)
                {
                    GameFx.Burst(b.t.position, new Color(0.45f, 0.3f, 0.6f), 6, 2f, 0.3f, 0.15f);
                    Buang(b);
                    orbs.RemoveAt(i);
                }
            }
        }

        private static void Buang(Bola b)
        {
            if (b.t != null) Destroy(b.t.gameObject);
            if (b.bayangan != null) Destroy(b.bayangan.gameObject);
        }

        private void HapusBola()
        {
            foreach (var b in orbs) Buang(b);
            orbs.Clear();
        }

        /// <summary>Teks pikiran otomatis kecil di atas setiap bola, supaya pemain tahu bahwa yang dihindari adalah pikiran.</summary>
        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || Camera.main == null || GameFlow.MenuOpen) return;
            ReinFont.Apply();
            if (teksStyle == null)
            {
                teksStyle = ReinFont.Fix(new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, padding = new RectOffset() });
            }
            float s = Mathf.Max(1f, Screen.height / 270f);
            if (Running && Bebas) GambarTujuan(s);
            if (orbs.Count == 0) return;
            teksStyle.fontSize = ReinFont.Px(9f * s);
            foreach (var b in orbs)
            {
                if (b.t == null || !b.t.gameObject.activeSelf) continue;
                Vector3 vp = Camera.main.WorldToViewportPoint(b.t.position);
                if (vp.z < 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) continue; // hanya bola yang terlihat kamera
                Vector3 sp = Camera.main.WorldToScreenPoint(b.t.position + Vector3.up * 0.75f);
                var r = new Rect(sp.x - 120f * s, Screen.height - sp.y - 8f * s, 240f * s, 14f * s);
                teksStyle.normal.textColor = new Color(0.05f, 0.03f, 0.08f, 0.9f);
                GUI.Label(new Rect(r.x + s, r.y + s, r.width, r.height), b.pikiran, teksStyle);
                teksStyle.normal.textColor = new Color(0.86f, 0.78f, 1f);
                GUI.Label(r, b.pikiran, teksStyle);
            }
        }

        /// <summary>
        /// Penanda tujuan selama pertarungan: panah (aset Panah_Lanjut) memantul di atas kepala Gema dan ajakan singkat di
        /// atas layar, supaya pemain tahu bahwa ia harus maju mendekati Gema, bukan bertahan di tempat.
        /// </summary>
        private void GambarTujuan(float s)
        {
            panahTujuan ??= AsetGambar.Tekstur("UI/Panah_Lanjut");
            teksStyle.fontSize = ReinFont.Px(9f * s);
            var atas = new Rect(0f, 38f * s, Screen.width, 16f * s);   // di bawah kotak bisikan Gema
            const string ajak = "Tujuan: maju dan dekati Gema";
            teksStyle.normal.textColor = new Color(0.05f, 0.03f, 0.08f, 0.95f);
            GUI.Label(new Rect(atas.x + s, atas.y + s, atas.width, atas.height), ajak, teksStyle);
            teksStyle.normal.textColor = new Color(1f, 0.88f, 0.54f);
            GUI.Label(atas, ajak, teksStyle);
            if (panahTujuan == null) return;
            float lebar = panahTujuan.width * 1.5f * s, tinggi = panahTujuan.height * 1.5f * s;
            float pantul = Mathf.Round(Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 3f) * s;
            Vector3 sp = Camera.main.WorldToScreenPoint((Vector3)PosisiGema() + Vector3.up * 2.6f);
            if (sp.z >= 0f && sp.x > lebar && sp.x < Screen.width - lebar)
            {
                // Gema terlihat: panah menunjuk ke bawah, ke kepala Gema.
                GUI.DrawTexture(new Rect(Mathf.Round(sp.x - lebar * 0.5f), Mathf.Round(Screen.height - sp.y - tinggi - pantul), lebar, tinggi), panahTujuan);
                return;
            }
            // Gema di luar layar: panah yang sama diputar menunjuk ke kanan, di tepi layar setinggi Rein.
            Vector3 rp = Camera.main.WorldToScreenPoint(player.transform.position + Vector3.up * 1f);
            var pusat = new Vector2(Screen.width - 24f * s - pantul, Mathf.Clamp(Screen.height - rp.y - 60f * s, 70f * s, Screen.height - 40f * s));   // di atas jalur bola
            Matrix4x4 lama = GUI.matrix;
            GUIUtility.RotateAroundPivot(-90f, pusat);
            GUI.DrawTexture(new Rect(Mathf.Round(pusat.x - lebar * 0.5f), Mathf.Round(pusat.y - tinggi * 0.5f), lebar, tinggi), panahTujuan);
            GUI.matrix = lama;
        }

        // ---------------- sosok Gema ----------------

        // Gema berdiri tepat di balik penghalang supaya terlihat di layar bersama Rein; bola keluar dari tangannya.
        private Vector2 PosisiGema() => new(blockX + 2.2f, origin.y - 0.6f);
        private Vector2 Tangan => new(blockX + 1.5f, origin.y);

        /// <summary>Gema terlihat di ujung tebing: sprite Rein yang digelapkan (warna sama dengan potret Gema).</summary>
        private void BuatSosokGema()
        {
            var akar = new GameObject("Gema_Serangan");
            akar.transform.SetParent(transform, false);
            akar.transform.position = PosisiGema();
            gemaBody = new GameObject("Body").AddComponent<SpriteRenderer>();
            gemaHair = new GameObject("Hair").AddComponent<SpriteRenderer>();
            foreach (var sr in new[] { gemaBody, gemaHair })
            {
                sr.transform.SetParent(akar.transform, false);
                sr.sortingOrder = 11;
                sr.flipX = true;
            }
            gemaHair.sortingOrder = 12;
            SetGemaAlpha(0f);
        }

        private void AturSosokGema(float dt)
        {
            if (gemaBody == null) return;
            if (gemaBody.sprite == null && player != null)
            {
                foreach (SpriteRenderer sr in player.GetComponentsInChildren<SpriteRenderer>())
                {
                    if (sr.name == "Body" && sr.sprite != null) gemaBody.sprite = sr.sprite;
                    else if (sr.name == "Hair" && sr.sprite != null) gemaHair.sprite = sr.sprite;
                }
            }
            gemaAlpha = Mathf.MoveTowards(gemaAlpha, gemaAlphaTarget, dt * 1.5f);
            SetGemaAlpha(gemaAlpha);
            float bob = Mathf.Round(Mathf.Sin(Time.time * 2f) * 2f) / 16f;
            gemaBody.transform.parent.position = (Vector3)PosisiGema() + Vector3.up * bob;
        }

        private void SetGemaAlpha(float a)
        {
            if (gemaBody != null) gemaBody.color = new Color(0.25f, 0.18f, 0.36f, a);
            if (gemaHair != null) gemaHair.color = new Color(0.5f, 0.38f, 0.7f, a);
        }

        /// <summary>Bola pikiran gelap 12×12 piksel, digambar di Aseprite (Resources/Efek/Bola_Pikiran_Gema).</summary>
        private static Sprite OrbSprite()
        {
            if (orbSprite == null) orbSprite = AsetGambar.Satu("Efek/Bola_Pikiran_Gema", 16f, new Vector2(0.5f, 0.5f));
            return orbSprite;
        }
    }

    /// <summary>Bola pikiran Gema: menyentuhnya = mati.</summary>
    public class BolaPikiran : MonoBehaviour, IPlayerContact
    {
        public void OnPlayerContact(PlayerController p)
        {
            if (!p.IsDead && !CutscenePlayer.Playing && !StoryUI.IsOpen) p.Die();
        }
    }
}
