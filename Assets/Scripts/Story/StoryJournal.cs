using System.Collections.Generic;
using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Buku Catatan Rein: materi psikoedukasi dari Kartu Refleksi yang sudah dibaca.
    /// Bisa dibuka kapan saja saat bermain (Tab / tombol Select) untuk membaca ulang.
    /// </summary>
    public static class StoryJournal
    {
        public static readonly List<Lesson> Lessons = new();

        /// <summary>
        /// Catatan yang sudah terbuka, urut sesuai penambahan (hanya-baca).
        /// Dipakai menu jeda untuk menulis ringkasan tanpa mengubah cara <see cref="Add"/> bekerja.
        /// </summary>
        public static IReadOnlyList<Lesson> Opened => Lessons;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear() => Lessons.Clear();

        public static void Add(Lesson lesson)
        {
            if (lesson == null || Lessons.Exists(l => l.Title == lesson.Title)) return;
            Lessons.Add(lesson);
        }

        public static string Format()
        {
            if (Lessons.Count == 0)
                return "<i>Belum ada catatan. Catatan bertambah setiap kali Rein menyelesaikan satu bab.</i>";

            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < Lessons.Count; i++)
            {
                Lesson l = Lessons[i];
                sb.Append($"<color=#9E5C2E>{i + 1}. {l.Title}</color>\n{l.Summary}\n");
                if (!string.IsNullOrEmpty(l.TryThis))
                    sb.Append($"<color=#7FE0D0>Coba ini:</color> {l.TryThis}\n");
                sb.Append('\n');
            }
            return sb.ToString().TrimEnd();
        }
    }
}
