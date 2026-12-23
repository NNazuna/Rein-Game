using System.Collections.Generic;
using Rein.Player;
using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Pose tubuh Rein di adegan, dipicu langkah naskah <c>{"do": "event", "name": "pose:duduk"}</c> dan dilepas
    /// dengan <c>"pose:"</c> (kosong). Pose juga lepas sendiri begitu adegan selesai, supaya tidak terbawa ke permainan.
    /// Sprite diambil dari Resources/Pose/Rein_&lt;pose&gt;_Body_&lt;n&gt;.png dan Rein_&lt;pose&gt;_Hair_&lt;n&gt;.png (n mulai 0).
    /// Pose yang dipakai: duduk (memeluk lutut), gemetar (2 frame), menunduk.
    /// </summary>
    public class PoseRein : MonoBehaviour
    {
        private static readonly Dictionary<string, (Sprite[] body, Sprite[] hair)> cache = new();
        private bool aktif;

        private void OnEnable() => StoryUI.StoryEvent += OnStoryEvent;
        private void OnDisable() { StoryUI.StoryEvent -= OnStoryEvent; PlayerSpriteAnimator.ClearPose(); }

        private void OnStoryEvent(string name)
        {
            if (name == null || !name.StartsWith("pose:")) return;
            string pose = name.Substring(5);
            if (string.IsNullOrEmpty(pose)) { PlayerSpriteAnimator.ClearPose(); aktif = false; return; }
            var (body, hair) = Muat(pose);
            // Pose yang belum digambar peneliti dilewati diam-diam; Rein tetap memakai sprite biasa.
            if (body.Length == 0) return;
            PlayerSpriteAnimator.SetPose(body, hair, pose == "gemetar" ? 14f : 3f);
            aktif = true;
        }

        private void Update()
        {
            if (aktif && !CutscenePlayer.Playing) { PlayerSpriteAnimator.ClearPose(); aktif = false; }
        }

        private static (Sprite[] body, Sprite[] hair) Muat(string pose)
        {
            if (cache.TryGetValue(pose, out var c)) return c;
            var b = new List<Sprite>(); var h = new List<Sprite>();
            for (int i = 0; i < 8; i++)
            {
                Sprite sb = Resources.Load<Sprite>($"Pose/Rein_{pose}_Body_{i}");
                if (sb == null) break;
                b.Add(sb);
                h.Add(Resources.Load<Sprite>($"Pose/Rein_{pose}_Hair_{i}"));
            }
            c = (b.ToArray(), h.ToArray());
            cache[pose] = c;
            return c;
        }
    }
}
