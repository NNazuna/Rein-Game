using System;
using System.Collections.Generic;
using Rein.Level;
using Rein.Player;
using UnityEngine;

namespace Rein.Core
{
    /// <summary>
    /// Pusat suara: efek suara (pool AudioSource) dan musik latar per bab dengan crossfade.
    /// Kode lain cukup memanggil <see cref="Play"/> dengan id suara.
    /// Volume disimpan di PlayerPrefs.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        [Serializable]
        public class Sound
        {
            public string id;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 1f;
            public float pitchJitter = 0.04f;
        }

        /// <summary>Suara untuk satu area. Cocok bila zona room sama dengan <see cref="match"/> atau judulnya diawali <see cref="match"/>.</summary>
        [Serializable]
        public class AreaClip
        {
            public string match;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 1f;
        }

        [SerializeField] private PlayerController player;
        [SerializeField] private List<Sound> sounds = new();
        [Tooltip("Musik latar per area, dicek dari atas: entri pertama yang cocok dengan zona room (mis. \"Hutan\") " +
                 "atau awal judul room (mis. \"Prolog\", \"1\", \"Kenangan\") yang dipakai.")]
        [SerializeField] private List<AreaClip> music = new();
        [Tooltip("Suara suasana (mis. angin) per area, aturan pencocokan sama dengan musik. Area tanpa entri = senyap.")]
        [SerializeField] private List<AreaClip> ambience = new();
        [Tooltip("Satu detak jantung (lub-dub), diulang makin rapat & keras mengikuti intensitas serangan panik.")]
        [SerializeField] private AudioClip heartbeat;
        [SerializeField, Range(0f, 1f)] private float heartbeatVolume = 0.9f;
        [SerializeField] private int voices = 12;
        [SerializeField] private float musicFade = 1.5f;

        private const string SfxKey = "rein.vol.sfx", MusicKey = "rein.vol.music";
        private static GameAudio instance;

        private readonly Dictionary<string, Sound> lookup = new();
        private AudioSource[] pool;
        private int next;
        private AudioSource musicA, musicB, ambienceSource, heartbeatSource;
        private AudioClip currentMusic;
        private float musicBlend = 1f, musicGain = 1f;
        private AreaClip currentAmbience;
        private float ambienceLevel;

        public static float SfxVolume { get; private set; } = 0.8f;
        public static float MusicVolume { get; private set; } = 0.5f;

        public static void SetVolumes(float sfx, float music)
        {
            SfxVolume = Mathf.Clamp01(sfx);
            MusicVolume = Mathf.Clamp01(music);
            PlayerPrefs.SetFloat(SfxKey, SfxVolume);
            PlayerPrefs.SetFloat(MusicKey, MusicVolume);
        }

        public static void Play(string id, float volumeScale = 1f, float pitch = 1f)
        {
            if (instance == null || !instance.lookup.TryGetValue(id, out Sound s) || s.clip == null) return;
            AudioSource src = instance.pool[instance.next];
            instance.next = (instance.next + 1) % instance.pool.Length;
            src.clip = s.clip;
            src.volume = s.volume * volumeScale * SfxVolume;
            src.pitch = pitch * (1f + UnityEngine.Random.Range(-s.pitchJitter, s.pitchJitter));
            src.Play();
        }

        private void Awake()
        {
            instance = this;
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            SfxVolume = PlayerPrefs.GetFloat(SfxKey, 0.8f);
            MusicVolume = PlayerPrefs.GetFloat(MusicKey, 0.5f);
            foreach (Sound s in sounds) if (!string.IsNullOrEmpty(s.id)) lookup[s.id] = s;

            pool = new AudioSource[voices];
            for (int i = 0; i < voices; i++) pool[i] = NewSource(false);
            musicA = NewSource(true);
            musicB = NewSource(true);
            ambienceSource = NewSource(true);
            heartbeatSource = NewSource(false);
        }

        private AudioSource NewSource(bool loop)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = true;
            return src;
        }

        private void OnEnable()
        {
            Rein.Story.StoryUI.StoryEvent += OnStoryEvent;
            if (player == null) return;
            player.Jumped += OnJumped;
            player.WallJumped += OnWallJumped;
            player.SuperJumped += OnSuperJumped;
            player.Dashed += OnDashed;
            player.Landed += OnLanded;
            player.ClimbStarted += OnClimb;
            player.Died += OnDied;
            player.Respawned += OnRespawned;
            player.AnchorPlaced += OnPlaced;
            player.AnchorRecalled += OnRecalled;
            player.AnchorArrived += OnArrived;
            player.AnchorBroken += OnBroken;
        }

        private void OnDisable()
        {
            Rein.Story.StoryUI.StoryEvent -= OnStoryEvent;
            if (player == null) return;
            player.Jumped -= OnJumped;
            player.WallJumped -= OnWallJumped;
            player.SuperJumped -= OnSuperJumped;
            player.Dashed -= OnDashed;
            player.Landed -= OnLanded;
            player.ClimbStarted -= OnClimb;
            player.Died -= OnDied;
            player.Respawned -= OnRespawned;
            player.AnchorPlaced -= OnPlaced;
            player.AnchorRecalled -= OnRecalled;
            player.AnchorArrived -= OnArrived;
            player.AnchorBroken -= OnBroken;
        }

        private void OnJumped() => Play("jump");
        private void OnWallJumped() => Play("jump", 1f, 1.12f);
        private void OnSuperJumped() => Play("jump", 1f, 0.85f);
        private void OnDashed(Vector2 dir) => Play("dash");
        private void OnClimb() => Play("grab", 0.6f);
        private void OnDied() => Play("death");
        private void OnRespawned() => Play("respawn");
        private void OnPlaced(Vector2 at) => Play("plant");
        private void OnRecalled() => Play("recall");
        private void OnArrived() => Play("arrive");
        private void OnBroken() => Play("anchorBreak");

        private void OnLanded(float fallSpeed)
        {
            if (fallSpeed < 120f) return;
            Play("land", Mathf.InverseLerp(120f, 480f, fallSpeed) * 0.7f + 0.3f);
        }

        private void Update()
        {
            UpdateMusic();
            UpdateAmbience();
            UpdateHeartbeat();
        }

        private void UpdateMusic()
        {
            if (adeganAktif && !Rein.Story.CutscenePlayer.Playing) { adeganAktif = false; adeganSenyap = false; adeganKlip = null; }
            AreaClip area = Room.Current != null ? Find(music, Room.Current) : null;
            AudioClip wanted = adeganKlip != null ? adeganKlip : area?.clip;
            if (adeganSenyap) musicGain = Mathf.MoveTowards(musicGain, 0f, Time.unscaledDeltaTime / Mathf.Max(0.1f, senyapFade));
            else if (adeganKlip != null) musicGain = Mathf.MoveTowards(musicGain, 1f, Time.unscaledDeltaTime / musicFade);
            else if (area != null) musicGain = Mathf.MoveTowards(musicGain, area.volume, Time.unscaledDeltaTime / musicFade);
            if (wanted != null && wanted != currentMusic)
            {
                // Lagu baru di musicB, lalu crossfade.
                (musicA, musicB) = (musicB, musicA);
                musicA.clip = wanted;
                musicA.Play();
                currentMusic = wanted;
                musicBlend = 0f;
            }
            musicBlend = Mathf.MoveTowards(musicBlend, 1f, Time.unscaledDeltaTime / musicFade);
            musicA.volume = musicBlend * MusicVolume * 0.6f * musicGain;
            musicB.volume = (1f - musicBlend) * MusicVolume * 0.6f * musicGain;
            if (musicBlend >= 1f && musicB.isPlaying) musicB.Stop();
        }

        /// <summary>Angin dll.: turun ke senyap, ganti klip, lalu naik lagi, supaya pergantian area tidak tersentak.</summary>
        private void UpdateAmbience()
        {
            AreaClip wanted = Room.Current != null ? FindAmbience(Room.Current) : currentAmbience;
            float step = Time.unscaledDeltaTime / musicFade;
            if (wanted != currentAmbience)
            {
                ambienceLevel = Mathf.MoveTowards(ambienceLevel, 0f, step);
                if (ambienceLevel <= 0f)
                {
                    currentAmbience = wanted;
                    ambienceSource.Stop();
                    ambienceSource.clip = wanted?.clip;
                    if (ambienceSource.clip != null) ambienceSource.Play();
                }
            }
            else ambienceLevel = Mathf.MoveTowards(ambienceLevel, 1f, step);
            ambienceSource.volume = ambienceLevel * (currentAmbience?.volume ?? 0f) * SfxVolume;
        }

        private void UpdateHeartbeat()
        {
            if (heartbeat == null) return;
            // Satu detak per ketukan; makin panik, makin rapat dan keras.
            float level = Rein.Story.PanicOverlay.Intensity;
            heartbeatTimer -= Time.unscaledDeltaTime;
            if (level <= 0.01f || heartbeatTimer > 0f) return;
            heartbeatTimer = Mathf.Lerp(1.1f, 0.45f, level);
            heartbeatSource.pitch = 0.95f + 0.1f * level;
            heartbeatSource.PlayOneShot(heartbeat, level * heartbeatVolume * SfxVolume);
        }

        private float heartbeatTimer;

        // ---------- Musik adegan ----------
        // Naskah dapat mengatur musik lewat event: "musik:senyap" (musik meredup sampai hening),
        // "musik:<nama klip>" (memutar salah satu klip di daftar musik), dan "musik:" (kembali ke musik area).
        // Pengaturan ini lepas sendiri saat adegan selesai.
        private bool adeganSenyap, adeganAktif;
        private AudioClip adeganKlip;
        [Tooltip("Lama musik meredup sampai hening pada \"musik:senyap\" (detik).")]
        [SerializeField] private float senyapFade = 2.5f;

        private void OnStoryEvent(string name)
        {
            if (name == "hujan_reda") { hujanReda = true; return; }
            if (name == null || !name.StartsWith("musik:")) return;
            string arg = name.Substring(6);
            adeganSenyap = false; adeganKlip = null; adeganAktif = arg.Length > 0;
            if (arg == "senyap") { adeganSenyap = true; return; }
            if (arg.Length == 0) return;
            foreach (AreaClip a in music)
                if (a.clip != null && a.clip.name == arg) { adeganKlip = a.clip; return; }
            Debug.LogWarning("GameAudio: klip musik tidak ada di daftar: " + arg);
            adeganAktif = false;
        }

        // Hujan Bab 2 reda di pondok (peristiwa "hujan_reda"). Sejak itu suara hujan di daftar suasana dilewati, supaya
        // tidak terdengar lagi padahal tetesannya (PixelRain) sudah berhenti.
        private bool hujanReda;
        private bool HujanSudahReda => hujanReda || Rein.Story.StoryManager.HasFlag("done:b2_pondok");

        private AreaClip FindAmbience(Room room)
        {
            bool reda = HujanSudahReda;
            foreach (AreaClip a in ambience)
            {
                if (string.IsNullOrEmpty(a.match) || !(room.Zone == a.match || room.Title.StartsWith(a.match))) continue;
                if (reda && a.clip != null && a.clip.name.IndexOf("Hujan", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                return a;
            }
            return null;
        }

        private static AreaClip Find(List<AreaClip> list, Room room)
        {
            foreach (AreaClip a in list)
                if (!string.IsNullOrEmpty(a.match) && (room.Zone == a.match || room.Title.StartsWith(a.match))) return a;
            return null;
        }
    }
}
