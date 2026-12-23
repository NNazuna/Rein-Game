using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Naskah cerita, dibaca dari file JSON di <c>Assets/StreamingAssets/Story/</c>.
    /// Semua file *.json di folder itu digabung (urut nama file), jadi naskah bisa dipecah per bab.
    /// Teks bisa direvisi tanpa menyentuh kode — bahkan setelah gim di-build
    /// (folder <c>Rein_Data/StreamingAssets/Story</c>). Tekan F5 saat bermain untuk memuat ulang.
    ///
    /// Format singkat (lihat Docs/Desain_Gim/IMPLEMENTATION_NOTES.md untuk daftar lengkap langkah):
    /// <code>
    /// { "scenes": [ { "id": "prolog", "type": "cutscene", "steps": [ { "do": "say", "who": "Rein", "text": "..." } ] } ],
    ///   "whispers": [ { "id": "...", "lines": [ { "who": "Rein", "text": "..." } ] } ],
    ///   "reflections": [ { "id": "refleksi_1", "number": 1, "title": "...", "text": "...", "question": "...",
    ///                      "options": [ { "text": "...", "correct": true, "feedback": "..." } ] } ] }
    /// </code>
    /// </summary>
    public static class StoryContent
    {
        // ---------------- format JSON (JsonUtility) ----------------
#pragma warning disable 0649
        [Serializable] private class FileJson { public SceneJson[] scenes; public WhisperJson[] whispers; public ReflectionJson[] reflections; public ReflectionJson[] quiz; public TutorialJson[] tutorials; }
        [Serializable] private class TutorialStepJson { public string keys, title, detail, goal; }
        [Serializable]
        private class TutorialJson
        {
            public string id, header, doneWhisper, doneToastHeader, doneToastText;
            public TutorialStepJson[] steps;
        }
        [Serializable] private class SceneJson { public string id; public string type; public StepJson[] steps; }
        [Serializable] private class LineJson { public string who; public string text; }
        [Serializable] private class WhisperJson { public string id; public LineJson[] lines; }
        [Serializable] private class OptionJson { public string text; public bool correct; public string feedback; public string who; }
        [Serializable]
        private class ReflectionJson
        {
            public string id; public int number; public string title; public string text;
            public string question; public OptionJson[] options; public string tryThis;
            public LineJson situation;
        }
        [Serializable]
        private class StepJson
        {
            public string @do;
            public string who, text, id, name, header, prompt, mood;
            public bool locked;
            public bool fromRein; // actor: x dihitung dari posisi Rein (x = jarak, negatif = di kiri Rein)
            public float time, to, x, y, speed, value;
            public string[] lines;
        }
#pragma warning restore 0649

        private static Dictionary<string, Step[]> cutscenes;
        private static Dictionary<string, Step[]> beats;
        private static Dictionary<string, DialogueLine[]> whispers;
        private static Dictionary<string, Reflection> reflections;
        private static List<Reflection> quiz;
        private static Dictionary<string, Tutorial> tutorials;

        public static string Folder => Path.Combine(Application.streamingAssetsPath, "Story");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => cutscenes = null;

        public static Step[] Cutscene(string id) { EnsureLoaded(); return Get(cutscenes, id); }
        public static Step[] Beat(string id) { EnsureLoaded(); return Get(beats, id); }
        public static DialogueLine[] Whisper(string id) { EnsureLoaded(); return Get(whispers, id); }
        public static Reflection Reflection(string id) { EnsureLoaded(); return Get(reflections, id); }
        public static IEnumerable<Reflection> AllReflections { get { EnsureLoaded(); return reflections.Values; } }
        /// <summary>Soal kuis pemahaman (pre-test & post-test memakai soal yang sama).</summary>
        public static IReadOnlyList<Reflection> Quiz { get { EnsureLoaded(); return quiz; } }
        public static Tutorial Tutorial(string id) { EnsureLoaded(); return Get(tutorials, id); }

        private static T Get<T>(Dictionary<string, T> d, string id) where T : class =>
            id != null && d.TryGetValue(id, out T v) ? v : null;

        private static void EnsureLoaded()
        {
            if (cutscenes == null) Reload();
        }

        /// <summary>Muat ulang semua file naskah (dipakai juga oleh tombol F5).</summary>
        public static void Reload()
        {
            cutscenes = new Dictionary<string, Step[]>();
            beats = new Dictionary<string, Step[]>();
            whispers = new Dictionary<string, DialogueLine[]>();
            reflections = new Dictionary<string, Reflection>();
            quiz = new List<Reflection>();
            tutorials = new Dictionary<string, Tutorial>();

            if (!Directory.Exists(Folder))
            {
                Debug.LogError("StoryContent: folder naskah tidak ditemukan: " + Folder);
                return;
            }
            string[] files = Directory.GetFiles(Folder, "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            foreach (string file in files)
            {
                FileJson data;
                try { data = JsonUtility.FromJson<FileJson>(File.ReadAllText(file)); }
                catch (Exception e)
                {
                    Debug.LogError($"StoryContent: JSON tidak valid di {Path.GetFileName(file)}: {e.Message}");
                    continue;
                }
                if (data == null) continue;
                string name = Path.GetFileName(file);
                if (data.scenes != null)
                    foreach (SceneJson s in data.scenes)
                    {
                        if (string.IsNullOrEmpty(s.id)) continue;
                        Step[] steps = ParseSteps(s.steps, name, s.id);
                        if (s.type == "cutscene") cutscenes[s.id] = steps;
                        else beats[s.id] = steps;
                    }
                if (data.whispers != null)
                    foreach (WhisperJson w in data.whispers)
                        if (!string.IsNullOrEmpty(w.id)) whispers[w.id] = ParseLines(w.lines);
                if (data.reflections != null)
                    foreach (ReflectionJson r in data.reflections)
                        if (!string.IsNullOrEmpty(r.id)) reflections[r.id] = ParseReflection(r);
                if (data.tutorials != null)
                    foreach (TutorialJson tj in data.tutorials)
                    {
                        if (string.IsNullOrEmpty(tj.id)) continue;
                        var steps = new List<TutorialStep>();
                        if (tj.steps != null)
                            foreach (TutorialStepJson sj in tj.steps)
                            {
                                if (!Enum.TryParse(sj.goal, true, out TutorialGoal goal))
                                {
                                    Debug.LogWarning($"StoryContent: tujuan tutorial \"{sj.goal}\" tidak dikenal di {name} / {tj.id}.");
                                    continue;
                                }
                                steps.Add(new TutorialStep { Keys = sj.keys ?? "", Title = sj.title ?? "", Detail = sj.detail ?? "", Goal = goal });
                            }
                        tutorials[tj.id] = new Tutorial
                        {
                            Id = tj.id, Header = tj.header ?? "", Steps = steps.ToArray(), DoneWhisper = tj.doneWhisper,
                            DoneToastHeader = tj.doneToastHeader, DoneToastText = tj.doneToastText,
                        };
                    }
                if (data.quiz != null)
                    foreach (ReflectionJson q in data.quiz)
                    {
                        Reflection item = ParseReflection(q);
                        if (item.Number <= 0) item.Number = quiz.Count + 1;
                        quiz.Add(item);
                    }
            }
        }

        private static DialogueLine[] ParseLines(LineJson[] lines)
        {
            if (lines == null) return Array.Empty<DialogueLine>();
            var result = new DialogueLine[lines.Length];
            for (int i = 0; i < lines.Length; i++) result[i] = new DialogueLine(lines[i].who ?? "", lines[i].text ?? "");
            return result;
        }

        private static Reflection ParseReflection(ReflectionJson r)
        {
            var options = new ChoiceOption[r.options?.Length ?? 0];
            for (int i = 0; i < options.Length; i++)
                options[i] = new ChoiceOption(r.options[i].text ?? "", r.options[i].correct, r.options[i].feedback ?? "", r.options[i].who);
            return new Reflection
            {
                Id = r.id, Number = r.number, Title = r.title ?? "", Text = r.text ?? "",
                Question = r.question ?? "", Options = options, TryThis = r.tryThis,
                SituationWho = r.situation?.who ?? "", SituationText = r.situation?.text,
            };
        }

        private static Step[] ParseSteps(StepJson[] list, string file, string sceneId)
        {
            var steps = new List<Step>();
            if (list == null) return steps.ToArray();
            foreach (StepJson j in list)
            {
                Step s = ParseStep(j);
                if (s != null) steps.Add(s);
                else Debug.LogWarning($"StoryContent: langkah \"{j.@do}\" tidak dikenal di {file} / {sceneId}.");
            }
            return steps.ToArray();
        }

        private static Step ParseStep(StepJson j)
        {
            switch (j.@do)
            {
                case "say": return Step.Say(j.who ?? "", j.text ?? "", j.locked, j.mood);
                case "card": return new Step { Type = Step.Kind.Card, Text = j.text ?? "" };
                case "panic": return new Step { Type = Step.Kind.Panic, Value = j.value };
                case "event": return new Step { Type = Step.Kind.Event, Text = j.name };
                case "notice": return new Step { Type = Step.Kind.Notice, Id = j.header ?? "", Text = j.text ?? "" };
                case "flash": return new Step { Type = Step.Kind.Flash, Value = j.time > 0f ? j.time : 0.6f };
                case "lesson": return new Step { Type = Step.Kind.Learn, Lesson = new Lesson(j.header ?? "", j.text ?? "") };
                case "reflection": return new Step { Type = Step.Kind.Reflection, Id = j.id };
                // Penggeser keyakinan 0–100 (langkah 5). id = nama kolom di refleksi.csv.
                case "scale":
                    return new Step
                    {
                        Type = Step.Kind.Scale, Id = j.id,
                        Text = j.prompt ?? j.text ?? "",
                        Value = Mathf.Clamp(j.value, 0f, 100f),
                    };
                // Kuis pemahaman: name "pre" (sebelum prolog) atau "post" (setelah epilog).
                case "quiz": return new Step { Type = Step.Kind.Quiz, Id = j.name ?? "pre" };
                // Pesan di ponsel Rein. header = nama kontak (default Ibu); who "Rein" = pesan yang Rein ketik.
                case "message":
                    return new Step { Type = Step.Kind.Message, Id = j.header ?? "Ibu", Text = j.text ?? "", Flag = j.who == "Rein" };

                case "wait": return new Step { Type = Step.Kind.Wait, Value = j.time };
                case "walk": return new Step { Type = Step.Kind.Walk, Value = j.x };
                case "duck": return new Step { Type = Step.Kind.Duck, Flag = j.value > 0f };
                case "actor": return new Step { Type = Step.Kind.Actor, Id = j.id, Value = j.x, Value2 = j.speed, Flag = j.fromRein };
                case "actorFade": return new Step { Type = Step.Kind.ActorFade, Id = j.id, Value = j.to, Value2 = j.time > 0f ? j.time : 0.5f };
                case "face": return new Step { Type = Step.Kind.Face, Id = j.id, Value = j.value };
                case "camera": return new Step { Type = Step.Kind.Camera, Point = new Vector2(j.x, j.y), Flag = true };
                case "cameraFollow": return new Step { Type = Step.Kind.Camera, Flag = false };
                // Pembesaran kamera khusus (mis. 2 = dua kali lebih dekat); value 0 = kembali ke zoom sinematik biasa.
                case "zoom": return new Step { Type = Step.Kind.Zoom, Value = j.value };
                case "shake": return new Step { Type = Step.Kind.Shake, Value = j.value > 0f ? j.value : 0.15f, Value2 = j.time > 0f ? j.time : 0.3f };
                case "fade": return new Step { Type = Step.Kind.Fade, Value = j.to, Value2 = j.time };
                case "whisper": return new Step { Type = Step.Kind.Whisper, Id = j.id };
                case "panicPlay": return new Step { Type = Step.Kind.PanicPlay, Value = j.time, Lines = j.lines, Value2 = j.x }; // x: Rein berjalan sendiri ke x (adegan, tanpa kendali)
                case "freezePlay": return new Step { Type = Step.Kind.FreezePlay, Value = j.time, Lines = j.lines };
                case "teleport": return new Step { Type = Step.Kind.Teleport, Point = new Vector2(j.x, j.y) };
                case "breathing": return new Step { Type = Step.Kind.Breathing, Value = j.value > 0f ? j.value : 3f };
                case "phone":
                    return new Step { Type = Step.Kind.Phone, Id = j.who ?? "Ibu", Text = j.name ?? "tolak", Value = j.time > 0f ? j.time : 2.5f };
            }
            return null;
        }
    }
}
