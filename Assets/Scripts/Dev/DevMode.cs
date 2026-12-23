using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Rein.Core;
using Rein.Level;
using Rein.Player;
using Rein.Story;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Rein.Dev
{
    /// <summary>
    /// Mode developer SEMENTARA untuk menguji gim dengan cepat (permintaan peneliti, 25 November 2026).
    /// Aktif hanya bila berkas <c>dev.on</c> ada di persistentDataPath (~/.config/unity3d/Rein/Rein/dev.on).
    /// Tekan F1 untuk membuka panel:
    ///  - Lewati cerita otomatis: adegan dan dialog langsung dilewati, momen refleksi dijawab benar.
    ///  - Teleport ke room mana saja.
    ///  - Simpan dan muat titik uji (3 slot): menyimpan progres cerita dan posisi Rein.
    ///  - Kebal, dash tanpa batas, stamina tanpa batas.
    /// Hapus dev.on sebelum pengujian responden dan sebelum build final.
    /// </summary>
    public class DevMode : MonoBehaviour
    {
        private const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static string Dir => Application.persistentDataPath;
        public static bool Active { get; private set; }

        private bool panel, autoSkip;
        private Vector2 scroll;
        private float confirmTimer;
        private static Vector3? pendingPos;
        private string pesan = ""; private float pesanSampai;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!File.Exists(Path.Combine(Dir, "dev.on"))) return;
            Active = true;
            var go = new GameObject("DevMode"); DontDestroyOnLoad(go); go.AddComponent<DevMode>();
            SceneManager.sceneLoaded += (s, m) => ApplyPending();
        }

        private static void ApplyPending()
        {
            if (pendingPos == null) return;
            var p = FindAnyObjectByType<PlayerController>(); if (p == null) return;
            p.Teleport(pendingPos.Value); pendingPos = null;
            var cam = FindAnyObjectByType<Rein.CameraSystem.CameraFollow2D>(); if (cam != null) cam.Snap();
        }

        private void Update()
        {
            var k = Keyboard.current;
            if (k != null && k.f1Key.wasPressedThisFrame) panel = !panel;
            if (autoSkip) SkipStory();
        }

        // ---------- lewati cerita ----------
        private void SkipStory()
        {
            var cp = CutscenePlayer.Instance;
            if (CutscenePlayer.Playing && cp != null) cp.GetType().GetField("skipping", F)?.SetValue(cp, true);
            var ui = StoryUI.Instance;
            if (ui == null || !StoryUI.IsOpen) return;
            confirmTimer -= Time.unscaledDeltaTime;
            if (confirmTimer > 0f) return;
            confirmTimer = 0.05f;
            if (ui.CurrentIsChoice && ui.CurrentChosen < 0)
            {
                var pages = ui.GetType().GetField("pages", F)?.GetValue(ui) as System.Collections.IList;
                var opts = pages != null && pages.Count > 0 ? pages[0].GetType().GetField("Options", F)?.GetValue(pages[0]) as ChoiceOption[] : null;
                int benar = 0;
                if (opts != null) for (int i = 0; i < opts.Length; i++) if (opts[i].Correct) { benar = i; break; }
                ui.Choose(benar);
                return;
            }
            ui.TestConfirm();
        }

        // ---------- simpan dan muat titik uji ----------
        private void SaveSlot(int n)
        {
            var p = FindAnyObjectByType<PlayerController>(); if (p == null) return;
            try
            {
                string cerita = File.Exists(StoryManager.SavePath) ? File.ReadAllText(StoryManager.SavePath) : "{}";
                Vector3 pos = p.transform.position;
                File.WriteAllText(Path.Combine(Dir, $"dev_slot{n}.json"), cerita);
                File.WriteAllText(Path.Combine(Dir, $"dev_slot{n}.pos"), $"{pos.x.ToString(System.Globalization.CultureInfo.InvariantCulture)};{pos.y.ToString(System.Globalization.CultureInfo.InvariantCulture)};{(Room.Current != null ? Room.Current.Title : "-")}");
                Info($"Slot {n} disimpan ({(Room.Current != null ? Room.Current.Title : "-")})");
            }
            catch (Exception e) { Info("Gagal menyimpan: " + e.Message); }
        }

        private void LoadSlot(int n)
        {
            string j = Path.Combine(Dir, $"dev_slot{n}.json"), ps = Path.Combine(Dir, $"dev_slot{n}.pos");
            if (!File.Exists(j) || !File.Exists(ps)) { Info($"Slot {n} kosong"); return; }
            File.Copy(j, StoryManager.SavePath, true);
            var a = File.ReadAllText(ps).Split(';');
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            pendingPos = new Vector3(float.Parse(a[0], inv), float.Parse(a[1], inv), 0f);
            typeof(StoryManager).GetField("data", F)?.SetValue(null, null);      // baca ulang progres dari berkas
            typeof(GameFlow).GetField("skipTitleOnce", F)?.SetValue(null, true);  // langsung bermain, tanpa layar judul
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private static string SlotLabel(int n)
        {
            string ps = Path.Combine(Dir, $"dev_slot{n}.pos");
            if (!File.Exists(ps)) return "kosong";
            var a = File.ReadAllText(ps).Split(';'); return a.Length > 2 ? a[2] : "?";
        }

        private void Info(string s) { pesan = s; pesanSampai = Time.unscaledTime + 3f; }

        // ---------- panel ----------
        private void OnGUI()
        {
            GUI.depth = -1000;
            var lab = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
            lab.normal.textColor = new Color(1f, 0.6f, 0.3f);
            // Tulisan mode developer hanya tampil saat panel F1 terbuka, supaya layar bersih untuk rekaman demo.
            if (!panel) return;
            GUI.Label(new Rect(8, 4, 600, 22), "MODE DEVELOPER (F1)" + (autoSkip ? "  ·  lewati cerita AKTIF" : ""), lab);
            if (Time.unscaledTime < pesanSampai) GUI.Label(new Rect(8, 24, 600, 22), pesan, lab);

            var p = FindAnyObjectByType<PlayerController>();
            GUILayout.BeginArea(new Rect(10, 48, 380, Screen.height - 60), GUI.skin.box);
            GUILayout.Label("<b>Mode developer (sementara)</b>", new GUIStyle(GUI.skin.label) { richText = true, fontSize = 14 });
            autoSkip = GUILayout.Toggle(autoSkip, " Lewati cerita otomatis (refleksi dijawab benar)");
            bool kebal = GUILayout.Toggle(AssistSettings.Invincible, " Kebal duri dan jurang");
            if (kebal != AssistSettings.Invincible) AssistSettings.ToggleInvincible();
            bool dash = GUILayout.Toggle(AssistSettings.InfiniteDash, " Dash tanpa batas");
            if (dash != AssistSettings.InfiniteDash) AssistSettings.ToggleInfiniteDash();
            bool stam = GUILayout.Toggle(AssistSettings.InfiniteStamina, " Stamina tanpa batas");
            if (stam != AssistSettings.InfiniteStamina) AssistSettings.ToggleInfiniteStamina();
            if (GUILayout.Button("Lewati adegan yang sedang berjalan")) { var cp = CutscenePlayer.Instance; cp?.GetType().GetField("skipping", F)?.SetValue(cp, true); }

            GUILayout.Space(6);
            GUILayout.Label("Titik uji (progres cerita + posisi):");
            for (int n = 1; n <= 3; n++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"Slot {n}: {SlotLabel(n)}", GUILayout.Width(190));
                if (GUILayout.Button("Simpan")) SaveSlot(n);
                if (GUILayout.Button("Muat")) LoadSlot(n);
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6);
            GUILayout.Label("Teleport ke room:");
            scroll = GUILayout.BeginScrollView(scroll);
            foreach (var r in FindObjectsByType<Room>().OrderBy(r => r.Bounds.x).ThenBy(r => r.Bounds.y))
            {
                if (GUILayout.Button($"{r.Title}  ({r.name})") && p != null)
                {
                    p.Teleport(r.SpawnPosition); r.Enter(p);
                    var cam = FindAnyObjectByType<Rein.CameraSystem.CameraFollow2D>(); if (cam != null) cam.Snap();
                    Info("Teleport: " + r.Title);
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
