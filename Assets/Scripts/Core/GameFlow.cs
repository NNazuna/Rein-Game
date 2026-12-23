using System.Collections.Generic;
using System.Linq;
using Rein.CameraSystem;
using Rein.Level;
using Rein.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Rein.Core
{
    /// <summary>
    /// Alur permainan: pemberitahuan awal, layar judul, menu jeda (Esc / Start), Assist Mode,
    /// transisi gelap saat mati/respawn, kartu judul bab, layar tamat, statistik bermain,
    /// dan penyimpanan progres (bintang + room terakhir) di PlayerPrefs.
    /// Menu bisa dikendalikan dengan keyboard, gamepad, maupun mouse.
    /// </summary>
    public class GameFlow : MonoBehaviour
    {
        private enum Menu { None, Notice, Title, ConfirmNew, Pause, Assist, Ending, Quiz, Credits, HowTo, Tombol, Pengaturan }
        /// <summary>Layar Cara Bermain dibuka dari menu jeda (kembali ke jeda) atau saat mulai baru (lanjut ke cerita).</summary>
        private bool howToFromPause;
        private CaraBermain.Demo[] howToCards = System.Array.Empty<CaraBermain.Demo>();
        private string howToTitle = "Cara Bermain", howToAjak = "";
        private float howToClosedAt = -10f;
        private float bebasSejak = -1f;
        private int howToHalaman;
        private static readonly CaraBermain.Demo[] KartuDasar = { CaraBermain.Demo.Gerak, CaraBermain.Demo.Lompat };

        /// <summary>Isi halaman Kredit di menu judul: (judul kecil?, teks).</summary>
        private static readonly (bool heading, string text)[] CreditLines =
        {
            (true, "Huruf"), (false, "BoldPixels oleh YukiPixels (CC BY-SA 4.0)"),
            (true, "Musik"), (false, "MakotoHiramatsu (North Sea, CC BY 4.0)"),
            (false, "MouthlessGames (Dark/Sad Piano, CC BY 3.0)"),
            (false, "Tcarisland, Alexandr Zhelanov, migfus20, LSAo, Zander Noriega, Extenz, Ruskerdax (Piano theme, CC BY 4.0)"),
            (false, "TAD (Vampire's Piano) · Kistol (Sadness) (CC0)"),
            (true, "Ekspresi & ruang ujian"), (false, "Dibuat di Aseprite dari sprite Rein"),
            (true, "Obor, rumah, pondok, pohon, tunggul, batu, jamur & kantong semar, rumput & bunga hias, petak tanah semua bab, latar pegunungan & layar judul, kios, gapura, arca, prasasti, reruntuhan, blok candi, papan jalur, kucing, petak ruangan, siluet ujian, debu gerak, set kilas balik, halaman catatan & antarmuka ponsel"), (false, "Dibuat di Aseprite"),
            (true, "Efek & suara"), (false, "Kenney · Ecrivain · KanekiZLF · Ylmir · DRAGON-STUDIO (Pixabay)"),
            (false, "Antoinemax (Nature Sounds Pack, CC BY 4.0) · WuxiaScrub · rubberduck · artisticdude (CC0)"),
            (false, "SoundShelfST (Ultimate UI Sound Pack, royalty-free)"),
            (false, "Suara Catatan Rein: suara AI (VoxCPM2, OpenBMB, Apache 2.0)"),
            (true, "Terinspirasi oleh"), (false, "Celeste (Maddy Makes Games)"),
        };

        [SerializeField] private PlayerController player;
        [SerializeField] private CameraFollow2D cameraFollow;
        [SerializeField] private bool showTitleOnStart = true;
        [SerializeField] private float fadeOutTime = 0.22f;
        [SerializeField] private float fadeInTime = 0.3f;
        [Tooltip("Jeda sebelum layar menggelap saat mati, agar ledakan partikel sempat terlihat.")]
        [SerializeField] private float deathFadeDelay = 0.22f;

        [Header("Penelitian")]
        [Tooltip("Kuis pemahaman pre-post. Kuis awal muncul sebelum layar judul (di luar cerita), kuis akhir setelah kredit. " +
                 "Matikan untuk demo tanpa kuis.")]
        [SerializeField] private bool researchQuiz = false;

        [Header("Tampilan menu")]
        [Tooltip("Gambar latar layar judul, pemberitahuan, kredit, dan tamat (diredupkan).")]
        [SerializeField] private Texture2D titleBackground;
        [Tooltip("Bingkai 9-slice di belakang daftar pilihan menu (sama dengan bingkai panel StoryUI).")]
        [SerializeField] private Texture2D menuFrame;
        [SerializeField] private Color menuFrameTint = new(0.32f, 0.34f, 0.46f, 0.92f);

        [Header("Teks")]
        [Tooltip("Ditampilkan sekali setiap gim dibuka, sebelum layar judul.")]
        [SerializeField, TextArea(4, 10)] private string noticeText =
            NoticeDefault;

        /// <summary>Teks pemberitahuan awal (disclaimer) bawaan.</summary>
        public const string NoticeDefault =
            "Gim ini adalah media psikoedukasi tentang kecemasan,\n" +
            "bukan pengganti diagnosis atau penanganan profesional.\n\n" +
            "Jika kamu sering merasa sangat cemas, sedih, atau kewalahan,\n" +
            "ceritakan kepada orang yang kamu percaya atau tenaga profesional seperti psikolog.";
        [SerializeField, TextArea(3, 8)] private string endingMessage = EndingDefault;

        public const string EndingDefault =
            "Terima kasih sudah menemani Rein sampai puncak.\n" +
            "Seperti Rein, kamu tidak harus menghadapi rasa cemas sendirian.";

        /// <summary>Jumlah Kartu Refleksi dalam cerita (untuk ringkasan skor di layar tamat).</summary>
        private const int ReflectionCards = 4;

        private const string StarsKey = "rein.save.stars", RoomKey = "rein.save.room",
            DeathsKey = "rein.stats.deaths", TimeKey = "rein.stats.time";
        private static readonly Dictionary<char, string> ChapterNames = new()
        {
            // Huruf/angka pertama judul room = bab. Room yang belum masuk alur cerita tidak memunculkan kartu.
            ['1'] = "Candi Tua", ['2'] = "Lereng Gema", ['3'] = "Jembatan Kabut", ['4'] = "Tebing dan Puncak",
        };

        /// <summary>Lewati layar judul satu kali (dipakai setelah "Mulai Baru" memuat ulang scene).</summary>
        private static bool skipTitleOnce;
        /// <summary>Pemberitahuan awal cukup sekali per menjalankan gim.</summary>
        private static bool noticeShown;

        public static GameFlow Instance { get; private set; }
        public static bool MenuOpen => Instance != null && Instance.menu != Menu.None;
        /// <summary>HUD disembunyikan di layar penuh (pemberitahuan, judul, tamat).</summary>
        public static bool HudHidden => Instance != null &&
            Instance.menu is Menu.Notice or Menu.Title or Menu.ConfirmNew or Menu.Ending or Menu.Quiz or Menu.Credits or Menu.HowTo;
        /// <summary>True jika input terakhir berasal dari gamepad (untuk petunjuk tombol).</summary>
        public static bool UsingGamepad { get; private set; }
        /// <summary>Diminta oleh UI cerita: dialog/kartu sedang tampil, permainan dijeda.</summary>
        public static bool StoryPaused { get; set; }
        /// <summary>Kartu judul bab sedang tampil (UI lain di tengah atas sebaiknya menunggu).</summary>
        public static bool ChapterCardShowing => Instance != null && Time.unscaledTime - Instance.cardTime < 2.8f;
        /// <summary>Pengali waktu untuk momen gerak lambat (mis. pengenalan dash). 1 = normal.</summary>
        public static float SlowMotion { get; set; } = 1f;
        /// <summary>Dialog atau cutscene sedang berlangsung (HUD & petunjuk tombol disembunyikan).</summary>
        public static bool StoryActive => Rein.Story.StoryUI.IsOpen || Rein.Story.CutscenePlayer.Playing;

        /// <summary>Jumlah kematian sepanjang permainan ini (tersimpan).</summary>
        public int Deaths { get; private set; }
        /// <summary>Waktu bermain (detik, tanpa menu), tersimpan.</summary>
        public float PlayTime { get; private set; }

        private Menu menu;
        private int selected;
        private float menuOpenedAt;
        private float selY = -1f; // posisi sorotan pilihan yang bergerak halus
        private float fade, fadeTarget, fadeDelay;
        private char currentChapter;
        private string cardTitle, cardName;
        private float cardTime = -10f;
        private Room lastRoom;
        /// <summary>Kematian berturut-turut di room yang sedang dimainkan (untuk tawaran Assist Mode).</summary>
        private int deathsThisRoom;
        /// <summary>Room yang tawarannya sudah pernah muncul, supaya tidak berulang.</summary>
        private int totalStars;
        private readonly HashSet<string> savedStars = new();
        private GUIStyle titleStyle, itemStyle, smallStyle, cardStyle, cardNameStyle, bodyStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            skipTitleOnce = false;
            noticeShown = false;
            UsingGamepad = false;
            StoryPaused = false;
            SlowMotion = 1f;
        }

        private void Awake()
        {
            Instance = this;
            StoryPaused = false;
            // Tanpa VSync, batasi 60 FPS agar CPU/baterai laptop peserta tidak terkuras.
            if (QualitySettings.vSyncCount == 0) Application.targetFrameRate = 60;
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (cameraFollow == null) cameraFollow = FindAnyObjectByType<CameraFollow2D>();
            Deaths = PlayerPrefs.GetInt(DeathsKey, 0);
            PlayTime = PlayerPrefs.GetFloat(TimeKey, 0f);
        }

        private void OnEnable()
        {
            MemoryFragment.Collected += OnStarCollected;
            if (player != null) { player.Died += OnDied; player.Respawned += OnRespawned; }
        }

        private void OnDisable()
        {
            MemoryFragment.Collected -= OnStarCollected;
            if (player != null) { player.Died -= OnDied; player.Respawned -= OnRespawned; }
            SaveStats();
            if (menu != Menu.None) Time.timeScale = 1f;
        }

        private void OnApplicationQuit() => SaveStats();

        private void Start()
        {
            // Pulihkan bintang yang sudah didapat.
            foreach (string id in PlayerPrefs.GetString(StarsKey, "").Split('|').Where(s => s.Length > 0)) savedStars.Add(id);
            MemoryFragment[] stars = FindObjectsByType<MemoryFragment>();
            totalStars = stars.Length;
            foreach (MemoryFragment f in stars)
                if (savedStars.Contains(f.Id)) f.RestoreCollected();

            if (!noticeShown) { noticeShown = true; Open(Menu.Notice); }
            else if (showTitleOnStart && !skipTitleOnce) Open(Menu.Title);
            else if (HasSave) WithPreQuiz(Menu.None);
            else WithPreQuiz(Menu.None); // "Mulai Baru": cerita pembuka dulu; tombol dikenalkan saat Rein bisa dikendalikan
            skipTitleOnce = false;
        }

        // ---------------- kuis pemahaman (penelitian) ----------------

        private bool NeedsQuiz(string phase) =>
            researchQuiz && Rein.Story.StoryUI.Instance != null && Rein.Story.StoryContent.Quiz.Count > 0 &&
            !Rein.Story.StoryManager.TryGetQuizScore(phase, out _, out _);

        /// <summary>
        /// Kuis dijalankan di luar cerita (layar hitam, ditandai sebagai bagian penelitian), supaya
        /// saat pemain menekan Mulai yang muncul langsung cerita, dan setelah kredit langsung layar tamat.
        /// </summary>
        private void RunQuiz(string phase, System.Action then)
        {
            Open(Menu.Quiz);
            var step = new Rein.Story.Step { Type = Rein.Story.Step.Kind.Quiz, Id = phase };
            Rein.Story.StoryUI.Instance.PlayBeat("kuis_" + phase, new[] { step }, () => then());
        }

        /// <summary>Buka menu berikutnya, didahului kuis awal bila belum pernah dijawab untuk progres ini.</summary>
        private void WithPreQuiz(Menu next)
        {
            if (NeedsQuiz("pre")) RunQuiz("pre", () => Open(next));
            else Open(next);
        }

        // ---------------- simpanan & statistik ----------------

        private void OnStarCollected(MemoryFragment f)
        {
            if (savedStars.Add(f.Id)) PlayerPrefs.SetString(StarsKey, string.Join("|", savedStars));
        }

        private void SaveStats()
        {
            PlayerPrefs.SetInt(DeathsKey, Deaths);
            PlayerPrefs.SetFloat(TimeKey, PlayTime);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Menulis ringkasan Catatan Rein ke berkas teks supaya bisa dibawa ke sesi konseling
        /// (Arnab, *eco-systemic design*). Hanya memuat materi yang sudah terbuka, tanpa data pribadi.
        /// </summary>
        private void SaveJournal()
        {
            var lessons = Rein.Story.StoryJournal.Opened;
            string path = System.IO.Path.Combine(Application.persistentDataPath, "Catatan_Rein.txt");
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("R E I N  ·  Gema");
            sb.AppendLine("Catatan Rein");
            sb.AppendLine(System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            sb.AppendLine();
            foreach (Rein.Story.Lesson l in lessons)
            {
                sb.AppendLine(l.Title);
                sb.AppendLine(l.Summary);
                if (!string.IsNullOrEmpty(l.TryThis)) sb.AppendLine("Coba ini: " + l.TryThis);
                sb.AppendLine();
            }
            sb.AppendLine("Ini ringkasan materi psikoedukasi, bukan hasil diagnosis.");
            try
            {
                System.IO.File.WriteAllText(path, sb.ToString(), new System.Text.UTF8Encoding(true));
                Debug.Log("GameFlow: Catatan Rein disimpan ke " + path);
                if (Rein.Story.StoryUI.Instance != null)
                    Rein.Story.StoryUI.Instance.Toast("Lokasi: " + LokasiRingkas(path), "Catatan disimpan", "");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("GameFlow: gagal menyimpan Catatan Rein: " + e.Message);
                if (Rein.Story.StoryUI.Instance != null)
                    Rein.Story.StoryUI.Instance.Toast("Catatan gagal disimpan.", "Gagal", "");
            }
        }

        /// <summary>Folder pengguna ditulis ~ dan nama berkas di baris sendiri supaya muat di kotak pemberitahuan.</summary>
        private static string LokasiRingkas(string path)
        {
            string rumah = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
            string dir = System.IO.Path.GetDirectoryName(path) ?? "";
            if (!string.IsNullOrEmpty(rumah) && dir.StartsWith(rumah)) dir = "~" + dir.Substring(rumah.Length);
            return dir + "/\n" + System.IO.Path.GetFileName(path);
        }

        private static bool HasSave => PlayerPrefs.HasKey(RoomKey);

        private void ContinueFromSave()
        {
            Room room = FindObjectsByType<Room>().FirstOrDefault(r => r.name == PlayerPrefs.GetString(RoomKey, ""));
            if (room == null) return;
            player.Teleport(room.SpawnPosition);
            room.Enter(player);
            if (cameraFollow != null) cameraFollow.Snap();
        }

        private static void NewGame()
        {
            PlayerPrefs.DeleteKey(StarsKey);
            PlayerPrefs.DeleteKey(RoomKey);
            PlayerPrefs.DeleteKey(DeathsKey);
            PlayerPrefs.DeleteKey(TimeKey);
            Rein.Story.StoryManager.ResetSave();
            skipTitleOnce = true;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Tampilkan layar tamat (dipanggil oleh <see cref="FinishTrigger"/>).</summary>
        public void ShowEnding()
        {
            if (NeedsQuiz("post")) RunQuiz("post", OpenEnding);
            else OpenEnding();
        }

        private void OpenEnding()
        {
            SaveStats();
            var (firstTry, answered) = Rein.Story.StoryManager.ReflectionScore();
            GameAudio.Play("uiSelect");
            Open(Menu.Ending);
        }

        private static string QuizText(string phase) =>
            Rein.Story.StoryManager.TryGetQuizScore(phase, out int score, out int total) ? $"{score}/{total}" : "-";

        /// <summary>Cerita sudah ditamatkan (bab 5 = epilog).</summary>
        private static bool Finished => Rein.Story.StoryManager.Chapter >= 5;

        // ---------------- transisi & kartu bab ----------------

        private void OnDied()
        {
            fadeDelay = deathFadeDelay;
            Deaths++;
            deathsThisRoom++;
        }

        private void OnRespawned() { fadeDelay = 0f; fadeTarget = 0f; }

        private void Update()
        {
            if (fadeDelay > 0f) { fadeDelay -= Time.unscaledDeltaTime; if (fadeDelay <= 0f && player.IsDead) fadeTarget = 1f; }
            float speed = fadeTarget > fade ? 1f / fadeOutTime : 1f / fadeInTime;
            fade = Mathf.MoveTowards(fade, fadeTarget, Time.unscaledDeltaTime * speed);

            ApplyAssist();
            if (menu == Menu.None) PlayTime += Time.unscaledDeltaTime;
            PeriksaKemampuanBaru();

            Room room = Room.Current;
            // Room dicatat & kartu bab ditampilkan hanya saat sedang bermain (bukan di layar judul).
            if (room != null && room != lastRoom && !HudHidden)
            {
                lastRoom = room;
                deathsThisRoom = 0; // penghitung tawaran bantuan mulai dari nol di room baru
                // Ruang kilas balik (judul "Kenangan · …") tidak disimpan: lanjut permainan selalu di dunia nyata.
                if (!room.Title.StartsWith("Kenangan")) PlayerPrefs.SetString(RoomKey, room.name);
                SaveStats();
                char ch = room.Title.Length > 0 ? room.Title[0] : '?';
                if (ch != currentChapter && ChapterNames.ContainsKey(ch))
                {
                    currentChapter = ch;
                    cardTitle = "BAB " + ch;
                    cardName = ChapterNames.TryGetValue(ch, out string n) ? n : "";
                    cardTime = Time.unscaledTime;
                }
            }

            HandleMenuInput();
        }

        private void ApplyAssist()
        {
            if (menu == Menu.None) Time.timeScale = StoryPaused ? 0f : AssistSettings.GameSpeed * SlowMotion;
            if (player == null) return;
            player.InfiniteDashes = AssistSettings.InfiniteDash;
            player.InfiniteStamina = AssistSettings.InfiniteStamina;
            // Selama adegan atau dialog, Rein tidak bisa mati (batu longsor, bola Gema, duri). Kematian di tengah
            // adegan dulu membuat dialog hilang dan cerita macet.
            player.Invincible = AssistSettings.Invincible || Rein.Story.CutscenePlayer.Playing || Rein.Story.StoryUI.IsOpen;
        }

        // ---------------- menu ----------------

        private (string id, string label)[] Items()
        {
            switch (menu)
            {
                case Menu.Title:
                    // Setelah tamat tidak ada yang bisa dilanjutkan: tawarkan main lagi dari awal.
                    if (HasSave && Finished)
                        return new[] { ("new", "Main lagi dari awal"), ("tombol", "Atur tombol"), ("pengaturan", "Pengaturan"), ("credits", "Kredit"), ("quit", "Keluar") };
                    return HasSave
                        ? new[] { ("continue", "Lanjutkan"), ("new", "Mulai Baru"), ("tombol", "Atur tombol"), ("pengaturan", "Pengaturan"), ("credits", "Kredit"), ("quit", "Keluar") }
                        : new[] { ("start", "Mulai"), ("tombol", "Atur tombol"), ("pengaturan", "Pengaturan"), ("credits", "Kredit"), ("quit", "Keluar") };
                case Menu.Credits:
                    return new[] { ("closeCredits", "Kembali") };
                case Menu.ConfirmNew:
                    return new[] { ("cancelNew", "Tidak, kembali"), ("confirmNew", "Ya, hapus & mulai baru") };
                case Menu.Pause:
                    return new[]
                    {
                        ("resume", "Lanjutkan"), ("howto", "Cara bermain"), ("tombol", "Atur tombol"), ("retry", "Ulangi dari titik cek"),
                        ("sfx", $"Efek suara  ◀ {Mathf.RoundToInt(GameAudio.SfxVolume * 100)}% ▶"),
                        ("music", $"Musik  ◀ {Mathf.RoundToInt(GameAudio.MusicVolume * 100)}% ▶"),
                        ("layar", "Tampilan:  " + (Screen.fullScreenMode == FullScreenMode.Windowed ? "Jendela" : "Layar penuh")),
                        ("simpan", "Simpan Catatan"),
                        ("toTitle", "Kembali ke judul"), ("quit", "Keluar"),
                    };
                case Menu.Assist:
                    return new[]
                    {
                        ("speed", $"Kecepatan permainan  ◀ {Mathf.RoundToInt(AssistSettings.GameSpeed * 100)}% ▶"),
                        ("dash", "Dash tanpa batas:  " + OnOff(AssistSettings.InfiniteDash)),
                        ("stamina", "Stamina tanpa batas:  " + OnOff(AssistSettings.InfiniteStamina)),
                        ("invincible", "Kebal duri & jurang:  " + OnOff(AssistSettings.Invincible)),
                        ("back", "Kembali"),
                    };
                case Menu.Ending:
                    return new[] { ("toTitle", "Kembali ke judul"), ("quit", "Keluar") };
                case Menu.Pengaturan:
                    return new[]
                    {
                        ("sfx", $"Efek suara  ◀ {Mathf.RoundToInt(GameAudio.SfxVolume * 100)}% ▶"),
                        ("music", $"Musik  ◀ {Mathf.RoundToInt(GameAudio.MusicVolume * 100)}% ▶"),
                        ("layar", "Tampilan:  " + (Screen.fullScreenMode == FullScreenMode.Windowed ? "Jendela" : "Layar penuh")),
                        ("pBack", "Kembali"),
                    };
                case Menu.Tombol:
                {
                    var daftar = new List<(string, string)>();
                    for (int i = 0; i < TombolPilihan.NamaAksi.Length; i++)
                    {
                        string nilai = i == menungguAksi ? "tekan tombol baru..." : TombolPilihan.Label((TombolPilihan.Aksi)i);
                        daftar.Add(("t:" + i, $"{TombolPilihan.NamaAksi[i]}   [ {nilai} ]"));
                    }
                    daftar.Add(("tReset", "Kembalikan tombol bawaan"));
                    daftar.Add(("tBack", "Kembali"));
                    return daftar.ToArray();
                }
                default:
                    return System.Array.Empty<(string, string)>();
            }
        }

        private static string OnOff(bool on) => on ? "Aktif" : "Nonaktif";

        private void Open(Menu m)
        {
            if (m == Menu.HowTo && menu != Menu.HowTo) howToHalaman = 0;
            menu = m;
            selected = 0;
            menuOpenedAt = Time.unscaledTime;
            Time.timeScale = m == Menu.None && !StoryPaused ? AssistSettings.GameSpeed : 0f;
            if (m == Menu.None) PlayerInputHandler.BlockedUntilFrame = Time.frameCount + 2;
            if (m == Menu.Pause) SaveStats();
        }

        /// <summary>Sama seperti menekan tombol di layar pemberitahuan awal (untuk pengujian otomatis).</summary>
        public void TestDismissNotice()
        {
            if (menu == Menu.Notice) WithPreQuiz(showTitleOnStart ? Menu.Title : Menu.None);
        }

        /// <summary>Buka layar Cara Bermain seperti dari menu jeda (untuk pengujian otomatis dan tangkapan layar).</summary>
        public void TestOpenHowTo(bool semua = true, int halaman = 0)
        {
            howToFromPause = true;
            howToCards = semua ? (CaraBermain.Demo[])System.Enum.GetValues(typeof(CaraBermain.Demo)) : KartuDikenal();
            howToTitle = "Cara Bermain";
            howToAjak = "Tekan Enter atau Spasi untuk kembali";
            Open(Menu.HowTo);
            howToHalaman = halaman;
        }

        // ---------------- pengenalan mekanik sedikit demi sedikit ----------------

        private static string FlagKenal(CaraBermain.Demo d) => "kenal:" + d;

        /// <summary>Kartu dasar ditambah semua kemampuan yang sudah dikenalkan (untuk menu jeda).</summary>
        private static CaraBermain.Demo[] KartuDikenal() =>
            ((CaraBermain.Demo[])System.Enum.GetValues(typeof(CaraBermain.Demo)))
            .Where(d => KartuDasar.Contains(d) || Rein.Story.StoryManager.HasFlag(FlagKenal(d))).ToArray();

        /// <summary>
        /// Tempat asal setiap kartu: room tempat mekaniknya pertama kali dibutuhkan, dan flag cerita yang harus ada
        /// lebih dulu. Kartu hanya muncul di room asalnya, satu kali, sebelum pemain berlatih mekanik itu.
        /// </summary>
        private static (string room, string flag) Asal(CaraBermain.Demo d)
        {
            switch (d)
            {
                case CaraBermain.Demo.Gerak: return ("Halte", "done:pembuka");          // setelah adegan pembuka
                case CaraBermain.Demo.Lompat: return ("Prolog1", "");                    // Gerbang Candi
                case CaraBermain.Demo.Panjat: return ("Prolog2", "");                    // Dinding Lumut
                case CaraBermain.Demo.Licin: return ("Prolog2", "");                     // bersama Memanjat: dinding biru tidak bisa dipanjat
                case CaraBermain.Demo.Dash: return ("Prolog3", "dash_dibuka");           // setelah pengenalan dash
                case CaraBermain.Demo.Pasak: return ("Room1", "done:b1_pasak");          // sebelum latihan pasak pertama
                case CaraBermain.Demo.Cincin: return ("Room1", "tut:tut_pasak1");        // setelah latihan pasak, sebelum cincin
                case CaraBermain.Demo.Lanjutan: return ("Room2", "pasak_dibuka");        // sebelum latihan pasak di udara
                case CaraBermain.Demo.PindahPasak: return ("Room3", "pasak_dibuka");     // sebelum latihan memindahkan pasak
                case CaraBermain.Demo.BlokPasak: return ("Hutan1", "");                  // blok hijau dan jingga pertama
                case CaraBermain.Demo.Napas: return ("F2", "");                          // zona panik pertama tanpa Bagas
                default: return ("", "");
            }
        }

        /// <summary>Kartu yang harus dibaca dulu sebelum panel latihan ini dimulai.</summary>
        private static CaraBermain.Demo? KartuTutorial(string tutorialId) => tutorialId switch
        {
            "tut_pasak1" => CaraBermain.Demo.Pasak,
            "tut_pasak2" => CaraBermain.Demo.Lanjutan,
            "tut_pasak3" => CaraBermain.Demo.PindahPasak,
            _ => null,
        };

        /// <summary>True bila kartu pengenalan mekanik ini sudah pernah ditampilkan.</summary>
        public static bool SudahKenal(CaraBermain.Demo d) => Rein.Story.StoryManager.HasFlag(FlagKenal(d));

        /// <summary>True bila panel latihan harus menunggu kartu pengenalannya dibaca lebih dulu.</summary>
        public static bool TutorialMenungguKartu(string tutorialId)
        {
            CaraBermain.Demo? d = KartuTutorial(tutorialId);
            return d.HasValue && !Rein.Story.StoryManager.HasFlag(FlagKenal(d.Value));
        }

        /// <summary>Urutan perjalanan room (sama dengan aturan titik cek): kiri lebih awal, lalu bawah lebih awal.</summary>
        private static int BandingRoom(Room a, Room b)
        {
            Rect ra = a.Bounds, rb = b.Bounds;
            if (!Mathf.Approximately(ra.xMin, rb.xMin)) return ra.xMin.CompareTo(rb.xMin);
            return ra.yMin.CompareTo(rb.yMin);
        }

        /// <summary>
        /// Munculkan kartu "Kemampuan baru" di room asalnya, hanya ketika pemain sedang bebas bergerak (tidak ada
        /// dialog, adegan, atau kematian, dan Rein berdiri di tanah). Kartu yang room asalnya sudah terlewati
        /// (simpanan lama) dicatat diam-diam supaya tidak menumpuk di depan pemain.
        /// </summary>
        private void PeriksaKemampuanBaru()
        {
            if (menu != Menu.None || StoryActive || StoryPaused || player == null || player.IsDead || !player.OnGround) { bebasSejak = -1f; return; }
            if (Time.unscaledTime - howToClosedAt < 1f || Rein.Story.StoryUI.Instance == null) return;
            // Jangan menabrak cerita: tunggu sampai kartu judul bab, gerak lambat pengenalan dash, serangan panik,
            // latihan napas, dan bisikan selesai, lalu beri jeda 1 detik setelah Rein bebas bergerak.
            bool sibuk = ChapterCardShowing || SlowMotion < 0.99f || Rein.Story.ZonaPanik.SedangPanik ||
                         Rein.Story.BreathingMiniGame.Running || Rein.Story.StoryUI.Instance.SedangBerbisik ||
                         Rein.Story.GemaChaser.SedangMengejar || Rein.Story.SeranganGema.SedangBertarung ||
                         Rein.Story.StoryUI.Instance.TutorialBerjalan || Rein.Story.StoryUI.Instance.AksiTampil;
            if (sibuk) { bebasSejak = -1f; return; }
            if (bebasSejak < 0f) { bebasSejak = Time.unscaledTime; return; }
            if (Time.unscaledTime - bebasSejak < 1f) return;
            Room kini = Room.Current;
            if (kini == null || string.IsNullOrEmpty(kini.Zone)) return;   // ruang kenangan dan konseling diatur cerita

            var semuaRoom = FindObjectsByType<Room>();
            var baru = new List<CaraBermain.Demo>();
            foreach (CaraBermain.Demo d in System.Enum.GetValues(typeof(CaraBermain.Demo)))
            {
                if (Rein.Story.StoryManager.HasFlag(FlagKenal(d))) continue;
                var (namaAsal, flag) = Asal(d);
                Room asal = semuaRoom.FirstOrDefault(r => r.name == namaAsal);
                if (asal == null) continue;
                int urutan = BandingRoom(kini, asal);
                if (urutan > 0) { Rein.Story.StoryManager.SetFlag(FlagKenal(d)); continue; }   // sudah terlewat
                if (urutan == 0 && (flag == "" || Rein.Story.StoryManager.HasFlag(flag))) baru.Add(d);
            }
            if (baru.Count == 0) return;
            foreach (var d in baru) Rein.Story.StoryManager.SetFlag(FlagKenal(d));
            howToFromPause = false;
            howToCards = baru.ToArray();
            howToTitle = "Kemampuan baru";
            howToAjak = "Tekan Enter atau Spasi untuk melanjutkan";
            GameAudio.Play("starTouch");
            Open(Menu.HowTo);
        }

        /// <summary>Tutup semua menu (dipakai juga oleh pengujian otomatis).</summary>
        public void CloseMenus() => Open(Menu.None);

        /// <summary>Buka menu jeda (sama seperti menekan Esc).</summary>
        public void OpenPause()
        {
            if (menu == Menu.None && !player.IsDead) { Open(Menu.Pause);  }
        }

        private struct MenuInput
        {
            public int move, side;
            public bool confirm, back, pause, any;
        }

        private static MenuInput ReadMenuInput()
        {
            var r = new MenuInput();
            var kb = Keyboard.current;
            var gp = Gamepad.current;
            bool kbAny = false, gpAny = false;

            if (kb != null)
            {
                r.move += (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame ? 1 : 0)
                        - (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame ? 1 : 0);
                r.side += (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame ? 1 : 0)
                        - (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame ? 1 : 0);
                r.confirm |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                             kb.spaceKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame;
                r.back |= kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame;
                r.pause |= kb.escapeKey.wasPressedThisFrame;
                kbAny = kb.anyKey.wasPressedThisFrame;
            }
            if (gp != null)
            {
                r.move += (gp.dpad.down.wasPressedThisFrame || gp.leftStick.down.wasPressedThisFrame ? 1 : 0)
                        - (gp.dpad.up.wasPressedThisFrame || gp.leftStick.up.wasPressedThisFrame ? 1 : 0);
                r.side += (gp.dpad.right.wasPressedThisFrame || gp.leftStick.right.wasPressedThisFrame ? 1 : 0)
                        - (gp.dpad.left.wasPressedThisFrame || gp.leftStick.left.wasPressedThisFrame ? 1 : 0);
                r.confirm |= gp.buttonSouth.wasPressedThisFrame;
                r.back |= gp.buttonEast.wasPressedThisFrame;
                r.pause |= gp.startButton.wasPressedThisFrame;
                gpAny = gp.buttonSouth.wasPressedThisFrame || gp.buttonEast.wasPressedThisFrame ||
                        gp.buttonWest.wasPressedThisFrame || gp.buttonNorth.wasPressedThisFrame ||
                        gp.startButton.wasPressedThisFrame || gp.leftShoulder.wasPressedThisFrame ||
                        gp.rightShoulder.wasPressedThisFrame || gp.leftStick.ReadValue().sqrMagnitude > 0.25f ||
                        gp.dpad.ReadValue().sqrMagnitude > 0.25f;
            }

            if (gpAny) UsingGamepad = true;
            else if (kbAny) UsingGamepad = false;
            r.move = System.Math.Sign(r.move);
            r.side = System.Math.Sign(r.side);
            r.any = kbAny || gpAny && !(gp.leftStick.ReadValue().sqrMagnitude > 0.25f) ||
                    (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
            return r;
        }

        private void HandleMenuInput()
        {
            if (menu == Menu.Tombol && menungguAksi >= 0) { TangkapTombolBaru(); return; }
            MenuInput input = ReadMenuInput();

            switch (menu)
            {
                case Menu.None:
                    // Selama dialog/cutscene, Esc dipakai untuk melewati adegan yang sudah pernah dilihat.
                    if (input.pause && !player.IsDead && !StoryActive) { OpenPause(); GameAudio.Play("uiSelect"); }
                    return;
                case Menu.Notice:
                    // Tahan sebentar supaya pemberitahuan tidak terlewat karena tombol yang tertekan.
                    if (input.any && Time.unscaledTime - menuOpenedAt > 1.2f)
                    {
                        GameAudio.Play("uiSelect");
                        WithPreQuiz(showTitleOnStart ? Menu.Title : Menu.None);
                    }
                    return;
                case Menu.Quiz:
                    return; // kuis dikendalikan oleh StoryUI
                case Menu.HowTo:
                    if (input.side != 0 && howToCards.Length > 8)
                    {
                        int jumlah = (howToCards.Length + 7) / 8;
                        howToHalaman = (howToHalaman + input.side + jumlah) % jumlah;
                        GameAudio.Play("uiMove");
                    }
                    // Ditahan sebentar agar layar tidak terlewat karena tombol Mulai yang masih tertekan.
                    if ((input.confirm || input.back) && Time.unscaledTime - menuOpenedAt > 1.5f)
                    {
                        GameAudio.Play("uiSelect");
                        if (howToFromPause) { Open(Menu.Pause); selected = 1; }
                        else Open(Menu.None);
                        howToFromPause = false;
                        howToClosedAt = Time.unscaledTime;
                    }
                    return;
                case Menu.Pause when input.back || input.pause:
                    Resume();
                    return;
                case Menu.Assist when input.back:
                    Open(Menu.Pause);
                    selected = 2;
                    GameAudio.Play("uiMove");
                    return;
                case Menu.ConfirmNew when input.back:
                    Open(Menu.Title);
                    selected = Finished ? 0 : 1;
                    GameAudio.Play("uiMove");
                    return;
                case Menu.Credits when input.back:
                    CloseCredits();
                    GameAudio.Play("uiMove");
                    return;
                case Menu.Pengaturan when input.back:
                    TutupPengaturan();
                    GameAudio.Play("uiMove");
                    return;
                case Menu.Tombol when input.back:
                    TutupAturTombol();
                    GameAudio.Play("uiMove");
                    return;
            }

            var items = Items();
            if (items.Length == 0) return;
            if (input.move != 0) { selected = (selected + input.move + items.Length) % items.Length; GameAudio.Play("uiMove"); }
            if (input.side != 0) Adjust(items[selected].id, input.side);
            if (input.confirm) Choose(items[selected].id);
        }

        // ---------------- atur tombol ----------------

        private Menu tombolDari = Menu.Title;
        private int menungguAksi = -1;
        private float menungguSejak;

        /// <summary>Menunggu pemain menekan tombol baru untuk aksi yang dipilih. Esc membatalkan.</summary>
        private void TangkapTombolBaru()
        {
            var kb = Keyboard.current;
            if (kb == null || Time.unscaledTime - menungguSejak < 0.2f) return;
            if (kb.escapeKey.wasPressedThisFrame) { menungguAksi = -1; GameAudio.Play("uiMove"); return; }
            foreach (var k in kb.allKeys)
            {
                if (k == null || !k.wasPressedThisFrame || TombolPilihan.Ditolak(k.keyCode)) continue;
                TombolPilihan.Set((TombolPilihan.Aksi)menungguAksi, k.keyCode);
                menungguAksi = -1;
                GameAudio.Play("uiSelect");
                PlayerInputHandler.BlockedUntilFrame = Time.frameCount + 2;
                return;
            }
        }

        /// <summary>Pengaturan suara dan tampilan dari layar judul; kembali ke judul dengan pilihan tetap di "Pengaturan".</summary>
        private void TutupPengaturan()
        {
            Open(Menu.Title);
            selected = System.Array.FindIndex(Items(), it => it.id == "pengaturan");
        }

        private void TutupAturTombol()
        {
            menungguAksi = -1;
            Menu kembali = tombolDari;
            Open(kembali);
            selected = System.Array.FindIndex(Items(), it => it.id == "tombol");
        }

        /// <summary>Kembali ke menu judul dengan pilihan tetap di "Kredit".</summary>
        private void CloseCredits()
        {
            Open(Menu.Title);
            selected = System.Array.FindIndex(Items(), it => it.id == "credits");
        }

        private void Resume()
        {
            Open(Menu.None);
        }

        /// <summary>Kiri/kanan pada item yang punya nilai (volume, kecepatan, toggle).</summary>
        private void Adjust(string id, int dir)
        {
            switch (id)
            {
                case "sfx": GameAudio.SetVolumes(GameAudio.SfxVolume + dir * 0.1f, GameAudio.MusicVolume); break;
                case "music": GameAudio.SetVolumes(GameAudio.SfxVolume, GameAudio.MusicVolume + dir * 0.1f); break;
                case "speed": AssistSettings.StepSpeed(dir); break;
                case "dash": AssistSettings.ToggleInfiniteDash(); break;
                case "stamina": AssistSettings.ToggleInfiniteStamina(); break;
                case "invincible": AssistSettings.ToggleInvincible(); break;
                case "layar": ToggleFullscreen(); break;
                default: return;
            }
            GameAudio.Play("uiMove");
        }

        /// <summary>Berpindah antara layar penuh dan jendela 1280×720; pilihan disimpan oleh Unity.</summary>
        private static void ToggleFullscreen()
        {
            if (Screen.fullScreenMode == FullScreenMode.Windowed)
            {
                var r = Screen.currentResolution;
                Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
            }
            else Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
        }

        private void Choose(string id)
        {
            GameAudio.Play("uiSelect");
            switch (id)
            {
                case "start":
                    Open(Menu.None);
                    break;
                case "tombol":
                    tombolDari = menu;
                    Open(Menu.Tombol);
                    break;
                case "pengaturan":
                    Open(Menu.Pengaturan);
                    break;
                case "pBack":
                    TutupPengaturan();
                    break;
                case "tReset":
                    TombolPilihan.KembalikanBawaan();
                    break;
                case "tBack":
                    TutupAturTombol();
                    break;
                case var t when t.StartsWith("t:"):
                    menungguAksi = int.Parse(t.Substring(2));
                    menungguSejak = Time.unscaledTime;
                    break;
                case "howto":
                    howToFromPause = true;
                    howToCards = KartuDikenal();
                    howToTitle = "Cara Bermain";
                    howToAjak = "Tekan Enter atau Spasi untuk kembali";
                    Open(Menu.HowTo);
                    break;
                case "continue":
                    ContinueFromSave();
                    Open(Menu.None);
                    break;
                case "new":
                    Open(Menu.ConfirmNew);
                    break;
                case "cancelNew":
                    Open(Menu.Title);
                    selected = Finished ? 0 : 1;
                    break;
                case "credits":
                    Open(Menu.Credits);
                    break;
                case "closeCredits":
                    CloseCredits();
                    break;
                case "confirmNew":
                    NewGame();
                    break;
                case "resume":
                    Resume();
                    break;
                case "retry":
                    Open(Menu.None);
                    player.Die(force: true);
                    break;
                case "assist":
                    Open(Menu.Assist);
                    break;
                case "simpan":
                    SaveJournal();
                    break;
                case "back":
                    Open(Menu.Pause);
                    selected = 2;
                    break;
                case "toTitle":
                    SaveStats();
                    Time.timeScale = 1f;
                    SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                    break;
                case "quit":
                    SaveStats();
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
                default:
                    Adjust(id, 1);
                    break;
            }
        }

        private static string FormatTime(float seconds)
        {
            int s = Mathf.FloorToInt(seconds);
            return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
        }

        // ---------------- tampilan ----------------

        private void OnGUI()
        {
            GUI.depth = -10; // selalu di atas HUD & petunjuk tombol
            ReinFont.Apply();
            EnsureStyles();
            float s = Screen.height / 540f;

            if (fade > 0.001f) DeathWipe(fade);

            float age = Time.unscaledTime - cardTime;
            if (menu == Menu.None && age < 2.8f)
            {
                float a = Mathf.Clamp01(age / 0.3f) * Mathf.Clamp01((2.8f - age) / 0.6f);
                GUI.color = new Color(1f, 1f, 1f, a);
                cardStyle.fontSize = ReinFont.Px(16 * s);
                cardNameStyle.fontSize = ReinFont.Px(32 * s);
                // Pita gelap tipis dan garis emas yang memanjang, seperti kartu judul bab pada gim jadi.
                float cy = Screen.height * 0.12f;
                float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 0.6f));
                Fill(new Rect(0, cy - 10 * s, Screen.width, 96 * s), new Color(0f, 0f, 0f, 0.35f * a));
                float lw = 220 * s * grow;
                Fill(new Rect((Screen.width - lw) * 0.5f, cy + 76 * s, lw, Mathf.Max(1f, 2 * s)), new Color(1f, 0.88f, 0.54f, a));
                ShadowLabel(new Rect(0, cy, Screen.width, 30 * s), cardTitle, cardStyle, s, a, new Color(1f, 0.88f, 0.54f));
                ShadowLabel(new Rect(0, cy + 26 * s - (1f - grow) * 6 * s, Screen.width, 50 * s), cardName, cardNameStyle, s, a);
                GUI.color = Color.white;
            }

            if (menu is Menu.None or Menu.Quiz) return; // kuis digambar oleh StoryUI
            if (menu == Menu.HowTo) { CaraBermain.Latar = titleBackground; CaraBermain.Draw(howToTitle, howToCards, howToAjak, Time.unscaledTime - menuOpenedAt, howToHalaman); return; }
            float openA = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - menuOpenedAt) / 0.25f));

            bool fullScreen = menu is Menu.Notice or Menu.Title or Menu.ConfirmNew or Menu.Ending or Menu.Credits;
            if (fullScreen && titleBackground != null)
            {
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), titleBackground, ScaleMode.ScaleAndCrop);
                Fill(new Color(0.04f, 0.04f, 0.09f, menu == Menu.Title ? 0.45f : 0.72f));
            }
            else Fill(fullScreen ? new Color(0.05f, 0.05f, 0.1f, 1f) : new Color(0.02f, 0.02f, 0.05f, 0.7f * openA));
            if (menu == Menu.Title) Vignette(s);
            smallStyle.fontSize = ReinFont.Px(13 * s);
            bodyStyle.fontSize = ReinFont.Px(17 * s);

            if (menu == Menu.Notice)
            {
                titleStyle.fontSize = ReinFont.Px(30 * s);
                GUI.Label(new Rect(0, Screen.height * 0.16f, Screen.width, 50 * s), "Sebelum bermain", titleStyle);
                float w = Mathf.Min(Screen.width - 40f, 760f * s);
                // Baris baru tunggal diganti spasi agar teks dibungkus rapi sesuai lebar layar (paragraf tetap terpisah).
                string notice = noticeText.Replace("\r", "").Replace("\n\n", "\u0001").Replace("\n", " ").Replace("\u0001", "\n\n");
                float na = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - menuOpenedAt) / 0.6f));
                Fill(new Rect((Screen.width - w) * 0.5f - 24 * s, Screen.height * 0.16f + 56 * s, w + 48 * s, 200 * s), new Color(0f, 0f, 0f, 0.35f * na));
                Fill(new Rect((Screen.width - 160 * s) * 0.5f, Screen.height * 0.16f + 48 * s, 160 * s, Mathf.Max(1f, 2 * s)), new Color(1f, 0.88f, 0.54f, na));
                GUI.color = new Color(1f, 1f, 1f, na);
                GUI.Label(new Rect((Screen.width - w) * 0.5f, Screen.height * 0.16f + 70 * s, w, 220 * s), notice, bodyStyle);
                GUI.color = Color.white;
                if (Time.unscaledTime - menuOpenedAt > 1.2f)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.82f + Mathf.Sin(Time.unscaledTime * 3f) * 0.18f);
                    GUI.Label(new Rect(0, Screen.height - 60 * s, Screen.width, 24 * s), "Tekan tombol apa saja untuk melanjutkan", smallStyle);
                    GUI.color = Color.white;
                }
                return;
            }

            float y;
            if (menu == Menu.Ending)
            {
                y = DrawEnding(s);
            }
            else if (menu == Menu.Credits)
            {
                y = DrawCredits(s);
            }
            else
            {
                y = Screen.height * (fullScreen ? 0.22f : menu == Menu.Pause ? 0.07f : menu == Menu.Tombol ? 0.02f : 0.2f);
                titleStyle.fontSize = ReinFont.Px((fullScreen ? 64 : 36) * s);
                string title = menu switch
                {
                    Menu.Title => "R E I N",
                    Menu.ConfirmNew => "Mulai baru?",
                    Menu.Assist => "Bantuan bermain",
                    Menu.Tombol => "Atur tombol",
                    Menu.Pengaturan => "Pengaturan",
                    _ => "Jeda",
                };
                if (menu == Menu.ConfirmNew) titleStyle.fontSize = ReinFont.Px(36 * s);
                float bob = menu == Menu.Title ? Mathf.Sin(Time.unscaledTime * 1.2f) * 3f * s : 0f;
                ShadowLabel(new Rect(0, y + bob - (1f - openA) * 10 * s, Screen.width, 80 * s), title, titleStyle, s, openA);
                y += (menu == Menu.Tombol ? 70 : 90) * s;   // daftar tombol panjang: judul dirapatkan

                string subtitle = menu switch
                {
                    Menu.ConfirmNew => "Semua bintang dan progres akan dihapus.",
                    Menu.Assist => "Mainkan Rein dengan caramu sendiri. Meminta bantuan itu tidak apa-apa.",
                    Menu.Tombol => menungguAksi >= 0 ? "Tekan tombol yang ingin dipakai. Esc untuk batal."
                                                       : "Pilih aksi, tekan Enter, lalu tekan tombol yang kamu inginkan.",
                    _ => null,
                };
                if (subtitle != null)
                {
                    Color sc = menu == Menu.Title ? new Color(1f, 0.88f, 0.54f) : Color.white;
                    GUI.color = new Color(sc.r, sc.g, sc.b, openA);
                    GUI.Label(new Rect(0, y - 20 * s, Screen.width, 24 * s), subtitle, smallStyle);
                    GUI.color = Color.white;
                    y += 20 * s;
                }
            }

            // LM-GM *Progress*: pemain melihat sudah berapa catatan yang terbuka (tanpa membocorkan judul).
            if (menu == Menu.Pause)
            {
                var (_, notes) = Rein.Story.StoryManager.ReflectionScore();
                smallStyle.fontSize = ReinFont.Px(15 * s);
                GUI.color = new Color(1f, 0.88f, 0.54f);
                GUI.Label(new Rect(0, y - 8 * s, Screen.width, 24 * s), $"Catatan Rein   {notes} / {ReflectionCards}", smallStyle);
                GUI.color = Color.white;
                y += 22 * s;
            }

            var items = Items();
            itemStyle.fontSize = ReinFont.Px(20 * s);
            float frameW = (menu is Menu.Pause or Menu.Assist or Menu.Tombol or Menu.Pengaturan ? 460f : 340f) * s;
            // Layar judul tanpa kotak (lebih bersih); menu lain tetap berbingkai.
            if (menu != Menu.Title)
                MenuFrame(new Rect((Screen.width - frameW) * 0.5f, y - 4 * s, frameW, items.Length * 34 * s + 14 * s), s);
            // Sorotan pilihan meluncur halus ke baris yang dipilih.
            float targetY = y + selected * 34 * s;
            if (Event.current.type == EventType.Repaint)
                selY = selY < 0f || Mathf.Abs(selY - targetY) > 400 * s ? targetY : Mathf.Lerp(selY, targetY, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            if (items.Length > 0)
            {
                float hw = frameW - 24 * s;
                Fill(new Rect((Screen.width - hw) * 0.5f, selY + 2 * s, hw, 28 * s), new Color(1f, 0.88f, 0.54f, 0.16f * openA));
                Fill(new Rect((Screen.width - hw) * 0.5f, selY + 2 * s, 3 * s, 28 * s), new Color(1f, 0.88f, 0.54f, 0.9f * openA));
            }
            for (int i = 0; i < items.Length; i++)
            {
                var r = new Rect(0, y + i * 34 * s, Screen.width, 32 * s);
                bool sel = i == selected;
                Color ic = sel ? new Color(1f, 0.88f, 0.54f) : new Color(0.8f, 0.82f, 0.9f);
                ShadowLabel(new Rect(r.x + (1f - openA) * 20 * s * (i % 2 == 0 ? 1 : -1), r.y, r.width, r.height), items[i].label, itemStyle, s, openA, ic);
                if (Event.current.type == EventType.MouseMove && r.Contains(Event.current.mousePosition) && selected != i)
                {
                    selected = i;
                    GameAudio.Play("uiMove");
                }
                if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition))
                {
                    selected = i;
                    Choose(items[i].id);
                }
            }
            GUI.color = Color.white;
            if (menu == Menu.Title)
            {
                GUI.Label(new Rect(0, Screen.height - 72 * s, Screen.width, 24 * s),
                    "Media psikoedukasi, bukan pengganti diagnosis atau penanganan profesional.", smallStyle);
                GUI.Label(new Rect(Screen.width - 110 * s, Screen.height - 30 * s, 100 * s, 24 * s), "v" + Application.version, smallStyle);
            }
            GUI.Label(new Rect(0, Screen.height - 40 * s, Screen.width, 24 * s), FooterHint(), smallStyle);
        }

        private float DrawEnding(float s)
        {
            // Setiap bagian muncul bergiliran supaya layar tamat terasa tenang, tidak langsung penuh.
            float t = Time.unscaledTime - menuOpenedAt;
            float A(float start) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - start) / 0.8f));
            float y = Screen.height * 0.1f;
            cardStyle.fontSize = ReinFont.Px(16 * s);
            ShadowLabel(new Rect(0, y, Screen.width, 30 * s), "TAMAT", cardStyle, s, A(0f), new Color(1f, 0.88f, 0.54f));
            titleStyle.fontSize = ReinFont.Px(40 * s);
            ShadowLabel(new Rect(0, y + 26 * s, Screen.width, 60 * s), "Kamu sampai di puncak.", titleStyle, s, A(0.5f));
            float lw = 240 * s * A(0.8f);
            Fill(new Rect((Screen.width - lw) * 0.5f, y + 88 * s, lw, Mathf.Max(1f, 2 * s)), new Color(1f, 0.88f, 0.54f, A(0.8f)));
            y += 100 * s;

            float w = Mathf.Min(Screen.width - 40f, 720f * s);
            GUI.color = new Color(1f, 1f, 1f, A(1.4f));
            GUI.Label(new Rect((Screen.width - w) * 0.5f, y, w, 70 * s), endingMessage, bodyStyle);
            GUI.color = Color.white;
            y += 90 * s;

            string deaths = Deaths == 0
                ? "Tidak sekali pun jatuh!"
                : $"Jatuh {Deaths} kali, dan bangkit lagi {Deaths} kali.";
            var (firstTry, answered) = Rein.Story.StoryManager.ReflectionScore();
            string quiz = Rein.Story.StoryManager.TryGetQuizScore("post", out _, out _)
                ? $"Kuis pemahaman   awal {QuizText("pre")}   →   akhir {QuizText("post")}\n"
                : "";
            string stats = quiz +
                           $"Catatan Rein terkumpul   {answered} / {Mathf.Max(answered, ReflectionCards)}\n" +
                           $"Waktu bermain   {FormatTime(PlayTime)}\n" +
                           $"Bintang   {MemoryFragment.SecuredCount} / {totalStars}\n" +
                           deaths;
            GUI.color = new Color(1f, 0.88f, 0.54f, A(2.2f));
            GUI.Label(new Rect(0, y, Screen.width, 125 * s), stats, bodyStyle);
            GUI.color = Color.white;
            return y + 135 * s;
        }

        private float DrawCredits(float s)
        {
            // Latar gelap tipis supaya teks kredit tetap terbaca di atas gambar gunung.
            float panelW = Mathf.Min(Screen.width - 40f, 800f * s);
            // Di bawah panel disisakan ruang untuk tombol "Kembali" (34) dan petunjuk tombol (40 dari tepi bawah).
            float bottom = Mathf.Min(Screen.height * 0.84f, Screen.height - 104f * s);
            Fill(new Rect((Screen.width - panelW) * 0.5f, Screen.height * 0.04f, panelW, bottom + 6f * s - Screen.height * 0.04f),
                new Color(0.03f, 0.03f, 0.07f, 0.62f));
            GUI.color = Color.white;

            float y = Screen.height * 0.06f;
            titleStyle.fontSize = ReinFont.Px(30 * s);
            float ca = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - menuOpenedAt) / 0.4f));
            ShadowLabel(new Rect(0, y, Screen.width, 40 * s), "Kredit", titleStyle, s, ca);
            Fill(new Rect((Screen.width - 140 * s) * 0.5f, y + 42 * s, 140 * s, Mathf.Max(1f, 2 * s)), new Color(1f, 0.88f, 0.54f, ca));
            y += 52 * s;

            // Kredit dibagi dua kolom (kiri: huruf, musik, inspirasi; kanan: gambar, efek & suara). Teks dipindah baris
            // di dalam kolomnya; bila masih terlalu tinggi, huruf diperkecil sampai muat sehingga tidak keluar dari
            // panel atau menimpa tombol "Kembali" di bawahnya.
            float gap = 24 * s;
            float colW = (panelW - 40 * s - gap) * 0.5f;
            float left = (Screen.width - panelW) * 0.5f + 20 * s;
            var head = new GUIStyle(smallStyle) { wordWrap = true, alignment = TextAnchor.UpperCenter, fixedHeight = 0, padding = new RectOffset(), margin = new RectOffset() };
            var body = new GUIStyle(bodyStyle) { wordWrap = true, alignment = TextAnchor.UpperCenter, fixedHeight = 0, padding = new RectOffset(), margin = new RectOffset() };
            for (float f = 1f; f >= 0.45f; f -= 0.05f)
            {
                head.fontSize = ReinFont.Px(14 * s * f);
                body.fontSize = ReinFont.Px(17 * s * f);
                if (y + Mathf.Max(CreditsColumn(0, head, body, left, y, colW, s, false), CreditsColumn(1, head, body, left + colW + gap, y, colW, s, false)) <= bottom)
                    break;
            }
            CreditsColumn(0, head, body, left, y, colW, s, true);
            CreditsColumn(1, head, body, left + colW + gap, y, colW, s, true);
            Fill(new Rect(left + colW + gap * 0.5f, y + 8 * s, Mathf.Max(1f, s), bottom - y - 16 * s), new Color(1f, 0.88f, 0.54f, 0.18f));
            GUI.color = Color.white;
            return bottom + 10 * s;
        }

        /// <summary>Kolom kredit: 0 = huruf, musik, inspirasi; 1 = gambar, efek & suara. Mengembalikan tingginya.</summary>
        private static float CreditsColumn(int col, GUIStyle head, GUIStyle body, float x, float y0, float w, float s, bool draw)
        {
            float y = y0;
            int group = -1;
            foreach (var (heading, text) in CreditLines)
            {
                if (heading) group++;
                bool kanan = group is 2 or 3 or 4;
                if (kanan != (col == 1)) continue;
                var st = heading ? head : body;
                if (heading && y > y0) y += 10 * s;
                float h = st.CalcHeight(new GUIContent(text), w);
                if (draw)
                {
                    GUI.color = heading ? new Color(1f, 0.88f, 0.54f) : Color.white;
                    GUI.Label(new Rect(x, y, w, h), text, st);
                }
                y += h + (heading ? 3f : 4f) * s;
            }
            return y - y0;
        }

        /// <summary>Teks dengan bayangan satu piksel gim, supaya tetap terbaca di atas gambar latar.</summary>
        private static void ShadowLabel(Rect r, string text, GUIStyle style, float s, float alpha, Color? color = null)
        {
            Color old = GUI.color;
            Color c = color ?? Color.white;
            GUI.color = new Color(0f, 0f, 0f, 0.6f * alpha);
            GUI.Label(new Rect(r.x + 2 * s, r.y + 2 * s, r.width, r.height), text, style);
            GUI.color = new Color(c.r, c.g, c.b, c.a * alpha);
            GUI.Label(r, text, style);
            GUI.color = old;
        }

        /// <summary>Tepi atas dan bawah layar judul digelapkan bertahap (vinyet) agar mata tertuju ke tengah.</summary>
        private static void Vignette(float s)
        {
            const int steps = 40;
            for (int i = 0; i < steps; i++)
            {
                float a = 0.1f * (steps - i) / steps;
                float t = i * 3f * s;
                Fill(new Rect(0, t, Screen.width, 3 * s), new Color(0f, 0f, 0f, a));
                Fill(new Rect(0, Screen.height - t - 3 * s, Screen.width, 3 * s), new Color(0f, 0f, 0f, a));
            }
        }

        private string FooterHint()
        {
            bool values = menu is Menu.Pause or Menu.Assist or Menu.Pengaturan;
            string confirm = UsingGamepad ? "A pilih" : "Enter pilih";
            string back = UsingGamepad ? "B kembali" : "Esc kembali";
            string hint = "↑↓ geser   ·   " + confirm;
            if (values) hint += "   ·   ←→ ubah";
            if (menu is Menu.Pause or Menu.Assist or Menu.ConfirmNew or Menu.Credits or Menu.Tombol or Menu.Pengaturan) hint += "   ·   " + back;
            if (menu == Menu.Tombol && menungguAksi >= 0) hint = "Tekan tombol baru   ·   Esc batal";
            return hint;
        }

        /// <summary>Bingkai 9-slice yang pikselnya ikut skala layar (sama besar dengan piksel gim).</summary>
        private void MenuFrame(Rect r, float s)
        {
            if (menuFrame == null || Event.current.type != EventType.Repaint) return;
            menuFrameStyle ??= new GUIStyle { border = new RectOffset(8, 8, 8, 8), normal = { background = menuFrame } };
            Matrix4x4 oldMatrix = GUI.matrix;
            Color oldColor = GUI.color;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            GUI.color = menuFrameTint;
            menuFrameStyle.Draw(new Rect(r.x / s, r.y / s, r.width / s, r.height / s), false, false, false, false);
            GUI.color = oldColor;
            GUI.matrix = oldMatrix;
        }

        private GUIStyle menuFrameStyle;

        /// <summary>
        /// Tirai gelap saat Rein jatuh dan muncul lagi: menyapu dari kiri ke kanan dengan tepi lembut,
        /// bukan sekadar layar yang meredup.
        /// </summary>
        private static void DeathWipe(float t)
        {
            const int columns = 24;
            float cw = Screen.width / (float)columns;
            for (int i = 0; i < columns; i++)
            {
                float a = Mathf.Clamp01(t * 1.6f - i / (float)columns * 0.6f);
                if (a <= 0.001f) continue;
                Fill(new Rect(Mathf.Floor(i * cw), 0, Mathf.Ceil(cw) + 1, Screen.height), new Color(0.03f, 0.03f, 0.06f, a));
            }
        }

        private static void Fill(Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void EnsureStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.95f, 0.93f, 0.85f) } };
            itemStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            smallStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, normal = { textColor = new Color(0.6f, 0.62f, 0.72f) } };
            bodyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, wordWrap = true, normal = { textColor = new Color(0.88f, 0.88f, 0.94f) } };
            cardStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.88f, 0.54f) } };
            cardNameStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            foreach (GUIStyle st in new[] { titleStyle, itemStyle, smallStyle, bodyStyle, cardStyle, cardNameStyle }) ReinFont.Fix(st);
        }
    }
}
