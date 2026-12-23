using System.Collections.Generic;
using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Mencatat adegan cerita yang sudah pernah dilihat sampai selesai (disimpan di PlayerPrefs).
    /// Hanya adegan yang sudah dilihat yang boleh dipercepat atau dilewati; materi
    /// psikoedukasi dan Catatan Pikiran tetap terkunci (lihat <see cref="Speaker.IsLocked"/>).
    /// </summary>
    public static class StoryProgress
    {
        private const string Key = "rein.story.seen";
        private static List<string> seen;

        private static List<string> Seen
        {
            get
            {
                if (seen != null) return seen;
                seen = new List<string>();
                string raw = PlayerPrefs.GetString(Key, "");
                if (raw.Length > 0) seen.AddRange(raw.Split('|'));
                return seen;
            }
        }

        public static bool IsSeen(string id) => !string.IsNullOrEmpty(id) && Seen.Contains(id);

        public static void MarkSeen(string id)
        {
            if (string.IsNullOrEmpty(id) || Seen.Contains(id)) return;
            Seen.Add(id);
            PlayerPrefs.SetString(Key, string.Join("|", Seen));
            PlayerPrefs.Save();
        }

        public static void ResetAll()
        {
            seen = new List<string>();
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }
}
