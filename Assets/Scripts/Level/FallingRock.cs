using Rein.Core;
using Rein.Player;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Batu Longsor: batu yang tersembunyi di retakan langit-langit dan runtuh begitu Rein lewat di bawahnya.
    /// Sebelum jatuh, debu berguguran dari langit-langit dan bayangan muncul di tanah (tanda bahaya), sehingga
    /// batu tidak tampak melayang dan pemain sempat membaca bahaya. Tertimpa = mati. Pecah saat menyentuh tanah,
    /// lalu siap runtuh lagi setelah <see cref="respawnTime"/>.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class FallingRock : MonoBehaviour, IPlayerContact
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private Transform visual;
        [Tooltip("Lebar daerah pemicu di kiri-kanan batu (petak).")]
        [SerializeField] private float triggerReach = 1f;
        [SerializeField] private float shakeTime = 0.45f;
        [SerializeField] private float gravity = 60f;
        [SerializeField] private float maxFall = 22f;
        [SerializeField] private float respawnTime = 2.5f;

        private enum Phase { Hanging, Shaking, Falling, Gone }
        private Phase phase;
        private float timer, vy, groundY, ceilY, dustTimer;
        private SpriteRenderer bayangan;
        private Vector3 home;
        private BoxCollider2D col;
        private SpriteRenderer[] renderers;

        private void Awake()
        {
            col = GetComponent<BoxCollider2D>();
            col.isTrigger = true;
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            renderers = GetComponentsInChildren<SpriteRenderer>();
            home = transform.position;
            groundY = float.NaN; // dihitung saat langkah fisika pertama (collider petak sudah siap)
            ceilY = float.NaN;
            bayangan = BayanganJatuh.Buat(null, col.size.x * transform.lossyScale.x + 0.4f);
            SetVisible(false);
        }

        private void OnDestroy()
        {
            if (bayangan != null) Destroy(bayangan.gameObject);
        }

        /// <summary>Tinggi permukaan bawah langit-langit di atas batu; batu muncul dari sana.</summary>
        private float FindCeiling()
        {
            var hits = Physics2D.RaycastAll((Vector2)home, Vector2.up, 30f);
            foreach (var h in hits)
                if (!h.collider.isTrigger && h.collider.GetComponentInParent<FallingRock>() == null) return h.point.y;
            return home.y + 1f;
        }

        /// <summary>Tinggi permukaan padat pertama di bawah batu (ditentukan sekali di awal).</summary>
        private float FindGround()
        {
            float half = col.size.y * 0.5f * transform.lossyScale.y;
            var hits = Physics2D.RaycastAll((Vector2)home + Vector2.down * (half + 0.05f), Vector2.down, 60f);
            foreach (var h in hits)
                if (!h.collider.isTrigger && h.collider.GetComponentInParent<FallingRock>() == null) return h.point.y + half;
            return home.y - 60f;
        }

        public void ResetCycle()
        {
            phase = Phase.Hanging; vy = 0f;
            transform.position = home;
            SetVisible(false);
            if (bayangan != null) bayangan.gameObject.SetActive(false);
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (float.IsNaN(groundY)) groundY = FindGround();
            if (float.IsNaN(ceilY)) ceilY = FindCeiling();
            switch (phase)
            {
                case Phase.Hanging:
                    // Batu tidak jatuh selama adegan, dialog, atau menu: pemain sedang tidak memegang kendali.
                    if (player != null && !player.IsDead && !Rein.Story.CutscenePlayer.Playing && !Rein.Story.StoryUI.IsOpen && !GameFlow.MenuOpen)
                    {
                        Vector2 p = player.BodyCenter;
                        float halfW = col.size.x * 0.5f * transform.lossyScale.x + triggerReach;
                        if (Mathf.Abs(p.x - home.x) <= halfW && p.y < home.y && p.y > groundY - 1f)
                        {
                            phase = Phase.Shaking;
                            timer = Mathf.Max(shakeTime, 0.65f);
                            dustTimer = 0f;
                            GameAudio.Play("crumble", 0.6f, 0.8f);
                        }
                    }
                    break;
                case Phase.Shaking:
                    timer -= dt;
                    dustTimer -= dt;
                    if (dustTimer <= 0f)
                    {
                        dustTimer = 0.12f;
                        GameFx.Burst(new Vector2(home.x + Random.Range(-0.4f, 0.4f), ceilY - 0.1f), GameFx.Dust, 3, 0.6f, 0.8f, 0.12f, 10f, -90f, 40f);
                    }
                    float t = 1f - Mathf.Clamp01(timer / Mathf.Max(shakeTime, 0.65f));
                    BayanganJatuh.Atur(bayangan, new Vector2(home.x, groundY - col.size.y * 0.5f * transform.lossyScale.y), col.size.x * transform.lossyScale.x + 0.4f, t * 0.6f);
                    if (timer <= 0f)
                    {
                        phase = Phase.Falling; vy = 0f;
                        // Batu muncul dari retakan langit-langit, bukan dari udara kosong.
                        float half = col.size.y * 0.5f * transform.lossyScale.y;
                        transform.position = new Vector3(home.x, Mathf.Max(home.y, ceilY - half), home.z);
                        SetVisible(true);
                    }
                    break;
                case Phase.Falling:
                    vy = Mathf.Min(maxFall, vy + gravity * dt);
                    Vector3 pos = transform.position;
                    pos.y -= vy * dt;
                    float sisa = Mathf.InverseLerp(Mathf.Max(home.y, ceilY), groundY, pos.y);
                    BayanganJatuh.Atur(bayangan, new Vector2(home.x, groundY - col.size.y * 0.5f * transform.lossyScale.y), col.size.x * transform.lossyScale.x + 0.4f, Mathf.Lerp(0.6f, 1f, sisa));
                    if (pos.y <= groundY)
                    {
                        pos.y = groundY;
                        transform.position = pos;
                        Shatter();
                        break;
                    }
                    transform.position = pos;
                    break;
                case Phase.Gone:
                    timer -= dt;
                    if (timer <= 0f) ResetCycle();
                    break;
            }
        }

        private void Shatter()
        {
            phase = Phase.Gone;
            timer = respawnTime;
            SetVisible(false);
            if (bayangan != null) bayangan.gameObject.SetActive(false);
            GameAudio.Play("crack", 0.7f);
            GameFx.Burst(transform.position, new Color(0.55f, 0.5f, 0.6f), 10, 4f, 0.5f, 0.2f, 14f);
        }

        private void SetVisible(bool on)
        {
            col.enabled = on;
            foreach (var r in renderers) r.enabled = on;
        }

        public void OnPlayerContact(PlayerController p)
        {
            // Hanya berbahaya saat jatuh (batu yang menggantung tidak bisa disentuh dari bawah tanpa memicunya dulu).
            if (phase == Phase.Falling && !Rein.Story.CutscenePlayer.Playing && !Rein.Story.StoryUI.IsOpen) p.Die();
        }

        private void Update()
        {
            if (visual == null) return;
            visual.localPosition = phase == Phase.Shaking
                ? new Vector3(Random.Range(-1, 2), Random.Range(-1, 2), 0f) / 16f
                : Vector3.zero;
        }

        private void OnDrawGizmos()
        {
            var b = GetComponent<BoxCollider2D>();
            if (b == null) return;
            Gizmos.color = new Color(1f, 0.6f, 0.3f, 0.6f);
            Vector3 c = Application.isPlaying ? home : transform.position;
            Gizmos.DrawLine(c, c + Vector3.down * 6f);
        }
    }
}
