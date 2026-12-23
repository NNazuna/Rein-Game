using System.Collections.Generic;
using UnityEngine;

namespace Rein.Core
{
    /// <summary>
    /// Pemuat gambar dari folder Resources. Semua gambar ini digambar di Aseprite (berkas sumber di
    /// Docs/Aset/Sumber_Aseprite), lalu diekspor sebagai PNG: satu gambar, atau lembar animasi mendatar
    /// (bingkai-bingkai berderet dari kiri ke kanan, lebar sama).
    /// </summary>
    public static class AsetGambar
    {
        private static readonly Dictionary<string, Sprite[]> Cache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Cache.Clear();

        /// <summary>Tekstur mentah (untuk gambar antarmuka OnGUI). Null bila berkas tidak ada.</summary>
        public static Texture2D Tekstur(string path)
        {
            var t = Resources.Load<Texture2D>(path);
            if (t == null) Debug.LogWarning($"[AsetGambar] Gambar tidak ditemukan: Resources/{path}.png");
            return t;
        }

        /// <summary>Memotong lembar animasi mendatar menjadi sprite, satu per bingkai.</summary>
        public static Sprite[] Lembar(string path, int lebarBingkai, float ppu, Vector2 pivot)
        {
            string key = $"{path}|{lebarBingkai}|{ppu}|{pivot.x}|{pivot.y}";
            if (Cache.TryGetValue(key, out var hasil)) return hasil;
            var tex = Tekstur(path);
            if (tex == null) return null;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            int n = Mathf.Max(1, tex.width / lebarBingkai);
            hasil = new Sprite[n];
            for (int i = 0; i < n; i++)
                hasil[i] = Sprite.Create(tex, new Rect(i * lebarBingkai, 0, lebarBingkai, tex.height), pivot, ppu, 0,
                    SpriteMeshType.FullRect);
            Cache[key] = hasil;
            return hasil;
        }

        /// <summary>Satu gambar utuh sebagai sprite.</summary>
        public static Sprite Satu(string path, float ppu, Vector2 pivot)
        {
            var tex = Resources.Load<Texture2D>(path);
            if (tex == null) { Debug.LogWarning($"[AsetGambar] Gambar tidak ditemukan: Resources/{path}.png"); return null; }
            return Lembar(path, tex.width, ppu, pivot)[0];
        }

        /// <summary>
        /// Menggambar bingkai 9 potong (sudut tetap, sisi dan tengah direntang) di OnGUI. <paramref name="tepi"/> adalah
        /// tebal sudut dalam piksel gambar, <paramref name="skala"/> ukuran satu piksel gambar di layar.
        /// </summary>
        public static void Bingkai9(Rect r, Texture2D tex, int tepi, float skala, Color warna)
        {
            if (tex == null) return;
            // Digambar langsung dalam piksel layar (matriks GUI dilepas sementara) dengan ukuran piksel gambar bilangan
            // bulat, supaya sudut dan tepi tidak terpotong tidak rata saat skala layar pecahan.
            Matrix4x4 m = GUI.matrix;
            Vector3 a = m.MultiplyPoint3x4(new Vector3(r.x, r.y, 0f)), z = m.MultiplyPoint3x4(new Vector3(r.xMax, r.yMax, 0f));
            int k = Mathf.Max(1, Mathf.RoundToInt(skala * m.m00));
            float x0 = Mathf.Round(a.x), y0 = Mathf.Round(a.y), x1 = Mathf.Round(z.x), y1 = Mathf.Round(z.y);
            float w = tex.width, h = tex.height, b = tepi * k;
            float u1 = tepi / w, u2 = 1f - tepi / w, v1 = tepi / h, v2 = 1f - tepi / h;
            float[] xs = { x0, x0 + b, x1 - b, x1 };
            float[] ys = { y0, y0 + b, y1 - b, y1 };
            float[] us = { 0f, u1, u2, 1f };
            float[] vs = { 1f, v2, v1, 0f }; // koordinat tekstur dihitung dari bawah
            Color lama = GUI.color;
            GUI.matrix = Matrix4x4.identity;
            GUI.color = warna;
            for (int iy = 0; iy < 3; iy++)
            for (int ix = 0; ix < 3; ix++)
            {
                var layar = new Rect(xs[ix], ys[iy], xs[ix + 1] - xs[ix], ys[iy + 1] - ys[iy]);
                if (layar.width <= 0f || layar.height <= 0f) continue;
                var uv = new Rect(us[ix], vs[iy + 1], us[ix + 1] - us[ix], vs[iy] - vs[iy + 1]);
                GUI.DrawTextureWithTexCoords(layar, tex, uv);
            }
            GUI.color = lama;
            GUI.matrix = m;
        }
    }
}
