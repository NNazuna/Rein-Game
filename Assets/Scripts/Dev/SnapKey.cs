using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rein.Dev
{
    /// <summary>
    /// Alat bantu saat mengembangkan: tekan F9 untuk menyimpan tangkapan layar
    /// berukuran dua kali lipat ke folder snap/ di persistentDataPath.
    /// Hanya aktif di Editor; tidak ikut ke dalam build permainan.
    /// </summary>
    public class SnapKey : MonoBehaviour
    {
#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var go = new GameObject("SnapKey (dev)");
            go.AddComponent<SnapKey>();
            DontDestroyOnLoad(go);
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || !kb.f9Key.wasPressedThisFrame) return;

            string dir = Path.Combine(Application.persistentDataPath, "snap");
            Directory.CreateDirectory(dir);
            string name = "snap_" + DateTime.Now.ToString("HHmmss") + ".png";
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name), 2);
            Debug.Log("SnapKey: disimpan " + name);
        }
#endif
    }
}
