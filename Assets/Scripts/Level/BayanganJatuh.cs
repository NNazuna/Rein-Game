using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Bayangan elips di tanah sebagai tanda bahwa sesuatu akan jatuh di titik itu. Bayangan membesar dan makin pekat
    /// selama tanda berlangsung, sehingga pemain sempat membaca bahaya sebelum batu tiba (telegraphing).
    /// </summary>
    public static class BayanganJatuh
    {
        private static Sprite sprite;

        private static Sprite Sprite
        {
            get
            {
                // Bayangan elips 32×8 digambar di Aseprite (Resources/Efek/Bayangan_Jatuh).
                if (sprite == null) sprite = Rein.Core.AsetGambar.Satu("Efek/Bayangan_Jatuh", 16f, new Vector2(0.5f, 0.5f));
                return sprite;
            }
        }

        /// <summary>Membuat objek bayangan (tidak aktif) dengan lebar dalam satuan dunia.</summary>
        public static SpriteRenderer Buat(Transform parent, float lebar)
        {
            var go = new GameObject("Bayangan_Jatuh");
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite;
            sr.sortingOrder = 5;
            go.transform.localScale = new Vector3(lebar / 2f, 1f, 1f);
            go.SetActive(false);
            return sr;
        }

        /// <summary>Atur posisi dan kekuatan bayangan; t dari 0 (baru muncul) sampai 1 (batu tiba).</summary>
        public static void Atur(SpriteRenderer sr, Vector2 tanah, float lebar, float t)
        {
            if (sr == null) return;
            sr.gameObject.SetActive(true);
            sr.transform.position = new Vector3(tanah.x, tanah.y - 0.1f, 0f);
            float k = Mathf.Lerp(0.35f, 1f, t);
            sr.transform.localScale = new Vector3(lebar / 2f * k, k, 1f);
            sr.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.45f, 0.85f, t));
        }
    }
}
