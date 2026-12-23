using System;
using System.Collections.Generic;
using Rein.Core;
using Rein.Player;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Bintang (★). Saat disentuh, bintang mengikuti Rein dan baru "aman"
    /// ketika Rein menyentuh tanah. Jika Rein mati sebelum itu, bintang kembali ke
    /// tempat semula (seperti stroberi di Celeste), sehingga puzzle tidak bisa
    /// dilewati dengan cara "ambil lalu mati".
    ///
    /// Bintang yang sudah didapat di sesi sebelumnya tampil transparan (bayangan).
    /// Bisa dipakai sebagai sumber sinyal <see cref="Door"/>.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class MemoryFragment : MonoBehaviour, IPlayerContact, ISwitchSource
    {
        private enum Phase { Idle, Following, Secured }

        [SerializeField] private PlayerController player;
        [SerializeField] private SpriteRenderer render;
        [SerializeField, TextArea] private string memoryText = "";
        [SerializeField] private float followSmooth = 0.12f;
        [SerializeField] private float bobAmount = 0.15f;
        [SerializeField, Range(0f, 1f)] private float ghostAlpha = 0.3f;

        private Phase phase;
        private Vector3 home;
        private Vector3 velocity;
        private Collider2D col;
        private float sparkleTimer;

        private static readonly List<MemoryFragment> live = new();

        /// <summary>Jumlah bintang aman di scene yang sedang dimuat (termasuk yang dipulihkan dari simpanan).</summary>
        public static int SecuredCount
        {
            get
            {
                int n = 0;
                foreach (MemoryFragment f in live) if (f.IsActive) n++;
                return n;
            }
        }
        public static string LastMemory { get; private set; } = "";
        public static float LastMemoryTime { get; private set; } = -999f;

        /// <summary>Dipanggil saat sebuah bintang diamankan (bukan saat dipulihkan dari simpanan).</summary>
        public static event Action<MemoryFragment> Collected;

        public bool IsActive => phase == Phase.Secured;
        /// <summary>Sedang dibawa Rein, belum aman.</summary>
        public bool IsFollowing => phase == Phase.Following;

        /// <summary>ID tetap untuk simpanan: room + posisi awal.</summary>
        public string Id => $"{(transform.parent != null ? transform.parent.name : "-")}@{Mathf.RoundToInt(home.x * 10)},{Mathf.RoundToInt(home.y * 10)}";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            live.Clear();
            LastMemory = "";
            LastMemoryTime = -999f;
            Collected = null;
        }

        private void Awake()
        {
            col = GetComponent<Collider2D>();
            col.isTrigger = true;
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            home = transform.position;
            sparkleTimer = UnityEngine.Random.value;
        }

        private void OnEnable()
        {
            live.Add(this);
            player.Died += OnPlayerDied;
        }

        private void OnDisable()
        {
            live.Remove(this);
            player.Died -= OnPlayerDied;
        }

        public void OnPlayerContact(PlayerController p)
        {
            if (phase != Phase.Idle) return;
            phase = Phase.Following;
            GameAudio.Play("starTouch");
            GameFx.Burst(transform.position, GameFx.Gold, 6, 3f, 0.35f, 0.15f);
        }

        private void OnPlayerDied()
        {
            if (phase != Phase.Following) return;
            phase = Phase.Idle;
            transform.position = home;
            velocity = Vector3.zero;
        }

        private void Update()
        {
            switch (phase)
            {
                case Phase.Idle:
                    transform.position = home + Vector3.up * (Mathf.Sin(Time.time * 3f) * bobAmount);
                    sparkleTimer -= Time.deltaTime;
                    if (sparkleTimer <= 0f)
                    {
                        sparkleTimer = 0.45f + UnityEngine.Random.value * 0.4f;
                        Vector2 offset = UnityEngine.Random.insideUnitCircle * 0.6f;
                        GameFx.Burst((Vector2)transform.position + offset, GameFx.Gold, 1, 0.6f, 0.6f, 0.12f, 0.5f);
                    }
                    break;

                case Phase.Following:
                    Vector3 target = (Vector3)player.BodyCenter + new Vector3(-player.Facing * 0.8f, 0.9f, 0f);
                    transform.position = Vector3.SmoothDamp(transform.position, target, ref velocity, followSmooth);
                    if (player.OnGround && !player.IsDead) Secure();
                    break;
            }
        }

        private void Secure()
        {
            phase = Phase.Secured;
            col.enabled = false;
            if (render != null) render.enabled = false;
            GameAudio.Play("starGet");
            GameFx.Burst(transform.position, GameFx.Gold, 18, 5f, 0.6f, 0.2f);

            if (!string.IsNullOrEmpty(memoryText))
            {
                LastMemory = memoryText;
                LastMemoryTime = Time.time;
            }
            Collected?.Invoke(this);
        }

        /// <summary>Pulihkan bintang yang sudah didapat di sesi sebelumnya: dihitung, pintu tetap terbuka, tampil sebagai bayangan.</summary>
        public void RestoreCollected()
        {
            if (phase == Phase.Secured) return;
            phase = Phase.Secured;
            col.enabled = false;
            transform.position = home;
            if (render != null)
            {
                Color c = render.color;
                c.a = ghostAlpha;
                render.color = c;
            }
        }
    }
}
