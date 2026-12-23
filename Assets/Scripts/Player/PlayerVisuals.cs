using System.Collections.Generic;
using UnityEngine;

namespace Rein.Player
{
    /// <summary>
    /// Umpan balik visual ala Celeste: squash &amp; stretch, warna rambut sesuai
    /// jumlah dash, kilatan putih saat dash terisi ulang, afterimage saat dash,
    /// dan kedip merah saat stamina hampir habis.
    ///
    /// Pasang pada child "Visual" yang posisinya tepat di kaki player, sehingga
    /// squash/stretch tetap menapak di tanah.
    /// </summary>
    public class PlayerVisuals : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [Tooltip("Sprite badan. Dipakai juga untuk afterimage.")]
        [SerializeField] private SpriteRenderer body;
        [Tooltip("Bagian yang berubah warna sesuai jumlah dash (rambut). Jika kosong, badan yang diwarnai.")]
        [SerializeField] private SpriteRenderer hair;

        [Header("Warna rambut Rein (hangat = siap dash, pudar = dash terpakai)")]
        [SerializeField] private Color normalHairColor = new Color32(0xE0, 0xA4, 0x58, 0xFF);
        /// <summary>Warna rambut saat satu dash siap (dipakai kartu Cara Bermain supaya warnanya selalu sama).</summary>
        public Color NormalHairColor => normalHairColor;
        [SerializeField] private Color usedHairColor = new Color32(0x6C, 0x7A, 0x99, 0xFF);
        [SerializeField] private Color twoDashesHairColor = new Color32(0xF2, 0x7F, 0xB0, 0xFF);
        [SerializeField] private Color flashColor = Color.white;
        [SerializeField] private Color tiredColor = new Color(1f, 0.25f, 0.25f);

        [Header("Squash & Stretch")]
        [SerializeField] private float scaleReturnSpeed = 1.75f;
        [SerializeField] private Vector2 jumpScale = new Vector2(0.6f, 1.4f);
        [SerializeField] private Vector2 landScale = new Vector2(1.4f, 0.6f);

        [Header("Afterimage")]
        [SerializeField] private float afterimageInterval = 0.05f;
        [SerializeField] private float afterimageLifetime = 0.3f;
        [SerializeField] private Color afterimageColor = new Color(0.42f, 0.48f, 0.6f, 0.6f);

        private Vector2 scale = Vector2.one;
        private float flashTimer;
        private float afterimageTimer;
        private Color bodyBaseColor;

        private readonly List<Afterimage> afterimages = new List<Afterimage>();

        /// <summary>Warna afterimage dash (mis. diganti warna Gema saat dash kedua).</summary>
        public Color AfterimageColor
        {
            get => afterimageColor;
            set => afterimageColor = value;
        }

        private class Afterimage
        {
            public SpriteRenderer renderer;
            public float timer;
        }

        private void Reset()
        {
            player = GetComponentInParent<PlayerController>();
            body = GetComponentInChildren<SpriteRenderer>();
        }

        private void Awake()
        {
            if (player == null) player = GetComponentInParent<PlayerController>();
            if (body != null) bodyBaseColor = body.color;
        }

        private void OnEnable()
        {
            player.Jumped += OnJump;
            player.WallJumped += OnJump;
            player.SuperJumped += OnSuperJump;
            player.Dashed += OnDash;
            player.Landed += OnLand;
            player.DashRefilled += OnRefill;
            player.Respawned += OnRespawn;
            player.AnchorRecalled += OnRecall;
            player.AnchorArrived += OnAnchorArrived;
            player.Died += OnDied;
        }

        private void OnDisable()
        {
            player.Jumped -= OnJump;
            player.WallJumped -= OnJump;
            player.SuperJumped -= OnSuperJump;
            player.Dashed -= OnDash;
            player.Landed -= OnLand;
            player.DashRefilled -= OnRefill;
            player.Respawned -= OnRespawn;
            player.AnchorRecalled -= OnRecall;
            player.AnchorArrived -= OnAnchorArrived;
            player.Died -= OnDied;
        }

        private void OnJump() => scale = jumpScale;

        private void OnSuperJump() => scale = new Vector2(1.5f, 0.6f);

        private void OnLand(float fallSpeed)
        {
            // Semakin cepat jatuh (maks. ~30 tile/detik), semakin pipih saat mendarat.
            float t = Mathf.InverseLerp(0f, 30f * player.PixelsPerUnit, fallSpeed);
            scale = Vector2.Lerp(Vector2.one, landScale, t);
        }

        private void OnDash(Vector2 dir)
        {
            if (Mathf.Abs(dir.y) < 0.01f) scale = new Vector2(1.5f, 0.5f);
            else if (Mathf.Abs(dir.x) < 0.01f) scale = new Vector2(0.5f, 1.5f);
            else scale = new Vector2(1.2f, 0.8f);
            afterimageTimer = 0f;
        }

        private void OnRefill() => flashTimer = 0.1f;

        private void OnRespawn()
        {
            SetVisible(true);
            scale = new Vector2(0.6f, 1.4f);
        }

        private void OnDied()
        {
            // Pecah menjadi beberapa bayangan sebelum menghilang.
            if (body != null)
                for (int i = 0; i < 3; i++) SpawnAfterimage();
            SetVisible(false);
        }

        private void SetVisible(bool visible)
        {
            if (body != null) body.enabled = visible;
            if (hair != null) hair.enabled = visible;
        }

        private void OnRecall() => scale = new Vector2(0.7f, 1.3f);

        // Tiba di jangkar = "napas lega": sedikit mengembang lalu tenang.
        private void OnAnchorArrived()
        {
            scale = new Vector2(1.25f, 0.8f);
            flashTimer = 0.08f;
        }

        /// <summary>Skala tampilan (mis. 0.8 untuk Rein kecil di prolog). Tidak mengubah hitbox.</summary>
        public float SizeScale { get; set; } = 1f;

        /// <summary>Warna rambut Rein saat ini (tanpa kilatan), dipakai potret dialog agar warnanya selalu sama.</summary>
        public static Color? CurrentHairColor { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetHair() => CurrentHairColor = null;

        private void Update()
        {
            float dt = Time.deltaTime;

            // Squash & stretch kembali ke normal. Saat freeze frame, skala ditahan.
            // Saat cerita/dialog menghentikan waktu, Rein langsung berdiri tegak: kalau tidak, pipih pendaratan
            // (pemicu cerita menyala saat mendarat) atau jongkok ikut membeku dan Rein tampak jongkok sepanjang dialog.
            bool storyPaused = Rein.Core.GameFlow.StoryPaused;
            if (storyPaused) scale = Vector2.one;
            else if (!player.IsFrozen)
            {
                scale.x = Mathf.MoveTowards(scale.x, 1f, scaleReturnSpeed * dt);
                scale.y = Mathf.MoveTowards(scale.y, 1f, scaleReturnSpeed * dt);
            }

            float duckRatio = storyPaused ? 1f : player.HitboxSize.y / player.NormalHitboxSize.y;
            transform.localScale = new Vector3(scale.x * player.Facing, scale.y * duckRatio, 1f) * SizeScale;

            UpdateColor(dt);
            UpdateAfterimages(dt);
        }

        private void UpdateColor(float dt)
        {
            Color color;
            if (flashTimer > 0f)
            {
                flashTimer -= dt;
                color = flashColor;
            }
            else if (player.Dashes >= 2) color = twoDashesHairColor;
            else if (player.Dashes == 1) color = normalHairColor;
            else color = usedHairColor;
            if (flashTimer <= 0f) CurrentHairColor = color;

            SpriteRenderer target = hair != null ? hair : body;
            if (target != null) target.color = color;

            // Kedip merah saat memanjat dengan stamina menipis.
            if (body != null && hair != null)
            {
                bool tiredFlash = player.State == PlayerController.PlayerState.Climb && player.IsTired &&
                                  Mathf.Repeat(Time.time, 0.2f) < 0.1f;
                body.color = tiredFlash ? tiredColor : bodyBaseColor;
            }
        }

        private void UpdateAfterimages(float dt)
        {
            if (player.State == PlayerController.PlayerState.Dash && !player.IsFrozen && body != null)
            {
                afterimageTimer -= dt;
                if (afterimageTimer <= 0f)
                {
                    SpawnAfterimage();
                    afterimageTimer = afterimageInterval;
                }
            }

            for (int i = afterimages.Count - 1; i >= 0; i--)
            {
                Afterimage a = afterimages[i];
                if (!a.renderer.gameObject.activeSelf) continue;
                a.timer -= dt;
                Color c = afterimageColor;
                c.a *= Mathf.Clamp01(a.timer / afterimageLifetime);
                a.renderer.color = c;
                if (a.timer <= 0f) a.renderer.gameObject.SetActive(false);
            }
        }

        private void SpawnAfterimage()
        {
            Afterimage a = afterimages.Find(x => !x.renderer.gameObject.activeSelf);
            if (a == null)
            {
                var go = new GameObject("Afterimage");
                var sr = go.AddComponent<SpriteRenderer>();
                a = new Afterimage { renderer = sr };
                afterimages.Add(a);
            }

            Transform t = a.renderer.transform;
            t.SetPositionAndRotation(body.transform.position, body.transform.rotation);
            t.localScale = body.transform.lossyScale;
            a.renderer.sprite = body.sprite;
            a.renderer.sortingLayerID = body.sortingLayerID;
            a.renderer.sortingOrder = body.sortingOrder - 1;
            a.renderer.color = afterimageColor;
            a.timer = afterimageLifetime;
            a.renderer.gameObject.SetActive(true);
        }

        private void OnDestroy()
        {
            foreach (Afterimage a in afterimages)
                if (a.renderer != null) Destroy(a.renderer.gameObject);
        }
    }
}
