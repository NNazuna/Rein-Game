using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// HUD bintang (★) seperti stroberi di Celeste: total bintang yang sudah diamankan,
    /// bintang di bab yang sedang dimainkan, dan pemberitahuan singkat saat bintang didapat.
    /// Bab diambil dari huruf pertama judul room (A, B, C, ...).
    /// </summary>
    public class StarCounter : MonoBehaviour
    {
        private readonly List<MemoryFragment> stars = new();
        private readonly Dictionary<MemoryFragment, char> chapterOf = new();
        [Tooltip("Lama penghitung bintang tampil setelah masuk room atau mendapat bintang (detik).")]
        [SerializeField] private float showSeconds = 3f;

        private float flashTime = -10f;
        private float showUntil;
        private Room lastRoom;
        private GUIStyle style, bigStyle;

        private void Start()
        {
            Room[] rooms = FindObjectsByType<Room>();
            foreach (MemoryFragment f in FindObjectsByType<MemoryFragment>())
            {
                stars.Add(f);
                Room room = rooms.FirstOrDefault(r => f.transform.IsChildOf(r.transform));
                chapterOf[f] = room != null && room.Title.Length > 0 ? room.Title[0] : '?';
            }
        }

        private void OnEnable() => MemoryFragment.Collected += OnCollected;
        private void OnDisable() => MemoryFragment.Collected -= OnCollected;

        // Hanya bintang yang baru didapat (bukan yang dipulihkan dari simpanan) memunculkan pemberitahuan.
        private void OnCollected(MemoryFragment _)
        {
            flashTime = Time.time;
            showUntil = Time.unscaledTime + showSeconds;
        }

        private void Update()
        {
            // Penghitung hanya muncul sebentar saat masuk room baru, supaya tidak menutupi
            // sudut layar (dan petunjuk jalan rahasia) selama bermain.
            if (Room.Current != lastRoom)
            {
                lastRoom = Room.Current;
                showUntil = Time.unscaledTime + showSeconds;
            }
        }

        private void OnGUI()
        {
            if (stars.Count == 0 || Rein.Core.GameFlow.HudHidden || Rein.Core.GameFlow.StoryActive) return;
            float hudAlpha = Rein.Core.GameFlow.MenuOpen ? 1f : Mathf.Clamp01((showUntil - Time.unscaledTime) / 0.5f);
            if (hudAlpha <= 0f) return;
            Rein.Core.ReinFont.Apply();
            style ??= Rein.Core.ReinFont.Fix(new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight, richText = true });
            bigStyle ??= Rein.Core.ReinFont.Fix(new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
            // Ukuran mengikuti tinggi layar (acuan 540 px), dibulatkan ke kelipatan 16 agar font piksel tajam.
            float s = Screen.height / 540f;
            style.fontSize = Rein.Core.ReinFont.Px(20 * s);
            bigStyle.fontSize = Rein.Core.ReinFont.Px(30 * s);

            int got = stars.Count(st => st.IsActive);
            string text = $"<color=#FFE08A>★</color> {got} / {stars.Count}";

            Room room = Room.Current;
            if (room != null && room.Title.Length > 0)
            {
                char ch = room.Title[0];
                int inChapter = stars.Count(st => chapterOf[st] == ch);
                if (inChapter > 0)
                    text += $"\n<size={Rein.Core.ReinFont.Px(14 * s)}>Bab {ch}: {stars.Count(st => chapterOf[st] == ch && st.IsActive)} / {inChapter}</size>";
            }

            var rect = new Rect(Screen.width - 230 * s, 12 * s, 210 * s, 60 * s);
            GUI.color = new Color(0f, 0f, 0f, 0.6f * hudAlpha);
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), StripColor(text), style);
            GUI.color = new Color(1f, 1f, 1f, hudAlpha);
            GUI.Label(rect, text, style);
            GUI.color = Color.white;

            float age = Time.time - flashTime;
            if (age < 1.6f && !Rein.Core.GameFlow.MenuOpen)
            {
                GUI.color = new Color(1f, 0.88f, 0.54f, Mathf.Clamp01(1.6f - age));
                GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, 50 * s), "★ Bintang didapat!", bigStyle);
                GUI.color = Color.white;
            }
        }

        private static string StripColor(string s) =>
            System.Text.RegularExpressions.Regex.Replace(s, "<color=[^>]+>|</color>", "");
    }
}
