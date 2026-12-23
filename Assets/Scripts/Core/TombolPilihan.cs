using System;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rein.Core
{
    /// <summary>
    /// Tombol papan ketik pilihan pemain (menu "Atur tombol"). Ditambahkan setelah responden kedua (10 Desember 2026)
    /// kesulitan dengan tata letak bawaan. Selama tidak ada yang diubah, permainan memakai tombol bawaan beserta
    /// alternatifnya (WASD, Spasi, J, K, Shift, E, L, Ctrl). Begitu satu tombol diubah, setiap aksi memakai tepat satu
    /// tombol pilihan supaya tidak ada tombol yang bentrok. Semua label tombol di kartu, panel latihan, dan papan
    /// petunjuk ikut berganti lewat <see cref="Token"/> dan <see cref="Teks"/>.
    /// </summary>
    public static class TombolPilihan
    {
        public enum Aksi { Kiri, Kanan, Atas, Bawah, Lompat, Dash, Pegangan, Pasak, Napas }

        private static readonly Key[] Bawaan =
            { Key.LeftArrow, Key.RightArrow, Key.UpArrow, Key.DownArrow, Key.C, Key.X, Key.Z, Key.V, Key.B };

        /// <summary>Huruf atau panah yang tertulis di naskah dan kartu untuk setiap aksi (tombol bawaan).</summary>
        private static readonly string[] TokenBawaan = { "←", "→", "↑", "↓", "C", "X", "Z", "V", "B" };

        public static readonly string[] NamaAksi =
            { "Ke kiri", "Ke kanan", "Ke atas / naik", "Ke bawah / merunduk", "Lompat", "Melesat (dash)", "Pegangan dinding", "Pasak", "Bernapas" };

        private const string Awalan = "rein.tombol.";
        private static Key[] kini;

        /// <summary>Dipanggil setiap kali tombol berubah (input pemain dibangun ulang).</summary>
        public static event Action Berubah;

        private static Key[] Kini
        {
            get
            {
                if (kini != null) return kini;
                kini = (Key[])Bawaan.Clone();
                for (int i = 0; i < kini.Length; i++)
                {
                    string s = PlayerPrefs.GetString(Awalan + (Aksi)i, "");
                    if (s != "" && Enum.TryParse(s, out Key k) && k != Key.None) kini[i] = k;
                }
                return kini;
            }
        }

        public static Key Get(Aksi a) => Kini[(int)a];

        /// <summary>True bila pemain sudah mengubah setidaknya satu tombol.</summary>
        public static bool AdaUbahan
        {
            get { for (int i = 0; i < Bawaan.Length; i++) if (Kini[i] != Bawaan[i]) return true; return false; }
        }

        /// <summary>Tombol yang dipakai menu, Catatan Rein, dan jeda; tidak bisa dipakai untuk aksi.</summary>
        public static bool Ditolak(Key k) =>
            k is Key.None or Key.Escape or Key.Enter or Key.NumpadEnter or Key.Tab or Key.Backspace or Key.F1 or Key.F9;

        /// <summary>Pasang tombol untuk aksi. Bila tombol itu sudah dipakai aksi lain, keduanya bertukar.</summary>
        public static void Set(Aksi a, Key k)
        {
            if (Ditolak(k)) return;
            Key lama = Get(a);
            for (int i = 0; i < Kini.Length; i++)
                if (i != (int)a && Kini[i] == k) Kini[i] = lama;
            Kini[(int)a] = k;
            Simpan();
        }

        public static void KembalikanBawaan()
        {
            kini = (Key[])Bawaan.Clone();
            Simpan();
        }

        private static void Simpan()
        {
            for (int i = 0; i < Kini.Length; i++)
            {
                if (Kini[i] == Bawaan[i]) PlayerPrefs.DeleteKey(Awalan + (Aksi)i);
                else PlayerPrefs.SetString(Awalan + (Aksi)i, Kini[i].ToString());
            }
            PlayerPrefs.Save();
            Berubah?.Invoke();
        }

        /// <summary>Jalur Input System untuk tombol (mis. "&lt;Keyboard&gt;/c").</summary>
        public static string Jalur(Key k)
        {
            var kb = Keyboard.current;
            if (kb != null) return kb[k].path.Replace("/Keyboard", "<Keyboard>");
            string n = k.ToString();
            return "<Keyboard>/" + char.ToLowerInvariant(n[0]) + n.Substring(1);
        }

        /// <summary>Nama tombol yang pendek untuk ditulis di kotak tombol.</summary>
        public static string Label(Key k) => k switch
        {
            Key.LeftArrow => "←", Key.RightArrow => "→", Key.UpArrow => "↑", Key.DownArrow => "↓",
            Key.Space => "Spasi", Key.LeftShift => "Shift", Key.RightShift => "Shift kanan",
            Key.LeftCtrl => "Ctrl", Key.RightCtrl => "Ctrl kanan", Key.LeftAlt => "Alt", Key.RightAlt => "Alt kanan",
            >= Key.A and <= Key.Z => k.ToString(),
            >= Key.Digit1 and <= Key.Digit0 => k.ToString().Replace("Digit", ""),
            _ => Keyboard.current != null ? Keyboard.current[k].displayName : k.ToString(),
        };

        public static string Label(Aksi a) => Label(Get(a));

        /// <summary>Ganti satu label tombol bawaan ("C", "←", ...) dengan tombol pilihan pemain.</summary>
        public static string Token(string t)
        {
            if (string.IsNullOrEmpty(t) || !AdaUbahan) return t;
            int i = Array.IndexOf(TokenBawaan, t);
            return i >= 0 ? Label((Aksi)i) : t;
        }

        private static readonly Regex PolaToken = new(@"(?<![\p{L}\p{N}])([CXZVB←→↑↓])(?![\p{L}\p{N}])");

        /// <summary>Ganti nama tombol bawaan di dalam kalimat ("Tahan Z di dinding") dengan tombol pilihan pemain.</summary>
        public static string Teks(string s)
        {
            if (string.IsNullOrEmpty(s) || !AdaUbahan) return s;
            return PolaToken.Replace(s, m => Token(m.Value));
        }
    }
}
