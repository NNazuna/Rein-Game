#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Rein.Core;
using Rein.Level;
using Rein.Player;
using Rein.Story;
using UnityEngine;

namespace Rein.Dev
{
    /// <summary>
    /// Mengambil tangkapan layar untuk lampiran skripsi. Aktif hanya bila berkas "shots.on"
    /// ada di persistentDataPath. Hasil disimpan di persistentDataPath/shots/.
    /// </summary>
    public class ReinShots : MonoBehaviour
    {
        private static string Dir => Path.Combine(Application.persistentDataPath, "shots");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!File.Exists(Path.Combine(Application.persistentDataPath, "shots.on"))) return;
            var go = new GameObject("ReinShots");
            go.AddComponent<ReinShots>();
            DontDestroyOnLoad(go);
        }

        private static void Shot(string name)
        {
            Directory.CreateDirectory(Dir);
            ScreenCapture.CaptureScreenshot(Path.Combine(Dir, name + ".png"));
            Debug.Log("ReinShots: " + name);
        }

        private static void GoRoom(string roomName, float x, float y)
        {
            PlayerController p = FindAnyObjectByType<PlayerController>();
            if (p == null) { Debug.LogWarning("ReinShots: player tidak ada"); return; }
            p.Teleport(new Vector2(x, y));
            Room room = Array.Find(FindObjectsByType<Room>(), r => r.name == roomName);
            if (room != null) room.Enter(p);
            var cam = FindAnyObjectByType<Rein.CameraSystem.CameraFollow2D>();
            if (cam != null) cam.Snap();
        }

        private IEnumerator Start()
        {
            // Jeda panjang: beri waktu memaksimalkan Game view (Shift+Space) sebelum memotret.
            yield return new WaitForSecondsRealtime(12f);
            GameFlow flow = GameFlow.Instance;
            if (flow == null) yield break;

            // 1. Menu judul
            flow.TestDismissNotice();
            yield return new WaitForSecondsRealtime(1.5f);
            Shot("01_menu_judul");

            flow.CloseMenus();
            yield return new WaitForSecondsRealtime(1.2f);

            // 2. Menu jeda + Assist (sebelum ada dialog yang menutupi)
            if (!player_IsDead())
            {
                flow.OpenPause();
                yield return new WaitForSecondsRealtime(1.2f);
                Shot("09_menu_jeda");
                flow.CloseMenus();
                yield return new WaitForSecondsRealtime(0.8f);
            }

            // 2-6. Ruang cerita (posisi eksplisit, bukan titik spawn)
            string[][] rooms =
            {
                new[] { "Warung", "-140", "3", "02_prolog_warung" },
                new[] { "Room1", "20", "3", "03_tutorial_pasak" },
                new[] { "Room5", "180", "3", "04_kejaran_gema" },
                new[] { "E1", "600", "3", "05_jembatan_kabut" },
                new[] { "PuncakAkhir", "830", "54", "06_puncak" },
            };
            foreach (string[] r in rooms)
            {
                GoRoom(r[0], float.Parse(r[1], System.Globalization.CultureInfo.InvariantCulture),
                    float.Parse(r[2], System.Globalization.CultureInfo.InvariantCulture));
                yield return new WaitForSecondsRealtime(2.0f);
                Shot(r[3]);
            }

            // 7. Momen refleksi (halaman kartu)
            Step[] ep = StoryContent.Cutscene("b1_kolam");
            int ri = ep == null ? -1 : Array.FindIndex(ep, s => s.Type == Step.Kind.Reflection);
            if (ri >= 0 && StoryUI.Instance != null)
            {
                StoryUI.Instance.PlayBeat("shot_refl", new[] { ep[ri] });
                yield return new WaitForSecondsRealtime(2.0f);
                Shot("07_momen_refleksi");
                StoryUI.Instance.Confirm();
                yield return new WaitForSecondsRealtime(1.0f);
                StoryUI.Instance.Confirm();
                yield return new WaitForSecondsRealtime(0.8f);
            }

            // 8. Catatan Rein (buku catatan)
            if (StoryUI.Instance != null)
            {
                MethodInfo setJournal = typeof(StoryUI).GetMethod("SetJournal", BindingFlags.Instance | BindingFlags.NonPublic);
                setJournal?.Invoke(StoryUI.Instance, new object[] { true });
                yield return new WaitForSecondsRealtime(1.2f);
                Shot("08_catatan_rein");
                setJournal?.Invoke(StoryUI.Instance, new object[] { false });
                yield return new WaitForSecondsRealtime(0.6f);
            }

            Debug.Log("ReinShots: selesai");
        }

        private static bool player_IsDead()
        {
            PlayerController p = FindAnyObjectByType<PlayerController>();
            return p != null && p.IsDead;
        }
    }
}
#endif
