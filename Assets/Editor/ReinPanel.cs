using System;
using System.IO;
using System.Linq;
using Rein.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Rein.EditorTools
{
    /// <summary>
    /// Panel kerja Rein yang ditambatkan di samping Inspector: daftar room (klik untuk melompat ke room di Scene view),
    /// pilihan lapisan tilemap untuk Tile Palette, alat bangun ulang, dan pengaturan uji (mode developer, pemeriksa,
    /// cadangan simpanan). Menu "Rein > Atur Tata Letak Kerja" menambatkan Tile Palette dan panel ini di samping Inspector.
    /// </summary>
    public class ReinPanel : EditorWindow
    {
        private Vector2 scroll;
        private string cari = "";
        private static string DataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config/unity3d/Rein/Rein");

        [MenuItem("Rein/Panel Rein (room, lapisan, uji)")]
        public static void Buka() => GetWindow<ReinPanel>("Rein");

        [MenuItem("Rein/Atur Tata Letak Kerja (Tile Palette dan Panel di samping Inspector)")]
        public static void AturTataLetak()
        {
            Type inspector = Cari("UnityEditor.InspectorWindow");
            Type palette = Cari("GridPaintPaletteWindow");
            Type console = Cari("UnityEditor.ConsoleWindow");
            Type project = Cari("UnityEditor.ProjectBrowser");
            Type game = Cari("UnityEditor.GameView");
            Type scene = typeof(SceneView);
            if (palette != null && inspector != null) Dok(palette, "Tile Palette", inspector);
            if (inspector != null) Dok(typeof(ReinPanel), "Rein", inspector);
            if (console != null && project != null) Dok(console, null, project);
            if (game != null) Dok(game, null, scene);
            if (inspector != null) EditorWindow.FocusWindowIfItsOpen(inspector);
            Debug.Log("[Rein] Tata letak kerja: Inspector, Tile Palette, dan Rein di kanan; Console di samping Project; Game di samping Scene. " +
                      "Simpan lewat Window > Layouts > Save Layout... agar bisa dipakai lagi.");
        }

        /// <summary>Membuka jendela bertipe <paramref name="t"/> dan menambatkannya sebagai tab di samping <paramref name="sebelah"/>.</summary>
        private static void Dok(Type t, string judul, Type sebelah)
        {
            var m = typeof(EditorWindow).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .First(x => x.Name == "GetWindow" && x.IsGenericMethodDefinition && x.GetParameters().Length == 3 &&
                            x.GetParameters()[0].ParameterType == typeof(string) && x.GetParameters()[2].ParameterType == typeof(Type[]));
            m.MakeGenericMethod(t).Invoke(null, new object[] { judul, false, new[] { sebelah } });
        }

        private static Type Cari(string nama) =>
            AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => { try { return a.GetTypes(); } catch { return Array.Empty<Type>(); } })
                .FirstOrDefault(t => t.FullName == nama || t.Name == nama);

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            // ---------- Room ----------
            EditorGUILayout.LabelField("Room (klik untuk melompat)", EditorStyles.boldLabel);
            cari = EditorGUILayout.TextField("Cari", cari);
            var rooms = FindObjectsByType<Room>(FindObjectsInactive.Include)
                .Where(r => r.GetComponent<Collider2D>() != null)
                .OrderBy(r => r.GetComponent<Collider2D>().bounds.min.x).ThenBy(r => r.GetComponent<Collider2D>().bounds.min.y);
            foreach (var r in rooms)
            {
                string judul = $"{r.Title}  ({r.name})";
                if (!string.IsNullOrEmpty(cari) && judul.IndexOf(cari, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (GUILayout.Button(judul, EditorStyles.miniButtonLeft)) Lompat(r);
            }

            // ---------- Lapisan ----------
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Lapisan untuk dilukis (Tile Palette)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Pilih lapisan, lalu lukis di Scene view dengan Tile Palette.", MessageType.None);
            var maps = FindObjectsByType<Tilemap>(FindObjectsInactive.Include).OrderBy(t => t.name).ToArray();
            for (int i = 0; i < maps.Length; i += 3)
            {
                EditorGUILayout.BeginHorizontal();
                for (int k = i; k < Mathf.Min(i + 3, maps.Length); k++)
                {
                    bool aktif = Selection.activeGameObject == maps[k].gameObject;
                    GUI.backgroundColor = aktif ? new Color(0.6f, 0.9f, 0.6f) : Color.white;
                    if (GUILayout.Button(maps[k].name)) { Selection.activeGameObject = maps[k].gameObject; EditorGUIUtility.PingObject(maps[k]); }
                }
                GUI.backgroundColor = Color.white;
                EditorGUILayout.EndHorizontal();
            }

            // ---------- Alat ----------
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Alat", EditorStyles.boldLabel);
            var sv = SceneView.lastActiveSceneView;
            if (sv != null)
            {
                bool g = EditorGUILayout.ToggleLeft("Tampilkan penanda (Gizmos) di Scene view", sv.drawGizmos);
                if (g != sv.drawGizmos) { sv.drawGizmos = g; sv.Repaint(); }
            }
            if (GUILayout.Button("Bangun ulang petak otomatis")) EditorApplication.ExecuteMenuItem("Rein/Bangun Ulang Petak Otomatis (tema batu per bab)");
            if (GUILayout.Button("Bangun ulang latar parallax")) EditorApplication.ExecuteMenuItem("Rein/Bangun Ulang Latar Parallax (semua zona)");
            if (GUILayout.Button("Simpan scene")) EditorSceneManager.SaveOpenScenes();

            // ---------- Uji ----------
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Uji", EditorStyles.boldLabel);
            Saklar("Mode developer (F1 saat Play)", "dev.on");
            Saklar("Pemeriksa otomatis saat Play", "verify.on");
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Cadangkan simpanan")) Cadangkan();
            if (GUILayout.Button("Buka laporan pemeriksa"))
            {
                string p = Path.Combine(DataDir, "verify/report.txt");
                if (File.Exists(p)) EditorUtility.OpenWithDefaultApp(p); else Debug.Log("[Rein] Laporan belum ada: " + p);
            }
            EditorGUILayout.EndHorizontal();
            GUI.backgroundColor = EditorApplication.isPlaying ? new Color(1f, 0.6f, 0.6f) : new Color(0.6f, 0.9f, 0.6f);
            if (GUILayout.Button(EditorApplication.isPlaying ? "Hentikan Play" : "Cadangkan simpanan lalu Play", GUILayout.Height(26)))
            {
                if (!EditorApplication.isPlaying) Cadangkan();
                EditorApplication.isPlaying = !EditorApplication.isPlaying;
            }
            GUI.backgroundColor = Color.white;

            EditorGUILayout.EndScrollView();
        }

        private static void Lompat(Room r)
        {
            Bounds b = r.GetComponent<Collider2D>().bounds;
            Selection.activeGameObject = r.gameObject;
            var sv = SceneView.lastActiveSceneView;
            if (sv == null) return;
            sv.in2DMode = true;
            sv.Frame(b, false);
            sv.Repaint();
        }

        private static void Saklar(string label, string berkas)
        {
            string p = Path.Combine(DataDir, berkas);
            bool ada = File.Exists(p);
            bool baru = EditorGUILayout.ToggleLeft(label, ada);
            if (baru == ada) return;
            Directory.CreateDirectory(DataDir);
            if (baru) File.WriteAllText(p, "1"); else File.Delete(p);
        }

        private static void Cadangkan()
        {
            string src = Path.Combine(DataDir, "rein_cerita.json");
            if (!File.Exists(src)) { Debug.Log("[Rein] Belum ada simpanan untuk dicadangkan."); return; }
            string dir = Path.Combine(DataDir, "cadangan"); Directory.CreateDirectory(dir);
            string dst = Path.Combine(dir, $"rein_cerita_{DateTime.Now:yyyy-MM-dd_HHmmss}.json");
            File.Copy(src, dst);
            Debug.Log("[Rein] Simpanan dicadangkan: " + dst);
        }

        private void OnInspectorUpdate() => Repaint();
    }
}
