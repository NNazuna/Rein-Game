using System;
using System.Collections.Generic;
using Rein.Player;
using UnityEngine;

namespace Rein.Story
{
    /// <summary>
    /// Rasa gerak yang mengikuti keadaan emosi Rein. Selama aturan aktif (flag mulai ada dan flag selesai belum ada),
    /// lari dan lompat Rein sedikit melemah lewat <see cref="PlayerController.MoveMultiplier"/>, tanpa mengubah
    /// PlayerController. Contoh: setelah membaca pesan Ibu sampai bertemu Mbah Sum, Rein berjalan lebih berat di jalan desa
    /// yang datar; setelah Mbah Sum berkata "kalau berat, jangan dipikul sendirian", gerak kembali ringan.
    /// Aturan hanya dipasang di bagian tanpa lompatan wajib, karena pengali juga sedikit menurunkan tinggi lompat.
    /// Serangan panik (<see cref="PanicOverlay"/>) tetap didahulukan.
    /// </summary>
    public class RasaGerak : MonoBehaviour
    {
        [Serializable]
        public class Aturan
        {
            public string nama;
            public string flagMulai;
            public string flagSelesai;
            [Range(0.5f, 1.2f)] public float pengali = 1f;
        }

        [SerializeField] private PlayerController player;
        [Tooltip("Dicek dari atas; aturan aktif pertama yang dipakai.")]
        [SerializeField] private List<Aturan> aturan = new()
        {
            new Aturan { nama = "Lelah sejak pesan Ibu sampai bertemu Mbah Sum (desa datar)", flagMulai = "done:pembuka_telepon", flagSelesai = "done:prolog", pengali = 0.85f },
        };
        [Tooltip("Kecepatan peralihan pengali per detik, supaya perubahan terasa halus.")]
        [SerializeField] private float laju = 0.5f;

        private float sekarang = 1f;
        private bool diterapkan;

        /// <summary>Pengali gerak yang sedang dipakai (1 = normal). Untuk pemeriksa otomatis.</summary>
        public float Pengali => sekarang;

        private void Awake()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
        }

        private float Target()
        {
            foreach (Aturan a in aturan)
            {
                if (!string.IsNullOrEmpty(a.flagMulai) && !StoryManager.HasFlag(a.flagMulai)) continue;
                if (!string.IsNullOrEmpty(a.flagSelesai) && StoryManager.HasFlag(a.flagSelesai)) continue;
                return a.pengali;
            }
            return 1f;
        }

        private void LateUpdate()
        {
            if (player == null) return;
            sekarang = Mathf.MoveTowards(sekarang, Target(), laju * Time.deltaTime);
            // Panik mengatur gerak sendiri; jangan ditimpa.
            if (PanicOverlay.Intensity > 0.001f) { diterapkan = false; return; }
            if (Mathf.Abs(sekarang - 1f) > 0.001f)
            {
                player.MoveMultiplier = sekarang;
                diterapkan = true;
            }
            else if (diterapkan)
            {
                player.MoveMultiplier = 1f;
                diterapkan = false;
            }
        }
    }
}
