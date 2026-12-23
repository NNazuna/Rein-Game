using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Rein.EditorTools
{
    /// <summary>
    /// Membuat build Rein untuk Linux (x86_64) dan Windows (.exe, Mono) ke folder ~/Rein/Build/&lt;tanggal&gt;/.
    /// Bisa dari menu "Rein &gt; Build" atau dari baris perintah (Unity tertutup):
    /// Unity -batchmode -quit -projectPath ~/Rein/Rein -executeMethod Rein.EditorTools.ReinBuild.Linux
    /// Build Windows dari Linux butuh modul "Windows Build Support (Mono)" di Unity Hub; IL2CPP untuk Windows hanya bisa dari Windows.
    /// Platform utama penelitian adalah Linux (dimainkan di laptop peneliti); build Windows hanya cadangan.
    /// </summary>
    public static class ReinBuild
    {
        private static string Akar => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Rein", "Build",
            DateTime.Now.ToString("yyyy-MM-dd"));

        private static string[] Scene => EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();

        [MenuItem("Rein/Build/Linux (x86_64)")]
        public static void Linux() => Bangun(BuildTarget.StandaloneLinux64, Path.Combine(Akar, "Rein_Linux", "Rein.x86_64"));

        [MenuItem("Rein/Build/Windows (.exe, Mono)")]
        public static void Windows() => Bangun(BuildTarget.StandaloneWindows64, Path.Combine(Akar, "Rein_Windows", "Rein.exe"));

        private static void Bangun(BuildTarget target, string keluaran)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
            {
                Debug.LogError($"[ReinBuild] Modul build untuk {target} belum terpasang. Tambahkan lewat Unity Hub > Installs > Add modules.");
                if (Application.isBatchMode) EditorApplication.Exit(2);
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(keluaran));
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            var opsi = new BuildPlayerOptions { scenes = Scene, locationPathName = keluaran, target = target, options = BuildOptions.None };
            BuildReport laporan = BuildPipeline.BuildPlayer(opsi);
            BuildSummary r = laporan.summary;
            Debug.Log($"[ReinBuild] {target}: {r.result}, {r.totalSize / (1024f * 1024f):F1} MB, {r.totalErrors} galat, {r.totalWarnings} peringatan -> {keluaran}");
            if (Application.isBatchMode) EditorApplication.Exit(r.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
