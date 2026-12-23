using System;
using UnityEngine;

namespace Rein.Core
{
    /// <summary>
    /// Assist Mode (seperti di Celeste): pilihan bantuan agar setiap pemain bisa menikmati
    /// permainan dengan caranya sendiri. Disimpan di PlayerPrefs dan berlaku langsung.
    /// </summary>
    public static class AssistSettings
    {
        private const string SpeedKey = "rein.assist.speed", DashKey = "rein.assist.dash",
            StaminaKey = "rein.assist.stamina", InvincibleKey = "rein.assist.invincible";

        public const float MinSpeed = 0.5f;

        /// <summary>Dipanggil setiap kali ada pengaturan yang berubah (untuk pencatatan data).</summary>
        public static event Action Changed;

        private static bool loaded;
        private static float speed;
        private static bool dash, stamina, invincible;

        /// <summary>Kecepatan permainan, 0.5 – 1.0.</summary>
        public static float GameSpeed { get { Load(); return speed; } }
        public static bool InfiniteDash { get { Load(); return dash; } }
        public static bool InfiniteStamina { get { Load(); return stamina; } }
        public static bool Invincible { get { Load(); return invincible; } }

        public static bool AnyActive => GameSpeed < 0.999f || InfiniteDash || InfiniteStamina || Invincible;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            loaded = false;
            Changed = null;
        }

        private static void Load()
        {
            if (loaded) return;
            loaded = true;
            // Assist Mode dihapus dari menu pemain (hasil uji peneliti, 25 November 2026): bantuan ini menghilangkan
            // esensi tantangan. Pengaturan hanya dipakai mode developer dan selalu mati saat gim dibuka.
            speed = 1f; dash = false; stamina = false; invincible = false;
            PlayerPrefs.DeleteKey(SpeedKey); PlayerPrefs.DeleteKey(DashKey);
            PlayerPrefs.DeleteKey(StaminaKey); PlayerPrefs.DeleteKey(InvincibleKey);
        }

        public static void StepSpeed(int dir)
        {
            float v = Mathf.Clamp(Mathf.Round((GameSpeed + dir * 0.1f) * 10f) / 10f, MinSpeed, 1f);
            if (Mathf.Approximately(v, speed)) return;
            speed = v;
            Changed?.Invoke();
        }

        public static void ToggleInfiniteDash() { dash = !InfiniteDash; Save(DashKey, dash); }
        public static void ToggleInfiniteStamina() { stamina = !InfiniteStamina; Save(StaminaKey, stamina); }
        public static void ToggleInvincible() { invincible = !Invincible; Save(InvincibleKey, invincible); }

        private static void Save(string key, bool value)
        {
            Changed?.Invoke();
        }

        /// <summary>Ringkasan singkat untuk log, mis. "kec=80%;dash;kebal".</summary>
        public static string Summary()
        {
            string s = $"kec={Mathf.RoundToInt(GameSpeed * 100)}%";
            if (InfiniteDash) s += ";dash";
            if (InfiniteStamina) s += ";stamina";
            if (Invincible) s += ";kebal";
            return s;
        }
    }
}
