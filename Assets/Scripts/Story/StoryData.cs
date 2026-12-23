using UnityEngine;

namespace Rein.Story
{
    /// <summary>Nama pembicara yang dipakai di naskah (juga menentukan warna, potret, dan nada suara di UI).</summary>
    public static class Speaker
    {
        public const string Narrator = "";
        public const string Rein = "Rein";
        /// <summary>Gema sebelum dikenali.</summary>
        public const string Unknown = "???";
        public const string Gema = "Gema";
        public const string Mbah = "Mbah Sum";
        public const string Bagas = "Bagas";
        public const string Ibu = "Ibu";
        /// <summary>Hanya di kilas balik pemakaman Bapak.</summary>
        public const string Pakde = "Pakde";
        /// <summary>Adik Rein; hadir lewat pesan singkat.</summary>
        public const string Nala = "Nala";
        public const string Pengawas = "Pengawas";
        public const string Konselor = "Konselor";

        public static bool IsPhone(string speaker) => speaker != null && (speaker.StartsWith("Pesan") || speaker.StartsWith("Telepon"));
        public static bool IsShadow(string speaker) => speaker == Gema || speaker == Unknown;
    }

    public class DialogueLine
    {
        public readonly string Speaker;
        public readonly string Text;
        /// <summary>Baris terkunci tidak pernah bisa dipercepat/dilewati (materi psikoedukasi).</summary>
        public readonly bool Locked;
        /// <summary>Ekspresi potret pembicara (mis. "cemas", "sedih"); kosong = netral.</summary>
        public readonly string Mood;

        public DialogueLine(string speaker, string text, bool locked = false, string mood = null)
        {
            Speaker = speaker;
            Text = text;
            Locked = locked;
            Mood = mood ?? "";
        }
    }

    public class ChoiceOption
    {
        public readonly string Label;
        public readonly string Feedback;
        public readonly bool Correct;
        /// <summary>Tokoh yang mengucapkan umpan balik (momen refleksi di dalam cerita). Kosong = narator.</summary>
        public readonly string FeedbackWho;

        public ChoiceOption(string label, bool correct, string feedback, string feedbackWho = null)
        {
            Label = label;
            Correct = correct;
            Feedback = feedback;
            FeedbackWho = feedbackWho ?? "";
        }
    }

    /// <summary>Satu materi psikoedukasi yang tersimpan di Buku Catatan (Tab).</summary>
    public class Lesson
    {
        public readonly string Title;
        public readonly string Summary;
        public readonly string TryThis;

        public Lesson(string title, string summary, string tryThis = null)
        {
            Title = title;
            Summary = summary;
            TryThis = tryThis;
        }
    }

    /// <summary>Tujuan satu langkah tutorial (dipantau lewat event controller).</summary>
    public enum TutorialGoal { PlantGround, PlantAir, Recall, JumpAfterArrive, MoveAnchor }

    public class TutorialStep
    {
        public string Keys;
        public string Title;
        public string Detail;
        public TutorialGoal Goal;
    }

    /// <summary>Tutorial bertahap (panel di atas layar, tidak menjeda permainan).</summary>
    public class Tutorial
    {
        public string Id;
        public string Header;
        public TutorialStep[] Steps;
        public string DoneWhisper;
        public string DoneToastHeader;
        public string DoneToastText;
    }

    /// <summary>
    /// Kartu Refleksi di akhir bab. Bila ada <see cref="SituationText"/>, kartu dimainkan sebagai momen di
    /// dalam cerita: sebuah pikiran cemas dilontarkan, pemain memilih cara Rein menanggapinya (tokoh bereaksi),
    /// lalu materi psikoedukasi muncul sebagai halaman Catatan Rein. Setiap pilihan dicatat untuk evaluasi
    /// (lihat catatan penyimpanan jawaban refleksi pada dokumentasi).
    /// </summary>
    public class Reflection
    {
        public string Id;
        public int Number;
        public string Title;
        public string Text;
        public string Question;
        public ChoiceOption[] Options;
        public string TryThis;
        public string SituationWho;
        public string SituationText;

        public Lesson ToLesson() => new(Title, Text, TryThis);
    }

    /// <summary>
    /// Satu langkah dalam adegan atau cutscene (dibaca dari JSON oleh <see cref="StoryContent"/>).
    /// Langkah "UI" (dialog, kartu, panik, peristiwa, notifikasi, refleksi) diputar oleh StoryUI;
    /// langkah "dunia" (jalan, kamera, NPC, goyang, fade, tunggu, telepon) hanya berlaku di cutscene.
    /// </summary>
    public class Step
    {
        public enum Kind
        {
            // UI
            Line, Card, Panic, Event, Learn, Notice, Flash, Message, Quiz, Scale, Reflection,
            // Dunia (cutscene)
            Wait, Walk, Duck, Actor, ActorFade, Face, Camera, Shake, Fade, Whisper, PanicPlay, Teleport, FreezePlay, Phone, Breathing, Zoom,
        }

        public Kind Type;
        public DialogueLine Line;
        public string Text;
        public string[] Lines;
        public string Id;
        public float Value;
        public float Value2;
        public Vector2 Point;
        public bool Flag;
        public Lesson Lesson;

        public bool IsUi => Type <= Kind.Reflection;

        public static Step Say(string speaker, string text, bool locked = false, string mood = null) =>
            new() { Type = Kind.Line, Line = new DialogueLine(speaker, text, locked, mood) };
    }
}
