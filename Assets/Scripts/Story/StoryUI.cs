using System;
using System.Collections.Generic;
using Rein.Core;
using Rein.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rein.Story
{
    /// <summary>
    /// UI cerita (IMGUI, untuk prototipe).
    ///
    /// Halaman yang menjeda permainan: kartu naratif, dialog, Catatan Pikiran, catatan.
    /// Bisikan (<see cref="Whisper"/>) dan notifikasi (<see cref="Toast"/>) tidak menjeda.
    ///
    /// Aturan membaca:
    /// - Adegan yang BELUM pernah dilihat tidak bisa dipercepat atau dilewati. Teks muncul
    ///   huruf demi huruf (berjeda di tanda baca), dan "Space »" baru muncul setelah teks selesai.
    /// - Adegan yang SUDAH pernah dilihat (<see cref="StoryProgress"/>) boleh dipercepat
    ///   (tahan Space) atau dilewati (tahan Esc).
    /// - Materi psikoedukasi (Kartu Refleksi dan baris "locked") SELALU terkunci: tidak bisa dipercepat/dilewati.
    /// </summary>
    public class StoryUI : MonoBehaviour
    {
        private enum PageKind { Card, Line, Choice, Note, Action, Message, Scale }

        private class Page
        {
            public PageKind Kind;
            public Action Act;
            public string Seq;
            public bool Locked;
            public string Speaker;
            public string Mood;
            public string Header;
            public string Text;
            public string Prompt;
            public ChoiceOption[] Options;
            public Action OnLeave;
            public int Selected;
            public int Chosen = -1;
            /// <summary>Nama rekaman suara di Resources/Suara yang diputar saat halaman tampil (boleh belum ada).</summary>
            public string Narasi;
            public bool[] Tried;
            public string ReflectionId;
            public int ReflectionNumber;
            public int Attempts;
            // Pesan ponsel: seluruh percakapan sampai pesan ini (true = dikirim Rein).
            public List<string> Thread;
            public List<bool> ThreadOut;
            public bool Outgoing;
            // Kuis pemahaman: satu jawaban per soal, tanpa umpan balik benar/salah.
            public bool Quiz;
            public string QuizPhase, QuizId;
            public int QuizNumber;
            public int[] QuizTally;
            /// <summary>Latar hitam penuh (halaman di luar cerita, mis. kuis penelitian).</summary>
            public bool Opaque;
            /// <summary>Pilihan di dalam cerita (gaya dialog), bukan panel soal.</summary>
            public bool Diegetic;
            // Penggeser keyakinan 0–100: id = nama kolom di refleksi.csv.
            public string ScaleId;
            public int ScaleValue;
            public bool ScaleDone;
        }

        /// <summary>Teks yang muncul huruf demi huruf, dengan markup *penekanan* dan ~bergetar~.</summary>
        private class Typewriter
        {
            public const byte Emph = 1, Shake = 2;
            public char[] Chars = Array.Empty<char>();
            public byte[] Fx = Array.Empty<byte>();
            public float[] ShownAt = Array.Empty<float>();
            public int Count, Revealed;
            public float DoneAt = -1f;
            private float timer, nextDelay;

            public bool Done => Revealed >= Count;

            public void Set(string text)
            {
                var chars = new List<char>(text.Length);
                var fx = new List<byte>(text.Length);
                byte cur = 0;
                foreach (char c in text)
                {
                    if (c == '*') { cur ^= Emph; continue; }
                    if (c == '~') { cur ^= Shake; continue; }
                    chars.Add(c);
                    fx.Add(cur);
                }
                Chars = chars.ToArray();
                Fx = fx.ToArray();
                Count = Chars.Length;
                ShownAt = new float[Count];
                Revealed = 0;
                DoneAt = -1f;
                timer = 0f;
                nextDelay = 0.15f;
            }

            /// <returns>Jumlah huruf (bukan spasi) yang baru muncul.</returns>
            public int Step(float dt, float cps, float now)
            {
                int shown = 0;
                timer += dt;
                while (Revealed < Count && timer >= nextDelay)
                {
                    timer -= nextDelay;
                    char c = Chars[Revealed];
                    ShownAt[Revealed] = now;
                    Revealed++;
                    if (!char.IsWhiteSpace(c)) shown++;
                    char next = Revealed < Count ? Chars[Revealed] : ' ';
                    nextDelay = 1f / cps + PauseAfter(c, next);
                }
                if (Done && DoneAt < 0f) DoneAt = now;
                return shown;
            }

            public void RevealAll(float now)
            {
                for (int i = Revealed; i < Count; i++) ShownAt[i] = now;
                Revealed = Count;
                if (DoneAt < 0f) DoneAt = now;
            }

            private static float PauseAfter(char c, char next)
            {
                if (c == '.' && next == '.') return 0.12f;
                if ((c == '.' || c == '!' || c == '?') && next == ' ') return 0.32f;
                if (c == ',' || c == ';' || c == ':') return 0.12f;
                if (c == '—') return 0.15f;
                return 0f;
            }
        }

        [Header("Tempo membaca")]
        [SerializeField] private float charsPerSecond = 32f;
        [Tooltip("Pengali kecepatan saat menahan Space (hanya untuk adegan yang sudah pernah dilihat).")]
        [SerializeField] private float fastMultiplier = 6f;
        [Tooltip("Jeda setelah teks selesai sebelum boleh lanjut.")]
        [SerializeField] private float lineReadDelay = 0.35f;
        [SerializeField] private float lockedReadDelay = 0.9f;
        [SerializeField] private float cardMinTime = 1.6f;
        [Tooltip("Waktu membaca pikiran otomatis sebelum pilihan jawaban muncul.")]
        [SerializeField] private float choiceRevealDelay = 1.4f;
        [SerializeField] private float skipHoldTime = 0.8f;

        [Header("Potret")]
        [SerializeField] private Sprite reinBody;
        [SerializeField] private Sprite reinHair;
        [Tooltip("Potret Mbah Sum & Bagas (sprite berwarna penuh, tidak diwarnai ulang).")]
        [SerializeField] private Sprite mbahPortrait;
        [SerializeField] private Sprite bagasPortrait;
        [SerializeField] private Sprite memoryIcon;

        [Header("Bingkai panel (9-slice, piksel diperbesar 2×)")]
        [Tooltip("Bingkai kotak dialog, pilihan, catatan, toast. Diwarnai gelap oleh PanelTint.")]
        [SerializeField] private Texture2D panelFrame;
        [Tooltip("Bingkai halaman kertas Catatan Rein / Buku Catatan.")]
        [SerializeField] private Texture2D paperFrame;
        [SerializeField] private int frameBorder = 8;
        [SerializeField] private Color panelTint = new(0.32f, 0.34f, 0.46f, 0.96f);

        [Header("Suara (aset gratis, sumber di LISENSI.txt tiap paket)")]
        [SerializeField, Range(0f, 1f)] private float blipVolume = 0.12f;
        [Tooltip("Suara dialog per huruf. Kosongkan untuk memakai suara bawaan gaya Celeste.")]
        [SerializeField] private AudioClip blip;
        [Tooltip("Satu detak jantung saat panik (bart, Heartbeat).")]
        [SerializeField] private AudioClip heartbeat;
        [Tooltip("Getar ponsel saat pesan masuk (Kenney Interface Sounds).")]
        [SerializeField] private AudioClip buzz;
        [Tooltip("Dering ponsel saat panggilan masuk (HYOGI, phone sound effect Pt.3). Kosong = pakai getar.")]
        [SerializeField] private AudioClip ring;

        [Header("Pilihan jawaban (Art/UI/Pilihan, 9-slice; kosong = kotak warna polos)")]
        [SerializeField] private Texture2D optionNormal;
        [SerializeField] private Texture2D optionSelected;
        [SerializeField] private Texture2D optionCorrect;
        [SerializeField] private Texture2D optionWrong;
        [Tooltip("Lebar tepi 9-slice kotak pilihan (piksel). Bagian tengah direntang.")]
        [SerializeField] private int optionBorder = 6;
        [Tooltip("Panah di kiri pilihan yang sedang dipilih.")]
        [SerializeField] private Texture2D optionCursor;

        [Header("Kotak dialog (Art/UI/Dialog; 1 piksel gambar = 1 piksel dunia; kosong = panel lama)")]
        [Tooltip("Kotak 448×70 dengan sumur potret di kiri (piksel 8–57 × 8–61). Pas satu layar 16:9; layar lain direntang di tengah.")]
        [SerializeField] private Texture2D dialogBox;
        [Tooltip("Kotak 448×70 tanpa sumur potret: pembicara tanpa potret dan kotak pertanyaan soal.")]
        [SerializeField] private Texture2D dialogBoxPlain;
        [Tooltip("Tab nama 80×14 di tepi atas kotak. Gambar terang: diwarnai sesuai pembicara.")]
        [SerializeField] private Texture2D dialogName;

        [Header("Buku catatan (Art/UI/Catatan; kosong = garis polos)")]
        [Tooltip("Satu garis buku tulis, diulang mendatar dan tiap baris.")]
        [SerializeField] private Texture2D paperLine;
        [Tooltip("Garis margin merah, diulang ke bawah.")]
        [SerializeField] private Texture2D paperMargin;

        [Header("Efek layar (Art/Efek, boleh diedit di Aseprite)")]
        [Tooltip("Vinyet serangan panik: tepi gelap, tengah bening. Diwarnai merah gelap & berdenyut oleh gim.")]
        [SerializeField] private Texture2D panicOverlay;
        [Tooltip("Vinyet lembut untuk kilas balik & jeda aksi: tepi gelap, tengah bening.")]
        [SerializeField] private Texture2D vignette;

        public static StoryUI Instance { get; private set; }
        /// <summary>Bisikan atau pikiran mengganggu sedang tampil (kartu kemampuan baru menunggu sampai selesai).</summary>
        /// <summary>Pemain sedang di tengah tutorial (sudah melewati langkah pertama); kartu baru menunggu sampai selesai.</summary>
        public bool TutorialBerjalan => tutorialShown && tutIndex > 0;
        public bool SedangBerbisik => whisper != null || whisperQueue.Count > 0 || intrusive.Count > 0;
        public static bool IsOpen => Instance != null && (Instance.pages.Count > 0 || Instance.journalOpen);
        /// <summary>Untuk bot uji: semua halaman dilewati dan jawaban benar dipilih otomatis.</summary>
        public static bool AutoAdvance { get; set; }

        private const float RefHeight = 540f;

        private readonly List<Page> pages = new();
        private readonly Typewriter lineTw = new();
        private bool journalOpen;
        private bool paused;
        private float pageStart;
        private float lastAction;
        private float skipHold;
        private Vector2 journalScroll;

        private readonly Queue<(DialogueLine line, Transform anchor)> whisperQueue = new();
        private readonly Typewriter whisperTw = new();
        private DialogueLine whisper;
        private Transform whisperAnchor;
        private float whisperHold;

        private string toastText, toastHeader, toastHint;
        private float toastUntil = -1f, toastLama = 4.5f;

        // Pikiran mengganggu yang melayang di sekitar Rein saat panik dimainkan.
        private class Intrusive
        {
            public string Text;
            public Vector2 Offset;
            public float Born;
            public float Life;
            public int Size;
        }
        private readonly List<Intrusive> intrusive = new();
        private string[] intrusiveLines;
        private float intrusiveUntil;
        private float intrusiveNext;
        private int intrusiveIndex;

        private PlayerController player;
        private Rein.CameraSystem.CameraFollow2D cameraFollow;
        private AudioSource audioSource;
        private AudioSource narasiSource;
        private AudioSource heartSource;
        private AudioSource ringSource;
        private int blipCounter;

        // Panik: vinyet gelap + detak jantung, diatur oleh langkah Step.Panic.
        private float panicTarget;
        private float panicShown;
        private float heartbeatTimer;

        private GUIStyle textStyle, glyphStyle, speakerStyle, cardStyle, headerStyle, optionStyle, hintStyle, feedbackStyle, smallStyle, bubbleStyle, choicePromptStyle,
            paperTextStyle, paperHeaderStyle, paperHintStyle, panelStyle, paperStyle;
        private static readonly Color PaperColor = new(0.95f, 0.92f, 0.84f);
        private readonly Dictionary<int, float> glyphWidths = new();
        private readonly Dictionary<char, string> glyphStrings = new();

        private static readonly Color PanelColor = new(0.06f, 0.07f, 0.11f, 0.92f);
        private static readonly Color AccentColor = new(0.5f, 0.88f, 0.82f);
        /// <summary>Bingkai terang untuk semua kotak teks supaya tidak menyatu dengan latar malam (uji keterbacaan 19 November 2026).</summary>
        private static readonly Color SorotColor = new(0.98f, 0.84f, 0.5f);
        private static readonly Color GemaColor = new(0.72f, 0.6f, 0.92f);
        private static readonly Color CorrectColor = new(0.55f, 0.9f, 0.6f);
        private static readonly Color WrongColor = new(1f, 0.7f, 0.45f);
        private static readonly Color HairColor = new(0.79f, 0.6f, 0.95f); // rambut potret: ungu, sama dengan rambut Rein saat dash siap (#C99AF3)
        // Nama Rein & sorotan pilihan tetap jingga hangat supaya tidak tertukar dengan Gema (ungu).
        private static readonly Color ReinAccent = new(0.88f, 0.64f, 0.35f);
        // Warna placeholder tokoh (sprite Rein yang diwarnai ulang). Dipakai juga oleh NPC di dunia.
        public static readonly Color MbahBody = new(0.62f, 0.45f, 0.38f), MbahHair = new(0.88f, 0.88f, 0.86f);
        public static readonly Color BagasBody = new(0.35f, 0.55f, 0.85f), BagasHair = new(0.18f, 0.14f, 0.12f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            AutoAdvance = false;
            SosokGema.Clear();
        }

        private void Awake()
        {
            Instance = this;
            player = FindAnyObjectByType<PlayerController>();
            cameraFollow = FindAnyObjectByType<Rein.CameraSystem.CameraFollow2D>();
            CreateBlip();
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            if (paused) Time.timeScale = 1f;
        }

        #region API

        public void Cards(string seq, IEnumerable<string> cards, Action onDone = null)
        {
            var list = new List<Page>();
            foreach (string c in cards) list.Add(new Page { Kind = PageKind.Card, Text = c });
            Enqueue(list, seq, onDone);
        }

        public void Dialogue(string seq, IEnumerable<DialogueLine> lines, Action onDone = null)
        {
            var list = new List<Page>();
            if (lines != null) AddLines(list, lines);
            Enqueue(list, seq, onDone);
        }

        /// <summary>Memutar satu adegan dari <see cref="StoryContent"/> (dialog, kartu, panik, peristiwa, diagram).</summary>
        public void PlayBeat(string seq, IEnumerable<Step> steps, Action onDone = null)
        {
            var list = new List<Page>();
            if (steps != null)
            {
                foreach (Step s in steps)
                {
                    switch (s.Type)
                    {
                        case Step.Kind.Line:
                            AddLines(list, new[] { s.Line });
                            break;
                        case Step.Kind.Card:
                            list.Add(new Page { Kind = PageKind.Card, Text = s.Text });
                            break;
                        case Step.Kind.Flash:
                            float flashTime = s.Value;
                            list.Add(new Page { Kind = PageKind.Action, Act = () => Flash(flashTime) });
                            break;
                        case Step.Kind.Reflection:
                            Reflection r = StoryContent.Reflection(s.Id);
                            if (r == null) { Debug.LogWarning("StoryUI: refleksi tidak ditemukan: " + s.Id); break; }
                            AddReflectionPages(list, r);
                            break;
                        case Step.Kind.Panic:
                            float level = s.Value;
                            list.Add(new Page
                            {
                                Kind = PageKind.Action,
                                Act = () =>
                                {
                                    if (PanicOverlay.Instance != null) PanicOverlay.Instance.SetTarget(level);
                                    else panicTarget = level;
                                },
                            });
                            break;
                        case Step.Kind.Event:
                            string name = s.Text;
                            list.Add(new Page { Kind = PageKind.Action, Act = () => StoryEvent?.Invoke(name) });
                            break;
                        case Step.Kind.Learn:
                            Lesson lesson = s.Lesson;
                            list.Add(new Page { Kind = PageKind.Action, Act = () => { StoryJournal.Add(lesson); Toast(lesson.Title); } });
                            break;
                        case Step.Kind.Notice:
                            string header = s.Id, body = s.Text;
                            list.Add(new Page { Kind = PageKind.Action, Act = () => Toast(body, header, "") });
                            break;
                        case Step.Kind.Message:
                            AddMessage(list, s.Id, s.Text, s.Flag);
                            break;
                        case Step.Kind.Quiz:
                            AddQuizPages(list, s.Id);
                            break;
                        case Step.Kind.Scale:
                            list.Add(new Page
                            {
                                Kind = PageKind.Scale, Locked = true,
                                Header = "SEBERAPA YAKIN?",
                                Prompt = string.IsNullOrEmpty(s.Text) ? "Seberapa yakin kamu sekarang?" : s.Text,
                                ScaleId = s.Id,
                                // Dibulatkan ke langkah 5 terdekat supaya konsisten dengan naskah.
                                ScaleValue = Mathf.Clamp(Mathf.RoundToInt(s.Value / 5f) * 5, 0, 100),
                            });
                            break;
                    }
                }
            }
            Enqueue(list, seq, onDone);
        }

        public static event Action<QuizAnswer> QuizAnswered;

        public struct QuizAnswer
        {
            public string Phase;
            public int Number;
            public string Id;
            public string Question;
            public int Choice;
            public string ChoiceText;
            public bool Correct;
            public float SecondsToAnswer;
        }

        /// <summary>
        /// Kuis pemahaman (pre-test / post-test): halaman pengantar, lalu satu halaman per soal.
        /// Pemain memilih sekali, tanpa ditunjukkan benar/salah, supaya skor awal tidak "diajari".
        /// Skor disimpan ke <see cref="StoryManager"/> dan ditampilkan di layar tamat.
        /// </summary>
        private static void AddQuizPages(List<Page> list, string phase)
        {
            IReadOnlyList<Reflection> items = StoryContent.Quiz;
            if (items == null || items.Count == 0) { Debug.LogWarning("StoryUI: soal kuis tidak ada di naskah."); return; }
            bool pre = phase != "post";
            string title = pre ? "SEBELUM BERMAIN  ·  KUIS SINGKAT" : "SETELAH BERMAIN  ·  KUIS SINGKAT";
            string intro = pre
                ? "Gim ini adalah bagian dari penelitian skripsi tentang psikoedukasi kecemasan.\n\n" +
                  $"Sebelum bermain, jawab {items.Count} pertanyaan singkat. Tidak apa-apa kalau belum tahu jawabannya, " +
                  "pilih saja yang menurutmu paling tepat. Jawabanmu tidak memengaruhi permainan."
                : "Terima kasih sudah menemani Rein sampai akhir.\n\n" +
                  $"Sebagai bagian dari penelitian, jawab lagi {items.Count} pertanyaan yang sama seperti sebelum bermain.";
            list.Add(new Page { Kind = PageKind.Note, Locked = true, Opaque = true, Header = title, Text = intro });

            var tally = new int[1];
            for (int i = 0; i < items.Count; i++)
            {
                Reflection q = items[i];
                list.Add(new Page
                {
                    Kind = PageKind.Choice, Locked = true, Opaque = true, Header = $"KUIS SINGKAT  ·  {i + 1} / {items.Count}", Text = "",
                    Prompt = q.Question, Options = q.Options,
                    Quiz = true, QuizPhase = pre ? "pre" : "post", QuizId = q.Id, QuizNumber = q.Number, QuizTally = tally,
                });
            }
            string ph = pre ? "pre" : "post";
            int total = items.Count;
            list.Add(new Page
            {
                Kind = PageKind.Action,
                Act = () => { StoryManager.SetQuizScore(ph, tally[0], total);  },
            });
        }

        /// <summary>
        /// Satu pesan di ponsel Rein. Pesan berurutan dengan kontak yang sama menjadi satu percakapan,
        /// sehingga pemain melihat riwayat chat (mis. pesan Ibu lalu balasan bohong Rein).
        /// </summary>
        private static void AddMessage(List<Page> list, string contact, string text, bool outgoing)
        {
            Page prev = null;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].Kind == PageKind.Action) continue;
                if (list[i].Kind == PageKind.Message && list[i].Header == contact) prev = list[i];
                break;
            }
            var page = new Page
            {
                Kind = PageKind.Message, Header = contact, Speaker = outgoing ? Speaker.Rein : contact,
                Text = text, Outgoing = outgoing,
                Thread = prev != null ? new List<string>(prev.Thread) : new List<string>(),
                ThreadOut = prev != null ? new List<bool>(prev.ThreadOut) : new List<bool>(),
            };
            page.Thread.Add(text);
            page.ThreadOut.Add(outgoing);
            list.Add(page);
        }

        /// <summary>Peristiwa dari naskah (mis. "gema_show") untuk objek di dunia permainan.</summary>
        public static event Action<string> StoryEvent;

        public static void RaiseEvent(string name) => StoryEvent?.Invoke(name);

        /// <summary>Tingkat panik 0–1 (vinyet + detak jantung).</summary>
        public float PanicLevel
        {
            get => panicTarget;
            set => panicTarget = Mathf.Clamp01(value);
        }

        /// <summary>Munculkan pikiran-pikiran mengganggu di sekitar Rein selama beberapa detik.</summary>
        public void StartIntrusive(string[] lines, float seconds)
        {
            intrusiveLines = lines;
            intrusiveIndex = 0;
            intrusiveUntil = Time.time + seconds;
            intrusiveNext = Time.time;
        }

        public void Note(string header, string text, Action onDone = null) =>
            Enqueue(new List<Page> { new() { Kind = PageKind.Note, Header = header, Text = text, Locked = true } }, null, onDone);

        /// <summary>
        /// Kartu Refleksi: halaman materi (terkunci, harus dibaca), lalu satu soal pilihan ganda
        /// dengan umpan balik. Materinya masuk ke Buku Catatan.
        /// </summary>
        private void AddReflectionPages(List<Page> list, Reflection r)
        {
            if (!string.IsNullOrEmpty(r.SituationText))
            {
                AddReflectionMoment(list, r);
                return;
            }
            string header = $"KARTU REFLEKSI {r.Number}  ·  {r.Title}";
            list.Add(new Page { Kind = PageKind.Note, Locked = true, Header = header, Text = r.Text });
            list.Add(new Page
            {
                Kind = PageKind.Choice, Locked = true, Header = header, Text = "",
                Prompt = r.Question, Options = r.Options, ReflectionId = r.Id, ReflectionNumber = r.Number,
            });
            list.Add(new Page
            {
                Kind = PageKind.Action,
                Act = () => { StoryJournal.Add(r.ToLesson()); Toast(r.Title); },
            });
        }

        /// <summary>
        /// Kartu Refleksi sebagai momen di dalam cerita (belajar dari pengalaman):
        /// 1) sebuah pikiran cemas dilontarkan (baris dialog), 2) pemain memilih cara Rein menanggapinya;
        /// tokoh bereaksi, pilihan yang kurang sehat boleh diulang, 3) materinya menjadi halaman Catatan Rein
        /// (terkunci, harus dibaca) dan masuk Buku Catatan.
        /// </summary>
        private void AddReflectionMoment(List<Page> list, Reflection r)
        {
            AddLines(list, new[] { new DialogueLine(r.SituationWho, r.SituationText) });
            list.Add(new Page
            {
                Kind = PageKind.Choice, Locked = true, Diegetic = true, Header = "", Text = "",
                Speaker = r.SituationWho, Prompt = r.Question, Options = r.Options,
                ReflectionId = r.Id, ReflectionNumber = r.Number,
            });
            list.Add(new Page
            {
                Kind = PageKind.Note, Locked = true,
                Header = $"CATATAN REIN  ·  {r.Title}", Text = r.Text, Narasi = r.Id,
            });
            list.Add(new Page
            {
                Kind = PageKind.Action,
                Act = () => { StoryJournal.Add(r.ToLesson()); Toast(r.Title, "Catatan baru"); },
            });
        }

        /// <summary>
        /// Dipanggil setiap kali pemain memilih jawaban Kartu Refleksi:
        /// (id refleksi, nomor, soal, indeks pilihan, teks pilihan, benar?, percobaan ke-).
        /// </summary>
        public static event Action<ReflectionAnswer> ReflectionAnswered;

        public struct ReflectionAnswer
        {
            public string Id;
            public int Number;
            public string Question;
            public int Choice;
            public string ChoiceText;
            public bool Correct;
            public int Attempt;
            public float SecondsToAnswer;
        }

        /// <summary>Telepon masuk (getar + nama penelepon), lalu hasilnya: "tolak" atau "angkat".</summary>
        public void PhoneCall(string caller, string result, float seconds)
        {
            phoneCaller = caller;
            phoneResult = result;
            phoneStart = Time.unscaledTime;
            phoneRingEnd = phoneStart + seconds;
            phoneEnd = phoneRingEnd + 1.4f;
        }

        public bool PhoneBusy => Time.unscaledTime < phoneEnd;

        /// <summary>
        /// Teks singkat yang tidak menjeda permainan: di atas kepala pembicara (<paramref name="anchor"/>,
        /// atau Rein bila kosong), atau sebagai notifikasi pesan HP.
        /// </summary>
        // ---------------- panel tutorial bertahap (tidak menjeda permainan) ----------------
        private bool tutorialShown;
        private string tutHeader, tutKeys, tutTitle, tutDetail;
        private int tutIndex, tutCount;
        private bool tutDone;
        private float tutChangedAt, tutAlpha;

        /// <summary>
        /// Tampilkan satu langkah tutorial di atas layar: "PASAK · 1/3", tombol, aksi, penjelasan.
        /// <paramref name="done"/> = langkah ini baru saja berhasil (tanda centang).
        /// </summary>
        public void ShowTutorial(string header, string keys, string title, string detail, int index, int count, bool done)
        {
            if (!tutorialShown || title != tutTitle || done != tutDone) tutChangedAt = Time.unscaledTime;
            tutorialShown = true;
            tutHeader = header; tutKeys = keys; tutTitle = title; tutDetail = detail;
            tutIndex = index; tutCount = count; tutDone = done;
        }

        public void HideTutorial() => tutorialShown = false;

        private void DrawTutorial(float w, float now)
        {
            bool visible = tutorialShown && pages.Count == 0 && !journalOpen && !actionPrompt &&
                           !Rein.Core.GameFlow.MenuOpen && !CutscenePlayer.Playing && !Rein.Core.GameFlow.ChapterCardShowing;
            tutAlpha = Mathf.MoveTowards(tutAlpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            if (tutAlpha <= 0.01f || string.IsNullOrEmpty(tutTitle)) return;
            float a = tutAlpha;

            // Diperbesar 1,5 kali setelah uji coba responden pertama (8 Desember 2026): teks tutorial terlalu kecil.
            // Kelipatan 1,5 membuat huruf piksel 16 menjadi 24 satuan, tetap tajam di layar 720p dan 1080p.
            Matrix4x4 matriksLama = GUI.matrix;
            const float perbesar = 1.5f;
            // Diperbesar di sekitar titik tengah atas layar (dalam satuan acuan 540), lalu digambar di koordinat yang sama.
            var poros = new Vector3(w * 0.5f, 8f, 0f);
            GUI.matrix = matriksLama * Matrix4x4.Translate(poros) * Matrix4x4.Scale(new Vector3(perbesar, perbesar, 1f)) * Matrix4x4.Translate(-poros);
            const float pw = 560f, ph = 112f;
            var panel = new Rect(w * 0.5f - pw * 0.5f, 8f, pw, ph);
            Panel(panel, a);
            Fill(new Rect(panel.x, panel.y, 4, ph), tutDone ? new Color(CorrectColor.r, CorrectColor.g, CorrectColor.b, a)
                                                           : new Color(AccentColor.r, AccentColor.g, AccentColor.b, a));

            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            headerStyle.normal.textColor = AccentColor;
            GUI.Label(new Rect(panel.x + 18, panel.y + 8, pw - 36, 20), $"{tutHeader}   ·   {tutIndex + 1} / {tutCount}", headerStyle);

            // Tombol-tombol (kotak krem), lalu judul aksi.
            string[] keys = Rein.Level.ControlPrompt.ForCurrentDevice(tutKeys ?? "").Split('|');
            float x = panel.x + 18, y = panel.y + 32;
            var keyStyle = new GUIStyle(speakerStyle) { alignment = TextAnchor.MiddleCenter, fontSize = ReinFont.Px(17) };
            keyStyle.normal.textColor = new Color(0.12f, 0.1f, 0.09f);
            foreach (string k in keys)
            {
                if (string.IsNullOrEmpty(k)) continue;
                float kw = Mathf.Max(30f, keyStyle.CalcSize(new GUIContent(k)).x + 14f);
                Rein.Core.AsetGambar.Bingkai9(new Rect(x, y, kw, 28), TombolTex, 3, 2f, new Color(0.95f, 0.93f, 0.85f, a));
                GUI.Label(new Rect(x, y, kw, 28), k, keyStyle);
                x += kw + 6f;
            }
            speakerStyle.normal.textColor = tutDone ? CorrectColor : Color.white;
            GUI.Label(new Rect(x + 8, y + 2, panel.xMax - x - 26, 26), tutDone ? "√  " + Rein.Core.TombolPilihan.Teks(tutTitle) : Rein.Core.TombolPilihan.Teks(tutTitle), speakerStyle);

            smallStyle.wordWrap = true;
            GUI.Label(new Rect(panel.x + 18, y + 34, pw - 36, 42), Rein.Core.TombolPilihan.Teks(tutDetail), smallStyle);
            smallStyle.wordWrap = false;
            GUI.color = old;
            GUI.matrix = matriksLama;
        }

        // ---------------- petunjuk aksi saat waktu melambat (pengenalan mekanik ala Celeste) ----------------
        private bool actionPrompt;
        /// <summary>Petunjuk aksi besar (mis. pengenalan dash) sedang tampil.</summary>
        public bool AksiTampil => actionPrompt;
        private string actionKey, actionLabel, actionMemoryWho, actionMemoryText;
        private float actionShownAt;

        /// <summary>
        /// Tampilkan petunjuk besar di tengah layar (tombol + nama aksi) beserta satu baris ingatan,
        /// sementara permainan nyaris berhenti. Tidak menjeda input: pemain langsung menekan tombolnya.
        /// </summary>
        public void ShowActionPrompt(string key, string label, string memoryWho, string memoryText)
        {
            ClearWhispers(); // bisikan yang masih tampil menutupi tombolnya
            actionPrompt = true;
            actionKey = key; actionLabel = label; actionMemoryWho = memoryWho; actionMemoryText = memoryText;
            actionShownAt = Time.unscaledTime;
        }

        public void HideActionPrompt() => actionPrompt = false;

        private void DrawActionPrompt(float w, float h, float now)
        {
            if (!actionPrompt) return;
            float a = Mathf.Clamp01((now - actionShownAt) / 0.35f);
            Color old = GUI.color;
            // Layar meredup di tepi, seperti waktu berhenti.
            GUI.color = new Color(0.05f, 0.04f, 0.12f, 0.75f * a);
            if (vignette != null) GUI.DrawTexture(new Rect(-w * 0.1f, -h * 0.1f, w * 1.2f, h * 1.2f), vignette);
            GUI.color = old;
            Fill(new Rect(0, 0, w, h), new Color(0.05f, 0.04f, 0.1f, 0.25f * a));

            if (!string.IsNullOrEmpty(actionMemoryText))
            {
                float ma = Mathf.Clamp01((now - actionShownAt - 0.3f) / 0.6f) * a;
                speakerStyle.alignment = TextAnchor.MiddleCenter;
                speakerStyle.normal.textColor = SpeakerColor(actionMemoryWho) * new Color(1f, 1f, 1f, ma);
                GUI.Label(new Rect(0, h * 0.2f, w, 24), actionMemoryWho + "  (ingatan)", speakerStyle);
                speakerStyle.alignment = TextAnchor.UpperLeft;
                var memStyle = choicePromptStyle;
                Color mc = memStyle.normal.textColor;
                memStyle.normal.textColor = new Color(0.98f, 0.93f, 0.84f, ma);
                memStyle.fontSize = ReinFont.Px(19);
                GUI.Label(new Rect(w * 0.15f, h * 0.2f + 26, w * 0.7f, 30), "\"" + actionMemoryText + "\"", memStyle);
                memStyle.fontSize = ReinFont.Px(15);
                memStyle.normal.textColor = mc;
            }

            // Tombol besar yang berdenyut + nama aksi.
            float pa = Mathf.Clamp01((now - actionShownAt - 0.7f) / 0.4f) * a;
            float pulse = 1f + 0.06f * Mathf.Sin(now * 6f);
            float size = 56f * pulse;
            var key = new Rect(w * 0.5f - 130f, h * 0.62f - size * 0.5f, size, size);
            Rein.Core.AsetGambar.Bingkai9(new Rect(key.x + 3, key.y + 4, key.width, key.height), TombolTex, 3, 4f, new Color(0f, 0f, 0f, 0.6f * pa));
            Rein.Core.AsetGambar.Bingkai9(key, TombolTex, 3, 4f, new Color(0.96f, 0.93f, 0.84f, pa));
            var keyStyle = new GUIStyle(speakerStyle) { alignment = TextAnchor.MiddleCenter, fontSize = ReinFont.Px(28) };
            keyStyle.normal.textColor = new Color(0.15f, 0.12f, 0.1f, pa);
            GUI.Label(key, Rein.Core.TombolPilihan.Token(actionKey), keyStyle);
            var labelStyle = new GUIStyle(speakerStyle) { alignment = TextAnchor.MiddleLeft, fontSize = ReinFont.Px(26) };
            labelStyle.normal.textColor = new Color(1f, 1f, 1f, pa);
            GUI.Label(new Rect(key.xMax + 18, key.y, 300, key.height), Rein.Core.TombolPilihan.Teks(actionLabel), labelStyle);
        }

        /// <summary>
        /// Sprite sosok Gema yang sedang ada di dunia (aktor cerita "gema*", pengejar Bab 2, sosok di serangan bola).
        /// Bisikan Gema ditempelkan ke sosok yang terlihat; bila tidak ada, tampil sebagai "suara Gema" di atas layar,
        /// supaya tidak tampak diucapkan Rein.
        /// </summary>
        public static readonly List<SpriteRenderer> SosokGema = new();

        private static Transform GemaTerlihat()
        {
            Camera cam = Camera.main;
            if (cam == null) return null;
            Transform best = null; float bestD = float.MaxValue;
            foreach (SpriteRenderer sr in SosokGema)
            {
                if (sr == null || !sr.enabled || !sr.gameObject.activeInHierarchy || sr.sprite == null || sr.color.a < 0.3f) continue;
                Vector3 vp = cam.WorldToViewportPoint(sr.bounds.center);
                if (vp.x < 0.03f || vp.x > 0.97f || vp.y < 0.03f || vp.y > 0.97f) continue;
                float d = Mathf.Abs(vp.x - 0.5f);
                if (d < bestD) { bestD = d; best = sr.transform; }
            }
            return best;
        }

        public void Whisper(IEnumerable<DialogueLine> lines, Transform anchor = null)
        {
            if (lines == null) return;
            foreach (DialogueLine l in lines) whisperQueue.Enqueue((l, anchor));
        }

        /// <summary>Hapus bisikan yang sedang tampil dan yang masih antre (mis. saat cutscene dimulai).</summary>
        public void ClearWhispers()
        {
            whisperQueue.Clear();
            whisper = null;
        }

        public void Toast(string text, string header = "Buku Catatan bertambah", string hint = "Tekan Tab untuk membaca")
        {
            toastText = Rein.Core.TombolPilihan.Teks(text);
            toastHeader = header;
            toastHint = hint;
            // Teks panjang tampil lebih lama supaya sempat terbaca.
            toastLama = Mathf.Max(4.5f, 2f + (text?.Length ?? 0) * 0.06f);
            toastUntil = Time.unscaledTime + toastLama;
        }

        /// <summary>Paksa lanjut satu langkah, mengabaikan aturan tempo (untuk pengujian / tombol layar sentuh).</summary>
        public void Confirm()
        {
            if (pages.Count == 0) return;
            Page page = pages[0];
            if (page.Kind == PageKind.Scale)
            {
                // Penggeser keyakinan harus tetap tercatat walau dilanjutkan lewat API ini.
                if (!page.ScaleDone) ConfirmScale(page);
                return;
            }
            if (page.Kind != PageKind.Choice) NextPage();
            else if (page.Chosen < 0) Choose(page, page.Selected);
            else ResolveChoice(page);
        }

        /// <summary>Memilih jawaban pada halaman pilihan yang sedang tampil.</summary>
        public void Choose(int index)
        {
            if (pages.Count > 0 && pages[0].Kind == PageKind.Choice && pages[0].Chosen < 0 &&
                index >= 0 && index < pages[0].Options.Length)
                Choose(pages[0], index);
        }

        #endregion

        #region Antrean halaman

        private static void AddLines(List<Page> list, IEnumerable<DialogueLine> lines)
        {
            foreach (DialogueLine l in lines)
                list.Add(new Page { Kind = PageKind.Line, Speaker = l.Speaker, Text = l.Text, Locked = l.Locked, Mood = l.Mood });
        }

        private void Enqueue(List<Page> list, string seq, Action onDone)
        {
            if (list.Count == 0)
            {
                onDone?.Invoke();
                return;
            }
            foreach (Page p in list) p.Seq = seq;
            list[^1].OnLeave += () => StoryProgress.MarkSeen(seq);
            list[^1].OnLeave += onDone;

            bool wasEmpty = pages.Count == 0;
            pages.AddRange(list);
            if (wasEmpty) BeginPage();
            UpdatePause();
        }

        private void BeginPage()
        {
            pageStart = lastAction = Time.unscaledTime;
            skipHold = 0f;
            journalScroll = Vector2.zero;
            Page p = pages[0];
            PutarNarasi(p.Narasi);
            if (p.Kind == PageKind.Action)
            {
                // Langkah tanpa tampilan (panik, peristiwa, materi baru): jalankan lalu lanjut.
                p.Act?.Invoke();
                NextPage();
                return;
            }
            if (p.Kind == PageKind.Line) lineTw.Set(p.Text);
            if (p.Options != null && p.Tried == null) p.Tried = new bool[p.Options.Length];
            if (p.Kind == PageKind.Message && !p.Outgoing && audioSource != null && buzz != null)
            {
                audioSource.pitch = 1f;
                audioSource.PlayOneShot(buzz, 0.5f);
                if (cameraFollow != null) cameraFollow.Shake(0.2f, 0.03f);
            }
        }

        private void NextPage()
        {
            Page p = pages[0];
            pages.RemoveAt(0);
            if (pages.Count > 0) BeginPage();
            else PutarNarasi(null);
            p.OnLeave?.Invoke();
            UpdatePause();
        }

        /// <summary>Membacakan halaman Catatan Rein (saran pakar). Tanpa berkas rekaman, halaman tampil seperti biasa.</summary>
        private void PutarNarasi(string nama)
        {
            if (narasiSource != null) narasiSource.Stop();
            AudioClip klip = string.IsNullOrEmpty(nama) ? null : Resources.Load<AudioClip>("Suara/" + nama);
            if (klip == null) return;
            if (narasiSource == null)
            {
                narasiSource = gameObject.AddComponent<AudioSource>();
                narasiSource.playOnAwake = false;
                narasiSource.ignoreListenerPause = true;
            }
            narasiSource.clip = klip;
            narasiSource.volume = Rein.Core.GameAudio.SfxVolume;
            narasiSource.Play();
        }

        private void SkipSequence(string seq)
        {
            while (pages.Count > 0 && pages[0].Seq == seq && !pages[0].Locked) NextPage();
        }

        private void UpdatePause()
        {
            bool open = pages.Count > 0 || journalOpen;
            if (open == paused) return;
            paused = open;
            // GameFlow yang memegang Time.timeScale (menu, Assist Mode); di sini cukup minta jeda.
            if (Rein.Core.GameFlow.Instance != null) Rein.Core.GameFlow.StoryPaused = open;
            else Time.timeScale = open ? 0f : 1f;
            if (!open) PlayerInputHandler.BlockedUntilFrame = Time.frameCount + 1;
        }

        private static bool CanSkip(Page p) => !p.Locked && StoryProgress.IsSeen(p.Seq);

        /// <summary>Sama seperti menekan Space pada halaman saat ini (untuk pengujian otomatis).</summary>
        public void TestConfirm()
        {
            if (pages.Count == 0) return;
            Page p = pages[0];
            float now = Time.unscaledTime;
            if (p.Kind == PageKind.Choice)
            {
                if (!p.Quiz && p.Chosen >= 0 && CanContinue(p, now)) ResolveChoice(p);
            }
            else if (CanContinue(p, now)) NextPage();
        }

        /// <summary>Buka/tutup Buku Catatan seperti menekan Tab (untuk pengujian otomatis).</summary>
        public void TestJournal(bool open) => SetJournal(open);

        /// <summary>Halaman saat ini sudah boleh dilanjutkan (untuk pengujian).</summary>
        public bool CurrentCanContinue => pages.Count > 0 && CanContinue(pages[0], Time.unscaledTime);
        /// <summary>Halaman saat ini boleh dipercepat/dilewati (untuk pengujian).</summary>
        public bool CurrentCanSkip => pages.Count > 0 && CanSkip(pages[0]);
        public string CurrentSpeaker => pages.Count > 0 ? pages[0].Speaker : null;
        /// <summary>Halaman saat ini berupa soal pilihan (untuk pengujian).</summary>
        public bool CurrentIsChoice => pages.Count > 0 && pages[0].Kind == PageKind.Choice;
        /// <summary>Indeks jawaban yang sedang ditampilkan umpan baliknya, -1 bila belum memilih (untuk pengujian).</summary>
        public int CurrentChosen => pages.Count > 0 ? pages[0].Chosen : -1;

        #endregion

        #region Aturan tempo

        private float ReadDelay(Page p) => CanSkip(p) ? 0f : p.Locked ? lockedReadDelay : lineReadDelay;

        private float CardTime(Page p) => CanSkip(p) ? 0.3f : Mathf.Max(cardMinTime, p.Text.Length * 0.03f);

        private static float FeedbackTime(ChoiceOption o) => 0.8f + o.Feedback.Length * 0.012f;

        private const float MessageTypeSpeed = 0.045f;

        /// <summary>Pesan masuk: waktu baca. Pesan Rein: waktu mengetik + jeda sebelum terkirim.</summary>
        private float MessageTime(Page p) => CanSkip(p) ? 0.3f
            : p.Outgoing ? 0.5f + p.Text.Length * MessageTypeSpeed + 0.5f
            : Mathf.Max(1.2f, p.Text.Length * 0.03f);

        private float OptionVisibleAt(Page p, int i) => pageStart + choiceRevealDelay + i * 0.18f;

        /// <summary>Apakah halaman saat ini sudah boleh dilanjutkan dengan Space.</summary>
        private bool CanContinue(Page p, float now)
        {
            switch (p.Kind)
            {
                case PageKind.Line: return lineTw.Done && now - lineTw.DoneAt >= ReadDelay(p);
                case PageKind.Card: return now - pageStart >= CardTime(p);
                case PageKind.Message: return now - pageStart >= MessageTime(p);
                // Materi psikoedukasi: waktu baca minimum sebanding panjang teks.
                case PageKind.Note: return now - pageStart >= (p.Locked ? Mathf.Clamp(p.Text.Length * 0.02f, 2.5f, 8f) : 1.5f);
                case PageKind.Choice:
                    return p.Chosen >= 0 && now - lastAction >= FeedbackTime(p.Options[p.Chosen]);
                case PageKind.Scale:
                    return p.ScaleDone;
            }
            return true;
        }

        #endregion

        #region Input

        private void Update()
        {
            UpdateWhisper(Time.deltaTime);
            UpdateCinematic(Time.unscaledDeltaTime);
            UpdateCameraRequest();
            UpdatePhone();

            if (AutoAdvance)
            {
                RunAuto();
                return;
            }

            if (pages.Count == 0)
            {
                UpdatePanic(Time.unscaledDeltaTime);
                if (journalOpen)
                {
                    journalScroll.y += (DownPressed() ? 60f : 0f) - (UpPressed() ? 60f : 0f);
                    if (JournalPressed() || BackPressed() || ConfirmPressed()) SetJournal(false);
                }
                else if (JournalPressed() && !Rein.Core.GameFlow.MenuOpen && !CutscenePlayer.Playing)
                {
                    SetJournal(true);
                }
                return;
            }

            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;
            UpdatePanic(dt);
            Page page = pages[0];
            bool canSkip = CanSkip(page);

            // Tahan Esc untuk melewati adegan yang sudah pernah dilihat.
            if (canSkip && SkipHeld())
            {
                skipHold += dt;
                if (skipHold >= skipHoldTime)
                {
                    SkipSequence(page.Seq);
                    return;
                }
            }
            else skipHold = 0f;

            if (page.Kind == PageKind.Line)
            {
                float mult = canSkip && ConfirmHeld() ? fastMultiplier : 1f;
                int shown = lineTw.Step(dt * mult, charsPerSecond, now);
                PlayBlips(shown, page.Speaker, 1f);
            }

            if (now - lastAction < 0.15f) return;
            bool confirm = ConfirmPressed() || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

            switch (page.Kind)
            {
                case PageKind.Line:
                    if (!confirm) return;
                    if (!lineTw.Done)
                    {
                        if (canSkip) lineTw.RevealAll(now);
                    }
                    else if (CanContinue(page, now)) NextPage();
                    return;

                case PageKind.Card:
                case PageKind.Note:
                case PageKind.Message:
                    if (page.Kind == PageKind.Note)
                        journalScroll.y += (DownPressed() ? 60f : 0f) - (UpPressed() ? 60f : 0f);
                    if (confirm && CanContinue(page, now)) NextPage();
                    return;

                case PageKind.Choice:
                    // Kuis: jawaban tersimpan, lanjut sendiri setelah jeda singkat.
                    if (page.Quiz && page.Chosen >= 0)
                    {
                        if (now - lastAction >= 0.45f) NextPage();
                        return;
                    }
                    if (page.Chosen < 0)
                    {
                        int n = page.Options.Length;
                        if (now < OptionVisibleAt(page, n - 1)) return; // biarkan pemain membaca dulu
                        if (UpPressed()) page.Selected = (page.Selected + n - 1) % n;
                        if (DownPressed()) page.Selected = (page.Selected + 1) % n;
                        int number = NumberPressed();
                        if (number >= 0 && number < n) Choose(page, number);
                        else if (ConfirmPressed()) Choose(page, page.Selected);
                    }
                    else if (confirm && CanContinue(page, now))
                    {
                        ResolveChoice(page);
                    }
                    return;

                case PageKind.Scale:
                    // Penggeser keyakinan: ← → mengubah 5 poin, C/Space mengunci jawaban.
                    if (LeftPressed()) page.ScaleValue = Mathf.Max(0, page.ScaleValue - 5);
                    if (RightPressed()) page.ScaleValue = Mathf.Min(100, page.ScaleValue + 5);
                    if (LeftPressed() || RightPressed()) lastAction = now;
                    if (!confirm) return;
                    if (now - pageStart < 0.4f) return; // cegah tombol yang sama ikut mengonfirmasi
                    ConfirmScale(page);
                    return;
            }
        }

        private void Choose(Page page, int index)
        {
            page.Selected = index;
            page.Chosen = index;
            page.Attempts++;
            if (page.Quiz)
            {
                bool correct = page.Options[index].Correct;
                if (correct) page.QuizTally[0]++;
                var answer = new QuizAnswer
                {
                    Phase = page.QuizPhase, Number = page.QuizNumber, Id = page.QuizId, Question = page.Prompt,
                    Choice = index, ChoiceText = page.Options[index].Label, Correct = correct,
                    SecondsToAnswer = Time.unscaledTime - pageStart,
                };
                QuizAnswered?.Invoke(answer);
            }
            if (page.ReflectionId != null)
                ReflectionAnswered?.Invoke(new ReflectionAnswer
                {
                    Id = page.ReflectionId, Number = page.ReflectionNumber, Question = page.Prompt,
                    Choice = index, ChoiceText = page.Options[index].Label, Correct = page.Options[index].Correct,
                    Attempt = page.Attempts, SecondsToAnswer = Time.unscaledTime - pageStart,
                });
            lastAction = Time.unscaledTime;
        }

        private void ResolveChoice(Page page)
        {
            if (page.Options[page.Chosen].Correct)
            {
                NextPage();
                return;
            }
            page.Tried[page.Chosen] = true;
            page.Chosen = -1;
            lastAction = Time.unscaledTime;
        }

        private void SetJournal(bool open)
        {
            journalOpen = open;
            journalScroll = Vector2.zero;
            lastAction = Time.unscaledTime;
            UpdatePause();
        }

        private void RunAuto()
        {
            int guard = 0;
            while (pages.Count > 0 && guard++ < 1000)
            {
                Page p = pages[0];
                if (p.Kind == PageKind.Choice)
                    p.Chosen = Array.FindIndex(p.Options, o => o.Correct);
                NextPage();
            }
            if (journalOpen) SetJournal(false);
        }

        private static bool ConfirmPressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame ||
                                  k.numpadEnterKey.wasPressedThisFrame || k.cKey.wasPressedThisFrame ||
                                  k.jKey.wasPressedThisFrame)) ||
                   (g != null && g.buttonSouth.wasPressedThisFrame);
        }

        private static bool ConfirmHeld()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && (k.spaceKey.isPressed || k.enterKey.isPressed || k.cKey.isPressed || k.jKey.isPressed)) ||
                   (g != null && g.buttonSouth.isPressed);
        }

        private static bool SkipHeld()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && k.escapeKey.isPressed) || (g != null && g.startButton.isPressed);
        }

        private static bool BackPressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame);
        }

        private static bool JournalPressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && k.tabKey.wasPressedThisFrame) || (g != null && g.selectButton.wasPressedThisFrame);
        }

        private static bool UpPressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && (k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame)) ||
                   (g != null && g.dpad.up.wasPressedThisFrame);
        }

        private static bool DownPressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && (k.sKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame)) ||
                   (g != null && g.dpad.down.wasPressedThisFrame);
        }

        private static bool LeftPressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && (k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame)) ||
                   (g != null && g.dpad.left.wasPressedThisFrame);
        }

        private static bool RightPressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && (k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame)) ||
                   (g != null && g.dpad.right.wasPressedThisFrame);
        }

        private static int NumberPressed()
        {
            Keyboard k = Keyboard.current;
            if (k == null) return -1;
            if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) return 0;
            if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) return 1;
            if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) return 2;
            if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) return 3;
            return -1;
        }

        #endregion

        #region Bisikan & suara

        private void UpdateIntrusive()
        {
            float t = Time.time;
            intrusive.RemoveAll(i => t - i.Born > i.Life);
            if (intrusiveLines == null || intrusiveLines.Length == 0 || t > intrusiveUntil || t < intrusiveNext) return;

            // Satu pikiran tiap ±1,5 detik dan tampil cukup lama untuk dibaca (uji coba responden pertama,
            // 8 Desember 2026: pikiran yang muncul cepat di posisi acak tidak terbaca).
            intrusiveNext = t + 1.5f;
            intrusive.Add(new Intrusive
            {
                Text = intrusiveLines[intrusiveIndex++ % intrusiveLines.Length],
                Offset = new Vector2(intrusiveIndex - 1, 0f), // nomor tempat di sekitar Rein, bergiliran
                Born = t,
                Life = 3f,
                Size = 26,
            });
        }

        private void UpdateWhisper(float dt)
        {
            UpdateIntrusive();
            if (whisper == null)
            {
                if (whisperQueue.Count == 0) return;
                (whisper, whisperAnchor) = whisperQueue.Dequeue();
                whisperTw.Set(whisper.Text);
                whisperHold = 1.6f + whisperTw.Count * 0.035f;
            }

            int shown = whisperTw.Step(dt, charsPerSecond * 0.9f, Time.time);
            PlayBlips(shown, whisper.Speaker, 0.6f);
            if (!whisperTw.Done) return;
            whisperHold -= dt;
            if (whisperHold <= 0f) whisper = null;
        }

        /// <summary>Siapkan sumber suara dialog & detak jantung (klipnya aset gratis yang diisi di Inspector).</summary>
        private void CreateBlip()
        {
            // Suara "ngomong" gaya Celeste (buatan sendiri, disetujui): dipakai bila slot blip kosong.
            if (blip == null)
            {
                const int rate = 44100;
                int n = (int)(rate * 0.035f);
                var data = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float env = 1f - i / (float)n;
                    float t = i / (float)rate;
                    data[i] = (Mathf.Sin(2f * Mathf.PI * 520f * t) > 0f ? 0.5f : -0.5f) * env * env;
                }
                blip = AudioClip.Create("TextBlip", n, 1, rate, false);
                blip.SetData(data, 0);
            }
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.ignoreListenerPause = true;
            heartSource = gameObject.AddComponent<AudioSource>();
            heartSource.playOnAwake = false;
            heartSource.ignoreListenerPause = true;
            ringSource = gameObject.AddComponent<AudioSource>();
            ringSource.playOnAwake = false;
            ringSource.ignoreListenerPause = true;
        }

        private void UpdatePanic(float dt)
        {
            panicShown = Mathf.MoveTowards(panicShown, panicTarget, dt * 0.8f);
            if (panicShown < 0.05f || audioSource == null) return;
            heartbeatTimer -= dt;
            if (heartbeatTimer > 0f) return;
            heartbeatTimer = Mathf.Lerp(1.1f, 0.42f, panicShown);
            if (heartbeat != null) heartSource.PlayOneShot(heartbeat, Mathf.Lerp(0.15f, 0.7f, panicShown));
        }

        private void DrawPanic(float w, float h, float now)
        {
            if (panicShown < 0.01f) return;
            if (panicOverlay == null) return;
            // Tepi layar menggelap merah, menyempit dan berdenyut makin cepat seiring panik.
            float pulse = 1f + 0.06f * Mathf.Sin(now * Mathf.Lerp(5f, 14f, panicShown));
            float grow = Mathf.Lerp(1.6f, 1.0f, panicShown) * pulse;
            var r = new Rect(w * 0.5f - w * grow * 0.5f, h * 0.5f - h * grow * 0.5f, w * grow, h * grow);
            Color old = GUI.color;
            GUI.color = new Color(0.12f, 0.02f, 0.06f, Mathf.Clamp01(panicShown * 1.1f));
            GUI.DrawTexture(r, panicOverlay);
            // Tepi di luar tekstur tetap gelap.
            Color edge = new Color(0f, 0f, 0f, GUI.color.a);
            Fill(new Rect(0, 0, w, r.y), edge);
            Fill(new Rect(0, r.yMax, w, h - r.yMax), edge);
            Fill(new Rect(0, 0, r.x, h), edge);
            Fill(new Rect(r.xMax, 0, w - r.xMax, h), edge);
            GUI.color = old;
        }

        private void PlayBlips(int shown, string speaker, float volume)
        {
            if (shown <= 0 || audioSource == null || string.IsNullOrEmpty(speaker)) return;
            blipCounter += shown;
            if (blipCounter < 2) return;
            blipCounter = 0;
            float pitch = speaker switch
            {
                Speaker.Rein => 1.15f,
                Speaker.Gema or Speaker.Unknown => 0.55f,
                Speaker.Mbah => 0.75f,
                Speaker.Bagas => 0.95f,
                Speaker.Ibu => 1.05f,
                Speaker.Pakde => 0.7f,
                Speaker.Nala => 1.35f,
                Speaker.Pengawas or Speaker.Konselor => 0.9f,
                _ => 1.4f,
            };
            audioSource.pitch = pitch + UnityEngine.Random.Range(-0.06f, 0.06f);
            if (blip != null) audioSource.PlayOneShot(blip, blipVolume * volume);
        }

        #endregion

        #region Gambar

        private static Color SpeakerColor(string speaker) => speaker switch
        {
            Speaker.Rein => ReinAccent,
            Speaker.Gema or Speaker.Unknown => GemaColor,
            Speaker.Mbah => new Color(0.95f, 0.78f, 0.5f),
            Speaker.Bagas => new Color(0.5f, 0.75f, 1f),
            Speaker.Ibu => new Color(0.95f, 0.6f, 0.7f),
            Speaker.Pakde => new Color(0.78f, 0.7f, 0.58f),
            Speaker.Nala => new Color(1f, 0.82f, 0.45f),
            Speaker.Pengawas or Speaker.Konselor => new Color(0.7f, 0.85f, 0.78f),
            _ => new Color(0.75f, 0.78f, 0.85f),
        };

        /// <summary>Warna tubuh dan rambut potret (placeholder: sprite Rein yang diwarnai ulang).</summary>
        private static bool PortraitTint(string speaker, out Color body, out Color hair)
        {
            switch (speaker)
            {
                case Speaker.Rein: body = Color.white; hair = global::Rein.Player.PlayerVisuals.CurrentHairColor ?? HairColor; return true;
                case Speaker.Gema:
                case Speaker.Unknown: body = new Color(0.25f, 0.18f, 0.36f); hair = new Color(0.5f, 0.38f, 0.7f); return true;
                case Speaker.Mbah: body = MbahBody; hair = MbahHair; return true;
                case Speaker.Bagas: body = BagasBody; hair = BagasHair; return true;
            }
            body = hair = Color.white;
            return false;
        }

        private void EnsureStyles()
        {
            if (textStyle != null) return;
            panelStyle = FrameStyle(panelFrame);
            paperStyle = FrameStyle(paperFrame);
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, wordWrap = true, richText = true };
            textStyle.normal.textColor = new Color(0.93f, 0.94f, 0.96f);
            glyphStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19, wordWrap = false, richText = false,
                padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0),
                clipping = TextClipping.Overflow,
            };
            speakerStyle = new GUIStyle(textStyle) { fontSize = 17, fontStyle = FontStyle.Bold, wordWrap = false };
            cardStyle = new GUIStyle(textStyle) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            headerStyle = new GUIStyle(textStyle) { fontSize = 15, fontStyle = FontStyle.Bold };
            headerStyle.normal.textColor = AccentColor;
            optionStyle = new GUIStyle(textStyle) { fontSize = 17, padding = new RectOffset(12, 12, 8, 8) };
            optionStyle.hover.textColor = Color.white;
            feedbackStyle = new GUIStyle(textStyle) { fontSize = 17 };
            hintStyle = new GUIStyle(textStyle) { fontSize = 14, alignment = TextAnchor.LowerRight, wordWrap = false };
            hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.5f);
            smallStyle = new GUIStyle(textStyle) { fontSize = 14, wordWrap = false };
            bubbleStyle = new GUIStyle(textStyle) { fontSize = 15, padding = new RectOffset(10, 10, 7, 7) };
            bubbleStyle.normal.textColor = Color.white;
            choicePromptStyle = new GUIStyle(hintStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 15, wordWrap = true };
            SetAllTextColors(choicePromptStyle, new Color(0.98f, 0.9f, 0.74f));
            // Semua state diberi warna yang sama: tanpa ini, teks berubah ke warna hover bawaan (putih)
            // saat kursor mouse berada di atas halaman, sehingga tak terbaca di kertas krem.
            paperTextStyle = new GUIStyle(textStyle);
            SetAllTextColors(paperTextStyle, new Color(0.2f, 0.17f, 0.15f));
            paperHeaderStyle = new GUIStyle(headerStyle);
            SetAllTextColors(paperHeaderStyle, new Color(0.62f, 0.36f, 0.18f));
            paperHintStyle = new GUIStyle(hintStyle) { fontStyle = FontStyle.Bold };
            SetAllTextColors(paperHintStyle, new Color(0.32f, 0.27f, 0.22f));
            smallStyle.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
            foreach (GUIStyle s in new[] { textStyle, glyphStyle, speakerStyle, cardStyle, headerStyle, optionStyle, feedbackStyle,
                         hintStyle, smallStyle, bubbleStyle, choicePromptStyle, paperTextStyle, paperHeaderStyle, paperHintStyle })
                ReinFont.Fix(s);
        }

        private readonly Dictionary<string, string> pixelRichCache = new Dictionary<string, string>();

        /// <summary>
        /// Teks kaya di naskah (mis. kartu) untuk font piksel: &lt;size=N%&gt; diubah ke ukuran piksel kelipatan 16
        /// (lebih kecil = satu tingkat di bawah, lebih besar = dibulatkan ke atas) dan &lt;b&gt; dibuang karena
        /// BoldPixels sudah tebal (tebal sintetis membuat piksel berantakan).
        /// </summary>
        private string PixelRichText(string text, int baseSize)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('<') < 0) return text;
            string key = baseSize + "|" + text;
            if (pixelRichCache.TryGetValue(key, out string cached)) return cached;
            string s = text.Replace("<b>", "").Replace("</b>", "");
            s = System.Text.RegularExpressions.Regex.Replace(s, @"<size=(\d+)%>", m =>
            {
                float pct = float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                int px = pct < 100f ? baseSize - 16 : Mathf.CeilToInt(baseSize * pct / 100f / 16f) * 16;
                return $"<size={Mathf.Max(16, px)}>";
            });
            pixelRichCache[key] = s;
            return s;
        }

        private static void SetAllTextColors(GUIStyle s, Color c)
        {
            s.normal.textColor = s.hover.textColor = s.active.textColor = s.focused.textColor = c;
            s.onNormal.textColor = s.onHover.textColor = s.onActive.textColor = s.onFocused.textColor = c;
        }

        private void OnGUI()
        {
            ReinFont.Apply();
            EnsureStyles();
            float scale = Screen.height / RefHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            float h = RefHeight;

            float now = Time.unscaledTime;
            DrawPanic(w, h, now);
            DrawCinematic(w, h);
            DrawPhone(w, h, now);
            DrawActionPrompt(w, h, now);
            DrawTutorial(w, now);

            if (pages.Count == 0 && !journalOpen)
            {
                DrawIntrusive(scale);
                DrawWhisper(scale, w);
                DrawToast(w);
                return;
            }
            if (pages.Count == 0)
            {
                DrawNote("BUKU CATATAN REIN", StoryJournal.Format(), "↑↓ gulir · Tab tutup", w, h);
                return;
            }

            Page page = pages[0];
            if (page.Opaque) Fill(new Rect(0, 0, w, h), new Color(0.05f, 0.05f, 0.1f, 1f));
            switch (page.Kind)
            {
                case PageKind.Card: DrawCard(page, w, h, now); break;
                case PageKind.Line: DrawLine(page, w, h, now); break;
                case PageKind.Choice: DrawChoice(page, w, h, now); break;
                case PageKind.Message: DrawMessage(page, w, h, now); break;
                case PageKind.Scale: DrawScale(page, w, h, now); break;
                case PageKind.Note:
                    DrawNote(page.Header, page.Text, CanContinue(page, now) ? "↑↓ gulir · C »" : "↑↓ gulir", w, h, true);
                    break;
            }
            DrawSkipHint(page, w, h);
        }

        private static void Fill(Rect r, Color c)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private GUIStyle FrameStyle(Texture2D tex)
        {
            if (tex == null) return null;
            var style = new GUIStyle { border = new RectOffset(frameBorder, frameBorder, frameBorder, frameBorder) };
            style.normal.background = tex;
            return style;
        }

        /// <summary>Panel gelap berbingkai (dialog, pilihan, toast). Tanpa tekstur bingkai: kotak warna polos seperti dulu.</summary>
        private void Panel(Rect r, float alpha = 1f)
        {
            Sorot(r, alpha);
            Color c = panelTint;
            c.a *= alpha;
            if (panelStyle == null) { Fill(r, new Color(PanelColor.r, PanelColor.g, PanelColor.b, PanelColor.a * alpha)); return; }
            DrawFrame(r, c, panelStyle);
        }

        /// <summary>Bayangan gelap dan bingkai emas 2 satuan di sekeliling kotak teks, digambar sebelum kotaknya.</summary>
        private static void Sorot(Rect r, float alpha = 1f)
        {
            Fill(new Rect(r.x + 4, r.y + 5, r.width, r.height), new Color(0f, 0f, 0f, 0.55f * alpha));
            Fill(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), new Color(0.02f, 0.02f, 0.04f, 0.95f * alpha));
            Fill(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(SorotColor.r, SorotColor.g, SorotColor.b, alpha));
        }

        private void Paper(Rect r)
        {
            if (paperStyle == null) Fill(r, PaperColor);
            else DrawFrame(r, Color.white, paperStyle);
        }

        private static void DrawFrame(Rect r, Color c, GUIStyle style)
        {
            if (Event.current.type != EventType.Repaint || r.width <= 0f || r.height <= 0f) return;
            Color old = GUI.color;
            GUI.color = c;
            style.Draw(r, false, false, false, false);
            GUI.color = old;
        }

        private static void DrawSprite(Rect r, Sprite s, Color c)
        {
            if (s == null) return;
            Texture2D tex = s.texture;
            Rect tr = s.textureRect;
            var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTextureWithTexCoords(r, tex, uv);
            GUI.color = old;
        }

        private void DrawSkipHint(Page page, float w, float h)
        {
            if (!CanSkip(page)) return;
            string text = page.Kind == PageKind.Line ? "Tahan C untuk mempercepat  ·  tahan Esc untuk melewati" : "Tahan Esc untuk melewati";
            // Di bawah kotak dialog (kotak berakhir 18 satuan dari tepi bawah), supaya tidak menumpuk dengan bingkainya.
            float tw = smallStyle.CalcSize(new GUIContent(text)).x;
            Fill(new Rect(18, h - 21, tw + 14, 21), new Color(0.02f, 0.02f, 0.05f, 0.85f));
            GUI.Label(new Rect(24, h - 21, w, 21), text, smallStyle);
            if (skipHold > 0f) Fill(new Rect(24, h - 12, 220f * Mathf.Clamp01(skipHold / skipHoldTime), 3), AccentColor);
        }

        private void DrawCard(Page page, float w, float h, float now)
        {
            Fill(new Rect(0, 0, w, h), Color.black);
            float a = Mathf.Clamp01((now - pageStart) / 0.6f);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.Label(new Rect(w * 0.12f, 0, w * 0.76f, h), PixelRichText(page.Text, cardStyle.fontSize), cardStyle);
            GUI.color = old;
            if (CanContinue(page, now)) DrawBlinkingHint(new Rect(0, 0, w - 24, h - 16), now);
        }

        /// <summary>
        /// Layar ponsel di tengah: nama kontak di atas, gelembung chat dari bawah ke atas.
        /// Pesan terbaru dari Rein muncul huruf demi huruf (sedang mengetik).
        /// </summary>
        private GUIStyle chatTimeStyle, chatNameStyle, chatSubStyle, chatAvatarStyle;

        // Aset ponsel (Aseprite, sumber di Docs/Aset/Sumber_Aseprite/UI/Ponsel, PNG di Resources/UI/Ponsel).
        private static Texture2D tombolTex;
        private static Texture2D TombolTex => tombolTex != null ? tombolTex : tombolTex = Rein.Core.AsetGambar.Tekstur("UI/Tombol");
        private static Texture2D hpBadan, hpKamera, hpIkon, hpBulat, hpGelembung, hpEkor, hpPola, panahLanjut;
        private const int IkonSinyal = 0, IkonBaterai = 1, IkonAngkat = 2, IkonTolak = 3, IkonKirim = 4, IkonCentang = 5, IkonKembali = 6;

        private static void MuatAsetPonsel()
        {
            if (hpBadan != null) return;
            hpBadan = Rein.Core.AsetGambar.Tekstur("UI/Ponsel/Ponsel_Badan");
            hpKamera = Rein.Core.AsetGambar.Tekstur("UI/Ponsel/Ponsel_Kamera");
            hpIkon = Rein.Core.AsetGambar.Tekstur("UI/Ponsel/Ponsel_Ikon");
            hpBulat = Rein.Core.AsetGambar.Tekstur("UI/Ponsel/Ponsel_Bulat");
            hpGelembung = Rein.Core.AsetGambar.Tekstur("UI/Ponsel/Ponsel_Gelembung");
            hpEkor = Rein.Core.AsetGambar.Tekstur("UI/Ponsel/Ponsel_Ekor");
            hpPola = Rein.Core.AsetGambar.Tekstur("UI/Ponsel/Ponsel_Pola");
            panahLanjut = Rein.Core.AsetGambar.Tekstur("UI/Panah_Lanjut");
            foreach (var t in new[] { hpBadan, hpKamera, hpIkon, hpBulat, hpGelembung, hpEkor, hpPola, panahLanjut })
                if (t != null) t.filterMode = FilterMode.Point;
            if (hpPola != null) hpPola.wrapMode = TextureWrapMode.Repeat;
        }

        /// <summary>Menggambar satu bagian lembar gambar mendatar (bingkai ke-<paramref name="i"/> dari <paramref name="n"/>).</summary>
        private static void Potong(Rect r, Texture2D tex, int i, int n, Color c)
        {
            if (tex == null || Event.current.type != EventType.Repaint) return;
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTextureWithTexCoords(r, tex, new Rect((float)i / n, 0f, 1f / n, 1f));
            GUI.color = old;
        }

        private static void Ikon(Vector2 tengah, float skala, int i, Color c) =>
            Potong(new Rect(Mathf.Round(tengah.x - 5.5f * skala), Mathf.Round(tengah.y - 5.5f * skala), 11f * skala, 11f * skala), hpIkon, i, 7, c);

        private static void Bulat(Rect r, Color c) => Potong(r, hpBulat, 0, 1, c);

        /// <summary>Badan ponsel: bingkai logam, badan hitam, dan layar, satu gambar 9 potong.</summary>
        private static void BadanPonsel(Rect phone, float a, float skala)
        {
            Rein.Core.AsetGambar.Bingkai9(phone, hpBadan, 7, skala, new Color(1f, 1f, 1f, a));
            float kw = 16f * skala, kh = 5f * skala;
            Potong(new Rect(Mathf.Round(phone.center.x - kw * 0.5f), phone.y + 5f * skala, kw, kh), hpKamera, 0, 1, new Color(1f, 1f, 1f, a));
        }

        /// <summary>Persegi bersudut tumpul ala piksel (sudut dibangun dari anak tangga 1 unit).</summary>
        private static void RoundFill(Rect r, Color c, float rad)
        {
            rad = Mathf.Min(rad, r.width * 0.5f, r.height * 0.5f);
            Fill(new Rect(r.x, r.y + rad, r.width, r.height - rad * 2f), c);
            for (float k = 0f; k < rad; k += 1f)
            {
                float d = rad - k - 0.5f;
                float inset = rad - Mathf.Sqrt(Mathf.Max(0f, rad * rad - d * d));
                inset = Mathf.Round(inset);
                Fill(new Rect(r.x + inset, r.y + k, r.width - inset * 2f, 1f), c);
                Fill(new Rect(r.x + inset, r.yMax - k - 1f, r.width - inset * 2f, 1f), c);
            }
        }

        private void EnsureChatStyles()
        {
            if (chatTimeStyle != null) return;
            chatTimeStyle = new GUIStyle(smallStyle) { fontSize = 10, alignment = TextAnchor.LowerRight, wordWrap = false };
            chatTimeStyle.normal.textColor = new Color(1f, 1f, 1f, 0.55f);
            chatNameStyle = new GUIStyle(speakerStyle) { fontSize = 16, alignment = TextAnchor.LowerLeft };
            chatNameStyle.normal.textColor = new Color(0.95f, 0.96f, 1f);
            chatSubStyle = new GUIStyle(smallStyle) { fontSize = 11, alignment = TextAnchor.UpperLeft };
            chatSubStyle.normal.textColor = new Color(0.62f, 0.85f, 0.72f);
            chatAvatarStyle = new GUIStyle(speakerStyle) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            chatAvatarStyle.normal.textColor = new Color(0.08f, 0.08f, 0.12f);
        }

        /// <summary>Pesan ponsel bergaya aplikasi chat: bilah status, kepala obrolan, gelembung berekor, jam, dan kolom ketik.</summary>
        private void DrawMessage(Page page, float w, float h, float now)
        {
            EnsureChatStyles();
            float t = now - pageStart;
            bool first = page.Thread.Count == 1;
            float appear = first ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.3f)) : 1f;
            Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.6f * appear));
            Color A(Color c) { c.a *= appear; return c; }

            const float pw = 284f, ph = 470f;
            var phone = new Rect(Mathf.Round(w * 0.5f - pw * 0.5f), Mathf.Round((h - ph) * 0.5f + (1f - appear) * 60f), pw, ph);
            MuatAsetPonsel();
            BadanPonsel(phone, appear, 3f);
            var screen = new Rect(phone.x + 12, phone.y + 12, pw - 24, ph - 24);

            // Bilah status
            var status = new Rect(screen.x + 14, screen.y + 4, screen.width - 28, 18);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, appear);
            var st = new GUIStyle(chatTimeStyle) { alignment = TextAnchor.MiddleLeft, fontSize = 11 };
            st.normal.textColor = new Color(0.9f, 0.92f, 0.96f);
            Ikon(new Vector2(status.xMax - 32, status.center.y), 1f, IkonSinyal, A(new Color(0.9f, 0.92f, 0.96f)));
            Ikon(new Vector2(status.xMax - 10, status.center.y), 1f, IkonBaterai, A(new Color(0.9f, 0.92f, 0.96f)));

            // Kepala obrolan
            var head = new Rect(screen.x, status.yMax + 4, screen.width, 48);
            Fill(head, A(new Color(0.11f, 0.14f, 0.2f)));
            Fill(new Rect(head.x, head.yMax, head.width, 1), A(new Color(1f, 1f, 1f, 0.06f)));
            Ikon(new Vector2(head.x + 13, head.center.y), 1f, IkonKembali, A(new Color(0.7f, 0.85f, 1f)));
            var av = new Rect(head.x + 24, head.y + 8, 30, 30);
            Bulat(av, A(SpeakerColor(page.Header)));
            string nama = string.IsNullOrEmpty(page.Header) ? "?" : page.Header;
            GUI.Label(av, nama.Substring(0, 1).ToUpper(), chatAvatarStyle);
            GUI.Label(new Rect(av.xMax + 10, head.y + 4, head.width - 90, 22), nama, chatNameStyle);
            bool mengetik = page.ThreadOut[page.Thread.Count - 1] == false && !first && t < 0.25f;
            GUI.Label(new Rect(av.xMax + 10, head.y + 26, head.width - 90, 16), mengetik ? "mengetik..." : "online", chatSubStyle);

            // Kolom ketik
            var input = new Rect(screen.x + 10, screen.yMax - 44, screen.width - 56, 32);
            Rein.Core.AsetGambar.Bingkai9(input, hpGelembung, 4, 2f, A(new Color(0.15f, 0.18f, 0.25f)));
            var ph2 = new GUIStyle(chatSubStyle) { alignment = TextAnchor.MiddleLeft, fontSize = 12 };
            ph2.normal.textColor = new Color(1f, 1f, 1f, 0.35f);
            GUI.Label(new Rect(input.x + 14, input.y, input.width - 20, input.height), "Ketik pesan", ph2);
            var send = new Rect(input.xMax + 8, input.y, 32, 32);
            Bulat(send, A(new Color(0.2f, 0.62f, 0.5f)));
            Ikon(send.center + new Vector2(1f, 0f), 1f, IkonKirim, A(Color.white));

            // Latar obrolan dengan pola titik tipis
            var chat = new Rect(screen.x, head.yMax + 1, screen.width, input.y - 8 - head.yMax);
            if (hpPola != null && Event.current.type == EventType.Repaint)
            {
                GUI.color = new Color(1f, 1f, 1f, appear);
                GUI.DrawTextureWithTexCoords(chat, hpPola, new Rect(0f, 0f, chat.width / hpPola.width, chat.height / hpPola.height));
            }

            // Gelembung dari yang terbaru (bawah) ke atas
            float maxW = chat.width * 0.74f;
            float y = chat.yMax - 4f;
            for (int i = page.Thread.Count - 1; i >= 0; i--)
            {
                bool outgoing = page.ThreadOut[i];
                string text = page.Thread[i];
                bool newest = i == page.Thread.Count - 1;
                float alpha = 1f;
                if (newest && outgoing && !CanSkip(page))
                {
                    int shown = Mathf.Clamp(Mathf.FloorToInt((t - 0.5f) / MessageTypeSpeed), 0, text.Length);
                    if (shown == 0) text = "mengetik...";
                    else if (shown < text.Length) text = text.Substring(0, shown);
                }
                else if (newest && !first) alpha = Mathf.Clamp01(t / 0.25f);

                var content = new GUIContent(text.Replace("*", "").Replace("~", ""));
                float bw = Mathf.Clamp(bubbleStyle.CalcSize(content).x, 64f, maxW);
                float bh = bubbleStyle.CalcHeight(content, bw) + 12f;               // ruang untuk jam
                y -= bh;
                if (y < chat.y + 6f) break;
                float slide = newest && !first ? (1f - alpha) * 10f : 0f;
                var r = new Rect(outgoing ? chat.xMax - 12f - bw : chat.x + 12f, y + slide, bw, bh);
                Color bc = outgoing ? new Color(0.16f, 0.43f, 0.37f) : new Color(0.2f, 0.24f, 0.32f);
                bc.a = alpha * appear;
                Rein.Core.AsetGambar.Bingkai9(r, hpGelembung, 4, 2f, bc);
                // ekor gelembung di sudut bawah
                Potong(outgoing ? new Rect(r.xMax - 6, r.yMax - 8, 10, 8) : new Rect(r.x - 4, r.yMax - 8, 10, 8), hpEkor, outgoing ? 0 : 1, 2, bc);
                GUI.color = new Color(1f, 1f, 1f, alpha * appear);
                GUI.Label(new Rect(r.x, r.y, r.width, r.height - 12f), content, bubbleStyle);
                if (outgoing)
                {
                    Ikon(new Vector2(r.xMax - 12, r.yMax - 8), 1f, IkonCentang, new Color(0.55f, 0.85f, 1f, alpha * appear));
                }
                GUI.color = new Color(1f, 1f, 1f, appear);
                y -= 7f;
            }
            GUI.color = old;
            if (CanContinue(page, now)) DrawBlinkingHint(new Rect(0, 0, phone.xMax + 70, phone.yMax), now);
        }

        // ------------------------------------------------------------------ Sinematik

        /// <summary>Filter kenangan (sepia + vinyet hangat) selama kilas balik: "memory_on" / "memory_off".</summary>
        private bool memoryFilter;
        private float memoryShown;

        private void OnEnable() => StoryEvent += OnOwnStoryEvent;
        private void OnDisable() => StoryEvent -= OnOwnStoryEvent;

        private void OnOwnStoryEvent(string name)
        {
            if (name == "memory_on") memoryFilter = true;
            else if (name == "memory_off") memoryFilter = false;
        }

        /// <summary>Bilah hitam atas-bawah selama cutscene.</summary>
        public bool Letterbox { get; set; }

        private float letterbox;
        private float fadeAlpha;
        private float fadeFrom, fadeTo, fadeStart, fadeDuration;
        private float flashUntil, flashDuration;

        private string phoneCaller, phoneResult;
        private float phoneStart, phoneRingEnd, phoneEnd = -1f;
        private float nextBuzz;

        /// <summary>Kilatan putih yang memudar (kenangan yang tiba-tiba menyerbu).</summary>
        public void Flash(float seconds)
        {
            flashDuration = Mathf.Max(0.05f, seconds);
            flashUntil = Time.unscaledTime + flashDuration;
        }

        /// <summary>Layar menggelap ke hitam (1) atau kembali terang (0).</summary>
        public void FadeTo(float alpha, float seconds)
        {
            fadeFrom = fadeAlpha;
            fadeTo = alpha;
            fadeStart = Time.unscaledTime;
            fadeDuration = seconds;
            if (seconds <= 0f) fadeAlpha = alpha;
        }

        /// <summary>
        /// Kamera zoom in saat cutscene (bilah sinematik tampil) atau saat dialog berlangsung,
        /// dan menaikkan framing saat kotak dialog tampil agar tokoh tidak tertutup teks.
        /// </summary>
        private void UpdateCameraRequest()
        {
            if (cameraFollow == null) return;
            bool dialogue = pages.Count > 0 && pages[0].Kind is PageKind.Line or PageKind.Choice or PageKind.Note;
            cameraFollow.ZoomWanted = Letterbox || dialogue;
            cameraFollow.DialogueFraming = pages.Count > 0 && pages[0].Kind == PageKind.Line;
        }

        private void UpdateCinematic(float dt)
        {
            letterbox = Mathf.MoveTowards(letterbox, Letterbox ? 1f : 0f, dt * 2.5f);
            memoryShown = Mathf.MoveTowards(memoryShown, memoryFilter ? 1f : 0f, dt * 1.5f);
            if (fadeDuration > 0f)
                fadeAlpha = Mathf.Lerp(fadeFrom, fadeTo, Mathf.Clamp01((Time.unscaledTime - fadeStart) / fadeDuration));
        }

        private void DrawCinematic(float w, float h)
        {
            if (memoryShown > 0.01f)
            {
                Fill(new Rect(0, 0, w, h), new Color(0.62f, 0.42f, 0.2f, 0.3f * memoryShown));
                Color old = GUI.color;
                GUI.color = new Color(0.2f, 0.11f, 0.04f, 0.85f * memoryShown);
                if (vignette != null) GUI.DrawTexture(new Rect(-w * 0.1f, -h * 0.1f, w * 1.2f, h * 1.2f), vignette);
                GUI.color = old;
            }
            if (letterbox > 0f)
            {
                float bar = Mathf.SmoothStep(0f, 1f, letterbox) * 44f;
                Fill(new Rect(0, 0, w, bar), Color.black);
                Fill(new Rect(0, h - bar, w, bar), Color.black);
                CutscenePlayer cp = CutscenePlayer.Instance;
                if (cp != null && cp.CanSkip && pages.Count == 0)
                {
                    GUI.Label(new Rect(24, h - 34, w, 20), "Tahan Esc untuk melewati", smallStyle);
                    if (cp.SkipProgress > 0f) Fill(new Rect(24, h - 12, 220f * cp.SkipProgress, 3), AccentColor);
                }
            }
            if (fadeAlpha > 0.001f) Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, fadeAlpha));
            float flash = (flashUntil - Time.unscaledTime) / flashDuration;
            if (flash > 0f) Fill(new Rect(0, 0, w, h), new Color(1f, 0.97f, 0.92f, Mathf.Clamp01(flash) * 0.9f));
        }

        private void UpdatePhone()
        {
            float now = Time.unscaledTime;
            // Dering berhenti begitu panggilan diangkat / ditolak.
            if (ringSource != null && ringSource.isPlaying && now >= phoneRingEnd) ringSource.Stop();
            if (now >= phoneRingEnd || audioSource == null || now < nextBuzz) return;
            nextBuzz = now + 0.8f;
            audioSource.pitch = 1f;
            if (ring != null && ringSource != null)
            {
                // Satu dering ±1,3 detik; diulang setelah selesai, jadi tiap dua getaran.
                if (!ringSource.isPlaying) { ringSource.clip = ring; ringSource.volume = 0.5f; ringSource.Play(); }
            }
            else if (buzz != null) audioSource.PlayOneShot(buzz, 0.5f);
            if (cameraFollow != null) cameraFollow.Shake(0.25f, 0.04f);
        }

        /// <summary>Ponsel di bawah tengah layar: bergetar saat berdering, lalu menampilkan hasil panggilan.</summary>
        private void DrawPhone(float w, float h, float now)
        {
            if (now >= phoneEnd || string.IsNullOrEmpty(phoneCaller)) return;
            EnsureChatStyles();
            bool ringing = now < phoneRingEnd;
            float a = Mathf.Clamp01((now - phoneStart) / 0.25f) * Mathf.Clamp01((phoneEnd - now) / 0.4f);
            Color A(Color c) { c.a *= a; return c; }
            // Getar: geser kiri-kanan cepat dalam semburan 0,35 detik.
            float burst = ringing && (now - phoneStart) % 0.8f < 0.35f ? 1f : 0f;
            float jitter = Mathf.Round(Mathf.Sin(now * 90f) * 3f * burst);

            const float pw = 176f, ph = 300f;
            var phone = new Rect(Mathf.Round(w * 0.5f - pw * 0.5f) + jitter, h - ph - 36f + (1f - a) * 30f, pw, ph);
            MuatAsetPonsel();
            BadanPonsel(phone, a, 2f);
            var screen = new Rect(phone.x + 8, phone.y + 8, pw - 16, ph - 16);

            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            var st = new GUIStyle(chatTimeStyle) { alignment = TextAnchor.MiddleLeft, fontSize = 10 };
            st.normal.textColor = new Color(0.9f, 0.92f, 0.96f);
            Ikon(new Vector2(screen.xMax - 14, screen.y + 10), 1f, IkonBaterai, A(new Color(0.9f, 0.92f, 0.96f)));

            var label = new GUIStyle(chatSubStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 11 };
            label.normal.textColor = new Color(1f, 1f, 1f, 0.6f);
            GUI.Label(new Rect(screen.x, screen.y + 24, screen.width, 16), ringing ? "Panggilan masuk" : "Panggilan", label);

            // Avatar besar; saat berdering dikelilingi cincin yang berdenyut keluar.
            Color warna = SpeakerColor(phoneCaller);
            var av = new Rect(screen.center.x - 30, screen.y + 52, 60, 60);
            if (ringing)
                for (int k = 0; k < 2; k++)
                {
                    float f = Mathf.Repeat((now - phoneStart) * 0.9f + k * 0.5f, 1f);
                    float rr = 30f + f * 22f;
                    Bulat(new Rect(av.center.x - rr, av.center.y - rr, rr * 2f, rr * 2f), A(new Color(warna.r, warna.g, warna.b, 0.22f * (1f - f))));
                }
            Bulat(av, A(warna));
            GUI.Label(av, phoneCaller.Substring(0, 1).ToUpper(), new GUIStyle(chatAvatarStyle) { fontSize = 26 });
            var nama = new GUIStyle(chatNameStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 17 };
            GUI.Label(new Rect(screen.x, av.yMax + 14, screen.width, 22), phoneCaller, nama);

            string status; Color statusColor;
            if (ringing) { status = "memanggil" + new string('.', 1 + (int)(now * 3f) % 3); statusColor = new Color(1f, 1f, 1f, 0.7f); }
            else if (phoneResult == "angkat") { status = "tersambung"; statusColor = CorrectColor; }
            else { status = "panggilan ditolak"; statusColor = WrongColor; }
            var sst = new GUIStyle(chatSubStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
            sst.normal.textColor = statusColor;
            GUI.Label(new Rect(screen.x, av.yMax + 36, screen.width, 18), status, sst);

            // Tombol tolak (merah) dan angkat (hijau); tombol yang dipilih membesar, yang lain meredup.
            bool angkat = phoneResult == "angkat";
            float tPilih = ringing ? 0f : Mathf.Clamp01((now - phoneRingEnd) / 0.25f);
            for (int k = 0; k < 2; k++)
            {
                bool hijau = k == 1;
                bool dipilih = hijau == angkat;
                float skala = 1f + (dipilih ? 0.2f : -0.15f) * tPilih;
                float r = 19f * skala;
                float bounce = ringing && hijau ? Mathf.Abs(Mathf.Sin(now * 6f)) * 3f : 0f;
                var c = new Vector2(screen.center.x + (hijau ? 38f : -38f), screen.yMax - 40f - bounce);
                Color bc = hijau ? new Color(0.25f, 0.72f, 0.42f) : new Color(0.88f, 0.3f, 0.3f);
                bc.a = a * (dipilih || ringing ? 1f : 1f - 0.6f * tPilih);
                Bulat(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), bc);
                // Ikon gagang telepon (aset): terbuka ke bawah untuk angkat, terbalik untuk tolak.
                Ikon(c, 2f, hijau ? IkonAngkat : IkonTolak, new Color(1f, 1f, 1f, bc.a));
            }
            GUI.color = old;
        }

        private static void DrawLine(Vector2 from, Vector2 to, Color color, float width)
        {
            Vector2 d = to - from;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Matrix4x4 m = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, from);
            Fill(new Rect(from.x, from.y - width * 0.5f, d.magnitude, width), color);
            GUI.matrix = m;
        }

        /// <summary>Penanda "lanjut": segitiga emas kecil yang memantul di sudut kanan bawah kotak.</summary>
        private void DrawBlinkingHint(Rect area, float now)
        {
            float bounce = Mathf.Abs(Mathf.Sin(now * 5f)) * 4f;
            float cx = area.xMax - 14f, cy = area.yMax - 16f + bounce;
            MuatAsetPonsel();
            Potong(new Rect(cx - 14f, cy - 4f, 28f, 14f), panahLanjut, 0, 1, SorotColor);
        }

        /// <summary>Ukuran teks (satuan acuan) bila digambar tajam dengan <see cref="CrispLabel"/>.</summary>
        private static Vector2 CrispSize(string text, GUIStyle style, int size)
        {
            float ui = Mathf.Max(0.01f, GUI.matrix.m00);
            int old = style.fontSize;
            style.fontSize = ReinFont.Px(size * ui);
            Vector2 v = style.CalcSize(new GUIContent(text)) / ui;
            style.fontSize = old;
            return v;
        }

        /// <summary>Label yang digambar pada resolusi layar asli supaya huruf piksel tetap tajam.</summary>
        private static void CrispLabel(Rect r, string text, GUIStyle style, int size, Color color, TextAnchor anchor)
        {
            Matrix4x4 m = GUI.matrix;
            float ui = Mathf.Max(0.01f, m.m00);
            int oldSize = style.fontSize;
            TextAnchor oldAnchor = style.alignment;
            Color oldColor = style.normal.textColor;
            style.fontSize = ReinFont.Px(size * ui);
            style.alignment = anchor;
            style.normal.textColor = color;
            Vector3 p = m.MultiplyPoint3x4(new Vector3(r.x, r.y, 0f));
            GUI.matrix = Matrix4x4.identity;
            GUI.Label(new Rect(Mathf.Round(p.x), Mathf.Round(p.y), r.width * ui, r.height * ui), text, style);
            GUI.matrix = m;
            style.fontSize = oldSize;
            style.alignment = oldAnchor;
            style.normal.textColor = oldColor;
        }

        private void DrawLine(Page page, float w, float h, float now)
        {
            var box = new Rect(32, h - 158, w - 64, 140);
            float textX = SpeakerBox(box, page.Speaker, now, !lineTw.Done, out float y, page.Mood);

            Color baseColor = page.Speaker switch
            {
                Speaker.Gema or Speaker.Unknown => new Color(0.86f, 0.8f, 0.96f),
                Speaker.Mbah => new Color(0.98f, 0.93f, 0.84f),
                _ => new Color(0.93f, 0.94f, 0.96f),
            };
            DrawGlyphs(lineTw, new Rect(textX, y, box.xMax - textX - 24, box.yMax - y - 8), glyphStyle, 19,
                baseColor, Speaker.IsShadow(page.Speaker), now, 1f, true);

            if (CanContinue(page, now)) DrawBlinkingHint(new Rect(box.x, box.y, box.width - 14, box.height - 8), now);
        }

        /// <summary>
        /// Kotak dialog + potret + nama pembicara. Dengan PNG Art/UI/Dialog: kotak bergaya pixel art, potret dalam
        /// bingkai, dan tab nama berwarna pembicara di tepi atas. Tanpa PNG: panel lama dengan garis warna di kiri.
        /// </summary>
        /// <returns>Posisi x awal teks; <paramref name="textY"/> = posisi y awal teks.</returns>
        private float SpeakerBox(Rect box, string who, float now, bool talking, out float textY, string mood = null)
        {
            if (dialogBox == null)
            {
                Panel(box);
                Fill(new Rect(box.x + 4, box.y + 6, 4, box.height - 12), SpeakerColor(who));
                float tx = box.x + 20;
                if (DrawPortrait(new Rect(box.x + 18, box.y + 20, 64, 96), who, now, talking, mood)) tx = box.x + 100;
                textY = box.y + 12;
                if (!string.IsNullOrEmpty(who))
                {
                    speakerStyle.normal.textColor = SpeakerColor(who);
                    GUI.Label(new Rect(tx, textY, box.width - 40, 24), who, speakerStyle);
                    textY += 30;
                }
                return tx;
            }

            // Tata letak tetap mengikuti gambar (1 piksel gambar = 2 satuan UI): sumur potret di piksel 8–57 × 8–61,
            // teks mulai piksel 70, tab nama di atas teks.
            bool portrait = reinBody != null && PortraitTint(who, out _, out _);
            Texture2D tex = portrait || dialogBoxPlain == null ? dialogBox : dialogBoxPlain;
            Sorot(box);
            DrawNine(box, NineStyle(tex, portrait ? DialogBorderPortrait : DialogBorderPlain), Color.white);
            float textX = box.x + (portrait ? 140 : 28);
            if (portrait) DrawPortrait(new Rect(box.x + 16, box.y + 16, 100, 108), who, now, talking, mood);
            if (!string.IsNullOrEmpty(who))
            {
                // Nama pembicara digambar tajam pada resolusi layar dan tab-nya mengikuti panjang nama.
                float nameW = CrispSize(who, speakerStyle, 18).x;
                var tab = new Rect(textX - 8, box.y - 16, Mathf.Max(96f, nameW + 28f), 30);
                if (dialogName != null) DrawNine(tab, NineStyle(dialogName, new RectOffset(4, 4, 4, 4)), SpeakerColor(who));
                else Fill(tab, SpeakerColor(who));
                CrispLabel(new Rect(tab.x + 14, tab.y, tab.width - 14, tab.height - 4), who, speakerStyle, 18,
                    new Color(0.07f, 0.07f, 0.11f), TextAnchor.MiddleLeft);
            }
            textY = box.y + 26;
            return textX;
        }

        // RectOffset tidak boleh dibuat di penginisialisasi statis MonoBehaviour: dibuat saat dipakai (gayanya di-cache).
        private static RectOffset DialogBorderPortrait => new(64, 10, 10, 10);
        private static RectOffset DialogBorderPlain => new(10, 10, 10, 10);
        private readonly Dictionary<Texture2D, GUIStyle> nineStyles = new();

        private GUIStyle NineStyle(Texture2D tex, RectOffset border)
        {
            if (!nineStyles.TryGetValue(tex, out GUIStyle s))
            {
                s = new GUIStyle { border = border };
                s.normal.background = tex;
                nineStyles[tex] = s;
            }
            return s;
        }

        /// <summary>9-slice digambar 2× (1 piksel gambar = 1 piksel dunia gim pada layar 480×270).</summary>
        private static void DrawNine(Rect r, GUIStyle style, Color c)
        {
            if (Event.current.type != EventType.Repaint || r.width <= 0f || r.height <= 0f) return;
            const float px = 2f;
            Matrix4x4 m = GUI.matrix;
            GUI.matrix = m * Matrix4x4.Scale(new Vector3(px, px, 1f));
            Color old = GUI.color;
            GUI.color = c;
            style.Draw(new Rect(r.x / px, r.y / px, r.width / px, r.height / px), false, false, false, false);
            GUI.color = old;
            GUI.matrix = m;
        }

        /// <returns>true jika ada potret yang digambar.</returns>
        private bool DrawPortrait(Rect r, string speaker, float now, bool talking, string mood = null)
        {
            if (reinBody == null || !PortraitTint(speaker, out Color body, out Color hair)) return false;

            if (Speaker.IsShadow(speaker))
            {
                r.x += (Mathf.PerlinNoise(now * 9f, 0f) - 0.5f) * 3f;
                r.y += (Mathf.PerlinNoise(0f, now * 9f) - 0.5f) * 3f;
                float flick = 0.75f + 0.25f * Mathf.Sin(now * 11f);
                body.a = hair.a = flick;
            }
            else if (talking)
            {
                r.y -= Mathf.Abs(Mathf.Sin(now * 12f)) * 3f;
            }
            Sprite sb = reinBody, sh = reinHair;
            if (speaker == Speaker.Rein)
            {
                if (string.IsNullOrEmpty(mood)) mood = "netral";
                Sprite ekspresi = EkspresiRein(mood);
                // Potret ekspresi wajib 18×32, sama dengan sprite Rein, supaya ukuran piksel konsisten.
                if (ekspresi != null && ekspresi.rect.size == reinBody.rect.size) sb = ekspresi;
                // Gerak kecil potret menurut emosi: gemetar saat cemas/kaget, tersentak saat marah,
                // dan turun pelan saat sedih/menangis.
                switch (mood)
                {
                    case "cemas": case "kaget":
                        r.x += (Mathf.PerlinNoise(now * 14f, 3f) - 0.5f) * 2.5f;
                        break;
                    case "marah":
                        r.x += (Mathf.PerlinNoise(now * 20f, 7f) - 0.5f) * 3.5f;
                        break;
                    case "sedih": case "menangis":
                        r.y += 3f + Mathf.Sin(now * 1.5f) * 1.5f;
                        break;
                }
            }
            Sprite npc = speaker == Speaker.Mbah ? mbahPortrait : speaker == Speaker.Bagas ? bagasPortrait : null;
            if (npc != null) { sb = npc; sh = null; body = new Color(1f, 1f, 1f, body.a); }
            // Potret setengah badan: hanya bagian atas sprite (kepala dan bahu) yang digambar, diperbesar dengan
            // kelipatan bulat supaya piksel tetap rata, rata bawah dan tengah di dalam sumur potret.
            float rows = Mathf.Min(sb.rect.height, PortraitRows);
            float k = Mathf.Max(1f, Mathf.Floor(Mathf.Min(r.width / sb.rect.width, r.height / rows)));
            float pw = sb.rect.width * k, ph = rows * k;
            r = new Rect(r.x + (r.width - pw) * 0.5f, r.yMax - ph, pw, ph);
            DrawSpriteTop(r, sb, body, rows);
            DrawSpriteTop(r, sh, hair, rows);
            return true;
        }

        private static readonly Dictionary<string, Sprite> ekspresiCache = new();

        /// <summary>
        /// Potret ekspresi Rein dari Resources/Potret/Rein_&lt;mood&gt;.png (mood: netral, cemas, sedih, menangis, marah, bahagia, capek, tekad,
        /// lega, kaget). Berkas berukuran 18×32 (lapis badan saja; rambut tetap dari sprite rambut Rein).
        /// Bila berkas tidak ada, kembali null dan sprite badan biasa yang dipakai.
        /// </summary>
        private static Sprite EkspresiRein(string mood)
        {
            if (ekspresiCache.TryGetValue(mood, out Sprite s)) return s;
            s = Resources.Load<Sprite>("Potret/Rein_" + mood);
            ekspresiCache[mood] = s;
            return s;
        }

        /// <summary>Jumlah baris piksel teratas sprite karakter (18×32) yang dipakai sebagai potret.</summary>
        private const float PortraitRows = 24f;

        /// <summary>Menggambar hanya <paramref name="rows"/> baris piksel teratas dari sebuah sprite.</summary>
        private static void DrawSpriteTop(Rect r, Sprite s, Color c, float rows)
        {
            if (s == null) return;
            Texture2D tex = s.texture;
            Rect tr = s.textureRect;
            float h = Mathf.Min(rows, tr.height);
            var uv = new Rect(tr.x / tex.width, (tr.yMax - h) / tex.height, tr.width / tex.width, h / tex.height);
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTextureWithTexCoords(r, tex, uv);
            GUI.color = old;
        }

        private float GlyphWidth(char c, GUIStyle style)
        {
            int key = c | (style.fontSize << 16);
            if (glyphWidths.TryGetValue(key, out float wdt)) return wdt;
            if (c == ' ')
                wdt = style.CalcSize(new GUIContent("a a")).x - style.CalcSize(new GUIContent("aa")).x;
            else
                wdt = style.CalcSize(new GUIContent(GlyphString(c))).x;
            glyphWidths[key] = wdt;
            return wdt;
        }

        private string GlyphString(char c)
        {
            if (!glyphStrings.TryGetValue(c, out string s)) glyphStrings[c] = s = c.ToString();
            return s;
        }

        /// <summary>Menata dan menggambar teks typewriter huruf per huruf. Mengembalikan (lebar, tinggi) teks.</summary>
        private Vector2 DrawGlyphs(Typewriter tw, Rect area, GUIStyle style, int fontSize, Color baseColor,
                                 bool shakeAll, float now, float alpha, bool draw)
        {
            // Huruf digambar langsung pada resolusi layar (bukan diperbesar dari ukuran acuan) dengan ukuran
            // kelipatan 16, supaya font piksel tetap tajam dan tidak harus sekecil 16 px acuan.
            // Ukuran tata letak tetap dalam satuan acuan (dibagi skala UI).
            Matrix4x4 uiMatrix = GUI.matrix;
            float ui = Mathf.Max(0.01f, uiMatrix.m00);
            style.fontSize = ReinFont.Px(fontSize * ui);
            float lineH = style.fontSize * 1.35f / ui;
            float x = area.x, y = area.y, maxX = area.x;
            bool repaint = Event.current.type == EventType.Repaint;
            if (draw && repaint) GUI.matrix = Matrix4x4.identity;
            int i = 0;
            while (i < tw.Count)
            {
                char c = tw.Chars[i];
                if (c == '\n') { x = area.x; y += lineH; i++; continue; }
                if (c == ' ')
                {
                    if (x > area.x) x += GlyphWidth(' ', style) / ui;
                    i++;
                    continue;
                }

                int j = i;
                float wordW = 0f;
                while (j < tw.Count && tw.Chars[j] != ' ' && tw.Chars[j] != '\n') wordW += GlyphWidth(tw.Chars[j++], style) / ui;
                if (x + wordW > area.xMax && x > area.x) { x = area.x; y += lineH; }

                for (int k = i; k < j; k++)
                {
                    float gw = GlyphWidth(tw.Chars[k], style) / ui;
                    if (draw && repaint && k < tw.Revealed)
                    {
                        float a = Mathf.Clamp01((now - tw.ShownAt[k]) / 0.1f);
                        float yo = (1f - a) * 4f;
                        Vector2 off = Vector2.zero;
                        if (shakeAll || (tw.Fx[k] & Typewriter.Shake) != 0)
                        {
                            float amp = (tw.Fx[k] & Typewriter.Shake) != 0 ? 2.6f : 1.1f;
                            off = new Vector2(Mathf.PerlinNoise(now * 14f, k * 0.73f) - 0.5f,
                                              Mathf.PerlinNoise(k * 0.73f, now * 14f) - 0.5f) * amp;
                        }
                        Color col = baseColor;
                        if ((tw.Fx[k] & Typewriter.Emph) != 0) col = AccentColor;
                        if ((tw.Fx[k] & Typewriter.Shake) != 0) col = GemaColor;
                        col.a *= a * alpha;
                        style.normal.textColor = col;
                        Vector3 p = uiMatrix.MultiplyPoint3x4(new Vector3(x + off.x, y + yo + off.y, 0f));
                        GUI.Label(new Rect(Mathf.Round(p.x), Mathf.Round(p.y), (gw + 8f) * ui, lineH * ui), GlyphString(tw.Chars[k]), style);
                    }
                    x += gw;
                }
                maxX = Mathf.Max(maxX, x);
                i = j;
            }
            GUI.matrix = uiMatrix;
            return new Vector2(maxX - area.x, y - area.y + lineH);
        }

        private void DrawWhisper(float scale, float w)
        {
            if (whisper == null) return;
            float alpha = whisperTw.Done ? Mathf.Clamp01(whisperHold / 0.4f) : 1f;
            float now = Time.time;
            bool gema = Speaker.IsShadow(whisper.Speaker);
            Color baseColor = gema ? GemaColor : new Color(0.97f, 0.93f, 0.85f);

            if (Speaker.IsPhone(whisper.Speaker))
            {
                var box = new Rect((w - 380f) * 0.5f, 18f, 380f, 74f);
                Panel(box, alpha);
                Fill(new Rect(box.x, box.y, 4, box.height), new Color(AccentColor.r, AccentColor.g, AccentColor.b, alpha));
                speakerStyle.normal.textColor = new Color(AccentColor.r, AccentColor.g, AccentColor.b, alpha);
                GUI.Label(new Rect(box.x + 16, box.y + 8, box.width, 22), whisper.Speaker, speakerStyle);
                DrawGlyphs(whisperTw, new Rect(box.x + 16, box.y + 36, box.width - 32, 40), glyphStyle, 16,
                    Color.white, false, now, alpha, true);
                return;
            }

            if (player == null || Camera.main == null) return;
            // Bisikan Gema tanpa jangkar: tempelkan ke sosok Gema yang terlihat, atau tampilkan sebagai suara di atas layar.
            Transform jangkar = whisperAnchor;
            if (gema && jangkar == null)
            {
                jangkar = GemaTerlihat();
                if (jangkar == null) { DrawSuaraGema(w, now, alpha, baseColor); return; }
            }
            // Bisikan yang terikat pada suatu tempat tidak ditampilkan bila tempat itu sudah di luar layar.
            if (whisperAnchor != null)
            {
                Vector3 vp = Camera.main.WorldToViewportPoint(whisperAnchor.position);
                if (vp.x < -0.05f || vp.x > 1.05f || vp.y < -0.05f || vp.y > 1.05f) return;
            }
            Vector3 head = jangkar != null
                ? jangkar.position + Vector3.up * 2.2f
                : (Vector3)(player.BodyCenter + Vector2.up * 1.4f);
            if (whisper.Speaker == Speaker.Mbah) baseColor = new Color(0.98f, 0.86f, 0.62f);
            Vector3 sp = Camera.main.WorldToScreenPoint(head);
            float cx = sp.x / scale;
            float bottom = (Screen.height - sp.y) / scale;
            const float maxWidth = 300f;
            // Ukur dulu (teks penuh) agar kotak tidak berubah ukuran saat huruf bermunculan.
            Vector2 size = DrawGlyphs(whisperTw, new Rect(0f, 0f, maxWidth, 200f), glyphStyle, 15, baseColor, gema, now, alpha, false);
            var area = new Rect(Mathf.Clamp(cx - size.x * 0.5f, 12f, w - size.x - 12f), Mathf.Max(8f, bottom - size.y), size.x + 1f, size.y);
            // Balon bicara: panel berbingkai dan ekor kecil yang menunjuk ke pembicara.
            var bubble = new Rect(area.x - 12, area.y - 8, area.width + 24, area.height + 12);
            Panel(bubble, 0.92f * alpha);
            Color tail = new Color(PanelColor.r, PanelColor.g, PanelColor.b, 0.92f * alpha);
            float tx = Mathf.Clamp(cx, bubble.x + 14f, bubble.xMax - 14f);
            for (int k = 0; k < 4; k++) Fill(new Rect(tx - (4 - k) * 2f, bubble.yMax + k * 2f, (4 - k) * 4f, 2f), tail);
            DrawGlyphs(whisperTw, area, glyphStyle, 15, baseColor, gema, now, alpha, true);
            if (gema) LabelNama(bubble, alpha);
        }

        /// <summary>Suara Gema saat sosoknya tidak terlihat: kotak di tengah atas layar, tanpa ekor ke Rein.</summary>
        private void DrawSuaraGema(float w, float now, float alpha, Color baseColor)
        {
            const float maxWidth = 420f;
            Vector2 size = DrawGlyphs(whisperTw, new Rect(0f, 0f, maxWidth, 200f), glyphStyle, 15, baseColor, true, now, alpha, false);
            var area = new Rect((w - size.x) * 0.5f, 46f, size.x + 1f, size.y);
            var box = new Rect(area.x - 14, area.y - 10, area.width + 28, area.height + 16);
            Panel(box, 0.92f * alpha);
            Fill(new Rect(box.x, box.y, 4, box.height), new Color(GemaColor.r, GemaColor.g, GemaColor.b, alpha));
            DrawGlyphs(whisperTw, area, glyphStyle, 15, baseColor, true, now, alpha, true);
            LabelNama(box, alpha);
        }

        /// <summary>Label nama kecil "Gema" di sudut kiri atas balon bisikan.</summary>
        private void LabelNama(Rect box, float alpha)
        {
            var tag = new Rect(box.x + 8, box.y - 16, 54, 16);
            Fill(tag, new Color(GemaColor.r * 0.55f, GemaColor.g * 0.5f, GemaColor.b * 0.65f, 0.95f * alpha));
            Color old = speakerStyle.normal.textColor;
            speakerStyle.normal.textColor = new Color(1f, 1f, 1f, alpha);
            var oldAlign = speakerStyle.alignment; int oldSize = speakerStyle.fontSize;
            speakerStyle.alignment = TextAnchor.MiddleCenter; speakerStyle.fontSize = ReinFont.Px(13);
            GUI.Label(tag, Speaker.Gema, speakerStyle);
            speakerStyle.alignment = oldAlign; speakerStyle.fontSize = oldSize; speakerStyle.normal.textColor = old;
        }

        /// <summary>Pikiran mengganggu: teks ungu bergetar yang muncul-hilang di sekitar Rein.</summary>
        private void DrawIntrusive(float scale)
        {
            if (intrusive.Count == 0 || player == null || Camera.main == null) return;
            // Pikiran mengganggu melayang di sekitar kepala Rein seperti bisikan, tanpa kotak dan tanpa nama.
            // Supaya terbaca (uji coba 8 Desember 2026): posisi bergiliran di empat tempat tetap, tidak bergetar,
            // bergaris tepi gelap, dan berukuran kecil seperti semula (huruf 32 diperkecil setengah = 16 satuan, tetap tajam).
            float t = Time.time, w = Screen.width / scale;
            Vector3 sp = Camera.main.WorldToScreenPoint(player.BodyCenter + Vector2.up * 1.6f);
            float kx = sp.x / scale, ky = (Screen.height - sp.y) / scale;
            Vector2[] tempat = { new(-70f, -34f), new(70f, -34f), new(-84f, 0f), new(84f, 0f) };
            Color old = GUI.color;
            Matrix4x4 lama = GUI.matrix;
            smallStyle.fontSize = ReinFont.Px(26);
            smallStyle.alignment = TextAnchor.MiddleCenter;
            Color lamaTeks = smallStyle.normal.textColor;
            int mulai = Mathf.Max(0, intrusive.Count - 2);
            for (int n = mulai; n < intrusive.Count; n++)
            {
                Intrusive i = intrusive[n];
                float age = t - i.Born;
                float a = Mathf.Clamp01(age / 0.3f) * Mathf.Clamp01((i.Life - age) / 0.5f);
                Vector2 o = tempat[Mathf.Abs((int)i.Offset.x) % tempat.Length];
                float lebar = smallStyle.CalcSize(new GUIContent(i.Text)).x * 0.5f;
                float cx = Mathf.Clamp(kx + o.x, lebar * 0.5f + 8f, w - lebar * 0.5f - 8f);
                float cy = Mathf.Clamp(ky + o.y - age * 6f, 20f, RefHeight - 20f);
                GUI.matrix = lama * Matrix4x4.Translate(new Vector3(cx, cy, 0f)) * Matrix4x4.Scale(new Vector3(0.5f, 0.5f, 1f));
                var r = new Rect(-400f, -20f, 800f, 40f);
                smallStyle.normal.textColor = new Color(0.05f, 0.03f, 0.1f, 0.9f * a);
                for (int dx = -3; dx <= 3; dx += 3)
                for (int dy = -3; dy <= 3; dy += 3)
                    if (dx != 0 || dy != 0) GUI.Label(new Rect(r.x + dx, r.y + dy, r.width, r.height), i.Text, smallStyle);
                smallStyle.normal.textColor = new Color(Mathf.Lerp(GemaColor.r, 1f, 0.45f), Mathf.Lerp(GemaColor.g, 1f, 0.45f), Mathf.Lerp(GemaColor.b, 1f, 0.45f), a);
                GUI.Label(r, i.Text, smallStyle);
            }
            GUI.matrix = lama;
            smallStyle.normal.textColor = lamaTeks;
            smallStyle.fontSize = ReinFont.Px(14);
            smallStyle.alignment = TextAnchor.UpperLeft;
            GUI.color = old;
        }

        private void DrawToast(float w)
        {
            float left = toastUntil - Time.unscaledTime;
            if (left <= 0f || string.IsNullOrEmpty(toastText)) return;
            float a = Mathf.Clamp01(left / 0.5f) * Mathf.Clamp01((toastLama - left) / 0.3f);
            // Tinggi kotak mengikuti panjang teks; dulu teks panjang terpotong di baris pertama.
            bool bungkus = speakerStyle.wordWrap;
            speakerStyle.wordWrap = true;
            float th = Mathf.Max(22f, speakerStyle.CalcHeight(new GUIContent(toastText), 324 - 24));
            var r = new Rect(w - 340, 72, 324, th + (string.IsNullOrEmpty(toastHint) ? 36 : 54)); // di bawah penghitung bintang
            Panel(r, a);
            Fill(new Rect(r.x, r.y, 4, r.height), new Color(AccentColor.r, AccentColor.g, AccentColor.b, a));
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            speakerStyle.normal.textColor = AccentColor;
            GUI.Label(new Rect(r.x + 14, r.y + 4, r.width - 20, 22), toastHeader, speakerStyle);
            speakerStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(r.x + 14, r.y + 25, r.width - 24, th + 2), toastText, speakerStyle);
            speakerStyle.wordWrap = bungkus;
            if (!string.IsNullOrEmpty(toastHint))
                GUI.Label(new Rect(r.x + 14, r.y + 25 + th, r.width - 20, 20), toastHint, smallStyle);
            GUI.color = old;
        }

        /// <summary>
        /// Pilihan di dalam cerita: pertanyaan kecil di atas daftar pilihan (seperti pikiran Rein),
        /// lalu reaksi tokoh di kotak dialog bawah. Tanpa warna benar/salah agar tidak terasa seperti ujian.
        /// </summary>
        private void DrawDiegeticChoice(Page page, float w, float h, float now)
        {
            Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.35f));
            float cw = Mathf.Min(w - 96, 640);
            float x = (w - cw) * 0.5f;

            // Tinggi total daftar pilihan, supaya bisa ditaruh di tengah di atas kotak dialog.
            // Pertanyaan memuat ringkasan kejadian, jadi kotaknya mengikuti jumlah baris.
            float qh = Mathf.Max(26f, choicePromptStyle.CalcHeight(new GUIContent(page.Prompt), cw - 32f));
            float total = qh + 16f;
            for (int i = 0; i < page.Options.Length; i++)
                total += optionStyle.CalcHeight(new GUIContent(page.Options[i].Label), cw) + 8;
            float y = Mathf.Max(24f, (h - 170f - total) * 0.5f);

            Color old = GUI.color;
            float promptA = Mathf.Clamp01((now - pageStart) / 0.4f);
            // Pertanyaan di kotak padat (sama dengan kotak dialog) supaya selalu terbaca di atas pemandangan apa pun.
            var promptBox = new Rect(x, y - 6, cw, qh + 12);
            Texture2D promptTex = dialogBoxPlain != null ? dialogBoxPlain : dialogBox;
            if (promptTex != null) DrawNine(promptBox, NineStyle(promptTex, DialogBorderPlain), new Color(1f, 1f, 1f, promptA));
            else Fill(promptBox, new Color(PanelColor.r, PanelColor.g, PanelColor.b, promptA));
            GUI.color = new Color(1f, 1f, 1f, promptA);
            GUI.Label(new Rect(x + 16, y, cw - 32, qh), page.Prompt, choicePromptStyle);
            GUI.color = old;
            y += qh + 16;

            for (int i = 0; i < page.Options.Length; i++)
            {
                string label = page.Options[i].Label;
                float oh = optionStyle.CalcHeight(new GUIContent(label), cw);
                float appear = Mathf.Clamp01((now - OptionVisibleAt(page, i)) / 0.25f);
                var r = new Rect(x + (1f - appear) * 16f, y, cw, oh);
                bool selected = page.Chosen < 0 ? i == page.Selected : i == page.Chosen;
                Color bg = selected ? new Color(ReinAccent.r, ReinAccent.g, ReinAccent.b, 0.32f) : new Color(0.08f, 0.09f, 0.13f, 0.88f);
                if (!DrawOption(r, selected ? optionSelected : optionNormal, selected, appear))
                {
                    bg.a *= appear;
                    Fill(r, bg);
                    if (selected) Fill(new Rect(r.x, r.y, 3, r.height), new Color(ReinAccent.r, ReinAccent.g, ReinAccent.b, appear));
                }
                float ta = page.Tried[i] && page.Chosen != i ? 0.35f : 1f;
                GUI.color = new Color(1f, 1f, 1f, ta * appear);
                bool allLoaded = now >= OptionVisibleAt(page, page.Options.Length - 1);
                if (GUI.Button(r, label, optionStyle) && allLoaded && page.Chosen < 0 && now - lastAction >= 0.15f)
                    Choose(page, i);
                GUI.color = old;
                y += oh + 8;
            }

            var box = new Rect(32, h - 158, w - 64, 140);
            if (page.Chosen >= 0)
            {
                ChoiceOption o = page.Options[page.Chosen];
                string who = o.FeedbackWho;
                float textX = SpeakerBox(box, who, now, false, out float ty);
                feedbackStyle.normal.textColor = Speaker.IsShadow(who) ? new Color(0.86f, 0.8f, 0.96f) : new Color(0.93f, 0.94f, 0.96f);
                GUI.Label(new Rect(textX, ty, box.xMax - textX - 24, box.yMax - ty - 8), o.Feedback.Replace("~", "").Replace("*", ""), feedbackStyle);
                if (CanContinue(page, now))
                    GUI.Label(new Rect(box.x, box.y, box.width - 14, box.height - 8), o.Correct ? "C »" : "C » pikirkan lagi", hintStyle);
            }
            else if (now >= OptionVisibleAt(page, page.Options.Length - 1))
            {
                GUI.Label(new Rect(0, 0, w - 24, h - 16), "↑↓ atau 1-3 pilih · C konfirmasi", hintStyle);
            }
        }

        private void DrawChoice(Page page, float w, float h, float now)
        {
            if (page.Diegetic) { DrawDiegeticChoice(page, w, h, now); return; }
            Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.55f));
            float pw = Mathf.Min(w - 48, 780);
            var panel = new Rect((w - pw) * 0.5f, 24, pw, h - 48);
            Panel(panel);

            float x = panel.x + 24, cw = panel.width - 48, y = panel.y + 18;
            GUI.Label(new Rect(x, y, cw, 22), page.Header, headerStyle);
            y += 30;

            if (!string.IsNullOrEmpty(page.Text))
            {
                float th = textStyle.CalcHeight(new GUIContent(page.Text), cw);
                GUI.Label(new Rect(x, y, cw, th), page.Text, textStyle);
                y += th + 14;
            }

            Color old = GUI.color;
            float promptA = Mathf.Clamp01((now - (pageStart + choiceRevealDelay - 0.3f)) / 0.3f);
            GUI.color = new Color(1f, 1f, 1f, promptA);
            // Soal bisa lebih dari satu baris: tinggi mengikuti panjang teks.
            var prompt = new GUIContent(page.Prompt);
            float ph = Mathf.Max(26f, textStyle.CalcHeight(prompt, cw));
            GUI.Label(new Rect(x, y, cw, ph), prompt, textStyle);
            GUI.color = old;
            y += ph + 8;

            for (int i = 0; i < page.Options.Length; i++)
            {
                string label = $"{i + 1}.  {page.Options[i].Label}";
                float oh = optionStyle.CalcHeight(new GUIContent(label), cw);
                float appear = Mathf.Clamp01((now - OptionVisibleAt(page, i)) / 0.25f);
                var r = new Rect(x + (1f - appear) * 16f, y, cw, oh);

                bool selected = page.Chosen < 0 ? i == page.Selected : i == page.Chosen;
                Color bg = selected ? new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0.22f) : new Color(1f, 1f, 1f, 0.05f);
                Texture2D box = selected ? optionSelected : optionNormal;
                if (page.Chosen == i)
                {
                    bg = page.Quiz ? new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0.4f)
                        : page.Options[i].Correct ? new Color(0.3f, 0.7f, 0.4f, 0.3f) : new Color(1f, 0.55f, 0.3f, 0.3f);
                    box = page.Quiz ? optionSelected : page.Options[i].Correct ? optionCorrect : optionWrong;
                }
                if (!DrawOption(r, box, selected && page.Chosen < 0, appear))
                {
                    bg.a *= appear;
                    Fill(r, bg);
                }

                float ta = page.Tried[i] && page.Chosen != i ? 0.4f : 1f;
                GUI.color = new Color(1f, 1f, 1f, ta * appear);
                bool allLoaded = now >= OptionVisibleAt(page, page.Options.Length - 1);
                if (GUI.Button(r, label, optionStyle) && allLoaded && page.Chosen < 0 && now - lastAction >= 0.15f)
                    Choose(page, i);
                GUI.color = old;
                y += oh + 6;
            }

            if (page.Quiz && page.Chosen >= 0)
            {
                GUI.Label(new Rect(panel.x, panel.y, panel.width - 16, panel.height - 10), "Jawaban tersimpan", hintStyle);
            }
            else if (page.Chosen >= 0)
            {
                ChoiceOption o = page.Options[page.Chosen];
                feedbackStyle.normal.textColor = o.Correct ? CorrectColor : WrongColor;
                // Teks umpan balik dari naskah sudah diawali "Tepat." / "Belum tepat.".
                string fb = o.Feedback;
                float fh = feedbackStyle.CalcHeight(new GUIContent(fb), cw);
                GUI.Label(new Rect(x, y + 8, cw, fh), fb, feedbackStyle);
                if (CanContinue(page, now))
                    GUI.Label(new Rect(panel.x, panel.y, panel.width - 16, panel.height - 10),
                        o.Correct ? "C » lanjut" : "C » pilih lagi", hintStyle);
            }
            else if (now >= OptionVisibleAt(page, page.Options.Length - 1))
            {
                GUI.Label(new Rect(panel.x, panel.y, panel.width - 16, panel.height - 10),
                    "↑↓ atau 1-3 pilih · C konfirmasi", hintStyle);
            }
        }

        private readonly Dictionary<Texture2D, GUIStyle> optionStyles = new();

        /// <summary>Kotak pilihan dari PNG 9-slice (+ panah bila sedang dipilih). false bila PNG-nya kosong.</summary>
        private bool DrawOption(Rect r, Texture2D tex, bool pointed, float alpha)
        {
            if (tex == null) return false;
            if (!optionStyles.TryGetValue(tex, out GUIStyle style))
            {
                style = new GUIStyle { border = new RectOffset(optionBorder, optionBorder, optionBorder, optionBorder) };
                style.normal.background = tex;
                optionStyles[tex] = style;
            }
            DrawFrame(r, new Color(1f, 1f, 1f, alpha), style);
            if (pointed && optionCursor != null && Event.current.type == EventType.Repaint)
            {
                // Panah digambar 2× supaya sama besar dengan piksel dunia gim, sedikit berayun.
                float cw = optionCursor.width * 2f, ch = optionCursor.height * 2f;
                float bob = Mathf.Round(Mathf.Sin(Time.unscaledTime * 6f) * 1.5f);
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(new Rect(r.x - cw - 4f + bob, r.center.y - ch * 0.5f, cw, ch), optionCursor);
                GUI.color = old;
            }
            return true;
        }

        /// <summary>Gambar ulang tekstur mendatar/menurun (garis buku) tanpa direntang.</summary>
        private static void Tile(Rect r, Texture2D tex, bool across)
        {
            if (Event.current.type != EventType.Repaint) return;
            var uv = across ? new Rect(0f, 0f, r.width / tex.width, 1f) : new Rect(0f, 0f, 1f, r.height / tex.height);
            GUI.DrawTextureWithTexCoords(r, tex, uv);
        }

        /// <summary>
        /// Penggeser keyakinan 0–100 (langkah 5), dipakai untuk mengukur keyakinan pemain sebelum
        /// dan sesudah uji perilaku di epilog (CMD-6 pada dokumen Arnab).
        /// </summary>
        private void DrawScale(Page page, float w, float h, float now)
        {
            Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.55f));
            float pw = Mathf.Min(w - 48, 620);
            var panel = new Rect((w - pw) * 0.5f, h * 0.5f - 125, pw, 250);
            Panel(panel);

            float x = panel.x + 24, cw = panel.width - 48, y = panel.y + 18;
            GUI.Label(new Rect(x, y, cw, 22), page.Header, headerStyle);
            y += 28;

            float ph = Mathf.Max(34f, textStyle.CalcHeight(new GUIContent(page.Prompt), cw));
            GUI.Label(new Rect(x, y, cw, ph), page.Prompt, textStyle);
            y += ph + 18;

            Color old = GUI.color;
            GUI.color = AccentColor;
            var number = new GUIContent(page.ScaleValue.ToString());
            float nw = Mathf.Max(70f, headerStyle.CalcSize(number).x);
            GUI.Label(new Rect(panel.center.x - nw * 0.5f, y, nw, 44), number, headerStyle);
            GUI.color = old;
            y += 46;

            var bar = new Rect(x, y, cw, 14);
            Fill(bar, new Color(1f, 1f, 1f, 0.14f));
            Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(page.ScaleValue / 100f), bar.height), AccentColor);

            GUI.Label(new Rect(bar.x, bar.yMax + 4, 40, 18), "0", smallStyle);
            GUI.Label(new Rect(bar.xMax - 40, bar.yMax + 4, 40, 18), "100", smallStyle);

            y = bar.yMax + 30;
            GUI.Label(new Rect(x, y, cw, 20), "← → ubah   ·   C / Space untuk lanjut", hintStyle);
        }

        private void ConfirmScale(Page page)
        {
            page.ScaleDone = true;
            lastAction = Time.unscaledTime;
            NextPage();
        }

        private void DrawNote(string header, string text, string hint, float w, float h, bool fitContent = false)
        {
            text = Rein.Core.TombolPilihan.Teks(text);   // nama tombol ikut menu "Atur tombol"
            // Catatan Rein & Buku Catatan tampil sebagai halaman buku tulis, bukan panel sistem.
            // Teks digambar pada resolusi layar seukuran teks dialog (tajam, tidak kecil); halaman satu catatan
            // tingginya mengikuti isi supaya tidak banyak ruang kosong.
            bool paper = header != null && header.Contains("CATATAN");
            Fill(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.55f));
            GUIStyle body = paper ? paperTextStyle : textStyle, head = paper ? paperHeaderStyle : headerStyle, hintSt = paper ? paperHintStyle : hintStyle;

            Matrix4x4 uiMatrix = GUI.matrix;
            float s = Mathf.Max(0.01f, uiMatrix.m00);
            int bodySize = body.fontSize, headSize = head.fontSize; // gaya ini juga dipakai layar lain: dikembalikan di akhir
            body.fontSize = ReinFont.Px(19f * s);
            head.fontSize = ReinFont.Px(19f * s);

            float pw = Mathf.Min(w - 48, 820);
            float x0 = (w - pw) * 0.5f;
            float x = x0 + (paper ? 68 : 28), cw = x0 + pw - 28 - x;
            float th = body.CalcHeight(new GUIContent(text), (cw - 20) * s) / s;
            float headH = head.lineHeight / s + 22;
            float ph = fitContent ? Mathf.Clamp(28 + headH + th + 56, 220, h - 48) : h - 48;
            var panel = new Rect(x0, (h - ph) * 0.5f, pw, ph);
            var view = new Rect(x, panel.y + 24 + headH, cw, panel.yMax - 44 - (panel.y + 24 + headH));

            if (paper)
            {
                Fill(new Rect(panel.x + 6, panel.y + 6, panel.width, panel.height), new Color(0f, 0f, 0f, 0.35f));
                Paper(panel);
                // Garis buku tulis setinggi satu baris teks, ikut bergeser saat digulir, jadi teks selalu duduk di atas garis.
                float lh = body.lineHeight / s;
                float ly = view.y + body.padding.top / s - journalScroll.y / s + lh - 1f;
                ly += Mathf.Ceil((view.y - ly) / lh) * lh;
                for (; ly < panel.yMax - 30; ly += lh)
                {
                    if (paperLine != null) Tile(new Rect(panel.x + 16, ly, panel.width - 32, paperLine.height), paperLine, true);
                    else Fill(new Rect(panel.x + 16, ly, panel.width - 32, 1), new Color(0.55f, 0.65f, 0.8f, 0.35f));
                }
                if (paperMargin != null) Tile(new Rect(panel.x + 52 - paperMargin.width * 0.5f, panel.y, paperMargin.width, panel.height), paperMargin, false);
                else Fill(new Rect(panel.x + 52, panel.y, 1.5f, panel.height), new Color(0.85f, 0.4f, 0.4f, 0.45f));
            }
            else Panel(panel);

            // Judul, isi (bergulir), dan petunjuk: koordinat layar asli.
            GUI.matrix = Matrix4x4.identity;
            Rect S(Rect r) => new Rect(r.x * s, r.y * s, r.width * s, r.height * s);
            GUI.Label(S(new Rect(x, panel.y + 22, cw, headH)), header, head);
            Rect viewPx = S(view);
            bool muat;
            if (paper)
            {
                // Di kertas, teks dibungkus per baris sendiri dan setiap baris digambar tepat setinggi satu garis buku,
                // supaya tidak ada baris yang melenceng dari garis (IMGUI kadang memberi jarak lebih pada baris terakhir).
                float lhPx = body.lineHeight;
                var baris = BungkusBaris(text, body, viewPx.width - 20 * s);
                float isiPx = baris.Count * lhPx + body.padding.vertical;
                muat = isiPx <= viewPx.height + 1f;
                journalScroll = GUI.BeginScrollView(viewPx, journalScroll, new Rect(0, 0, viewPx.width - 20 * s, isiPx));
                var satu = new GUIStyle(body) { wordWrap = false, richText = true, clipping = TextClipping.Overflow };
                // Label satu baris digambar IMGUI sekitar seperempat tinggi baris lebih rendah daripada baris pertama
                // teks bertingkat; digeser naik supaya huruf duduk tepat di atas garis buku.
                float naik = lhPx * 0.24f;
                for (int i = 0; i < baris.Count; i++)
                    GUI.Label(new Rect(0, i * lhPx - naik, viewPx.width - 20 * s, lhPx + body.padding.vertical), baris[i], satu);
                GUI.EndScrollView();
            }
            else
            {
                float thPx = body.CalcHeight(new GUIContent(text), viewPx.width - 20 * s);
                muat = thPx <= viewPx.height + 1f;
                journalScroll = GUI.BeginScrollView(viewPx, journalScroll, new Rect(0, 0, viewPx.width - 20 * s, thPx));
                GUI.Label(new Rect(0, 0, viewPx.width - 20 * s, thPx), text, body);
                GUI.EndScrollView();
            }
            GUI.matrix = uiMatrix;
            body.fontSize = bodySize;
            head.fontSize = headSize;

            // Petunjuk gulir hanya muncul bila isinya memang lebih panjang dari halaman.
            if (muat) hint = hint.Replace("↑↓ gulir · ", "").Replace("↑↓ gulir", "");
            GUI.Label(new Rect(panel.x, panel.y, panel.width - 16, panel.height - 10), hint, hintSt);
        }

        /// <summary>Membungkus teks per kata menjadi baris-baris yang lebarnya tidak melebihi <paramref name="lebar"/>.</summary>
        private static List<string> BungkusBaris(string text, GUIStyle style, float lebar)
        {
            var hasil = new List<string>();
            var ukur = new GUIStyle(style) { wordWrap = false, richText = true };
            float ruang = lebar - style.padding.horizontal;
            foreach (string paragraf in text.Split('\n'))
            {
                string baris = "";
                foreach (string kata in paragraf.Split(' '))
                {
                    string coba = baris.Length == 0 ? kata : baris + " " + kata;
                    if (baris.Length > 0 && ukur.CalcSize(new GUIContent(coba)).x - ukur.padding.horizontal > ruang)
                    {
                        hasil.Add(baris);
                        baris = kata;
                    }
                    else baris = coba;
                }
                hasil.Add(baris);
            }
            return hasil;
        }

        #endregion
    }
}
