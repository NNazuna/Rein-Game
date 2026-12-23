using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rein.Story
{
    /// <summary>
    /// Progres cerita: bab aktif dan flag (adegan yang sudah selesai, kartu refleksi yang sudah
    /// dijawab, dst.). Disimpan sebagai JSON di <c>Application.persistentDataPath/rein_cerita.json</c>
    /// supaya "Lanjutkan" tidak memutar ulang adegan yang sudah lewat.
    ///
    /// Naskah bisa mengubah progres lewat langkah "event":
    /// <c>chapter:2</c> (pindah bab) dan <c>flag:nama</c> (pasang flag).
    /// </summary>
    public class StoryManager : MonoBehaviour
    {
        [Serializable]
        private class SaveData
        {
            public int chapter;
            public List<string> flags = new();
        }

        private static SaveData data;

        public static string SavePath => Path.Combine(Application.persistentDataPath, "rein_cerita.json");

        /// <summary>Bab aktif: 0 = prolog, 1â€“4 = bab, 5 = epilog.</summary>
        public static int Chapter => Data.chapter;

        private static SaveData Data
        {
            get
            {
                if (data != null) return data;
                data = new SaveData();
                try
                {
                    if (File.Exists(SavePath)) data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath)) ?? new SaveData();
                }
                catch (Exception e) { Debug.LogWarning("StoryManager: simpanan cerita rusak, mulai baru. " + e.Message); }
                return data;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => data = null;

        public static bool HasFlag(string flag) => Data.flags.Contains(flag);

        public static void SetFlag(string flag)
        {
            if (string.IsNullOrEmpty(flag) || Data.flags.Contains(flag)) return;
            Data.flags.Add(flag);
            Save();
        }

        public static void SetChapter(int chapter)
        {
            if (Data.chapter == chapter) return;
            Data.chapter = chapter;
            Save();
        }

        private static void Save()
        {
            try { File.WriteAllText(SavePath, JsonUtility.ToJson(Data, true)); }
            catch (Exception e) { Debug.LogWarning("StoryManager: gagal menyimpan: " + e.Message); }
        }

        /// <summary>Hapus progres cerita (dipanggil oleh "Mulai Baru").</summary>
        public static void ResetSave()
        {
            data = new SaveData();
            StoryJournal.Clear();
            try { if (File.Exists(SavePath)) File.Delete(SavePath); }
            catch (Exception e) { Debug.LogWarning("StoryManager: gagal menghapus simpanan: " + e.Message); }
        }

        /// <summary>Simpan skor kuis pemahaman ("pre"/"post") sebagai flag <c>kuis_pre:3/4</c>.</summary>
        public static void SetQuizScore(string phase, int score, int total)
        {
            string prefix = "kuis_" + phase + ":";
            Data.flags.RemoveAll(f => f.StartsWith(prefix));
            Data.flags.Add($"{prefix}{score}/{total}");
            Save();
        }

        public static bool TryGetQuizScore(string phase, out int score, out int total)
        {
            score = total = 0;
            string prefix = "kuis_" + phase + ":";
            string f = Data.flags.Find(x => x.StartsWith(prefix));
            if (f == null) return false;
            string[] parts = f.Substring(prefix.Length).Split('/');
            return parts.Length == 2 && int.TryParse(parts[0], out score) && int.TryParse(parts[1], out total);
        }

        /// <summary>Jumlah Kartu Refleksi yang dijawab benar pada percobaan pertama, dan total yang sudah dijawab.</summary>
        public static (int firstTry, int answered) ReflectionScore()
        {
            int ok = 0, done = 0;
            foreach (string f in Data.flags)
            {
                if (f.StartsWith("refl:")) done++;
                else if (f.StartsWith("reflok:")) ok++;
            }
            return (ok, done);
        }

        private void Awake()
        {
            // Pulihkan Buku Catatan dari kartu refleksi yang sudah pernah dijawab.
            foreach (string f in Data.flags)
                if (f.StartsWith("refl:"))
                    StoryJournal.Add(StoryContent.Reflection(f.Substring(5))?.ToLesson());
        }

        private void OnEnable()
        {
            StoryUI.StoryEvent += OnStoryEvent;
            StoryUI.ReflectionAnswered += OnReflection;
        }

        private void OnDisable()
        {
            StoryUI.StoryEvent -= OnStoryEvent;
            StoryUI.ReflectionAnswered -= OnReflection;
        }

        private static void OnStoryEvent(string name)
        {
            if (name.StartsWith("chapter:") && int.TryParse(name.Substring(8), out int ch)) SetChapter(ch);
            else if (name.StartsWith("flag:")) SetFlag(name.Substring(5));
            else if (name.StartsWith("sfx:")) Rein.Core.GameAudio.Play(name.Substring(4));
            else if (name == "fx:debris")
            {
                var p = FindAnyObjectByType<Rein.Player.PlayerController>();
                if (p != null)
                {
                    Rein.Core.GameFx.Burst(p.BodyCenter + Vector2.up * 0.5f, new Color(0.55f, 0.52f, 0.6f), 30, 7f, 1.0f, 0.3f, 12f);
                    Rein.Core.GameFx.CameraShake(0.6f, 0.3f, Vector2.zero);
                }
            }
            else if (name == "ending" && Rein.Core.GameFlow.Instance != null) Rein.Core.GameFlow.Instance.ShowEnding();
        }

        private static void OnReflection(StoryUI.ReflectionAnswer a)
        {
            if (a.Attempt == 1 && a.Correct) SetFlag("reflok:" + a.Id);
            if (a.Correct) SetFlag("refl:" + a.Id);
        }

        private void Update()
        {
            // F5: muat ulang naskah JSON (untuk merevisi dialog tanpa menutup gim). Hanya editor / dev build.
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            var kb = Keyboard.current;
            if (kb != null && kb.f5Key.wasPressedThisFrame)
            {
                StoryContent.Reload();
                if (StoryUI.Instance != null) StoryUI.Instance.Toast("Naskah dimuat ulang", "Naskah", "");
            }
        }
    }
}
