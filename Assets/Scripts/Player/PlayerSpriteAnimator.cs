using UnityEngine;

namespace Rein.Player
{
    /// <summary>
    /// Animasi frame Rein (badan &amp; rambut, frame sama urutannya). Hanya mengganti sprite; warna rambut,
    /// squash &amp; stretch, dan arah hadap tetap diatur <see cref="PlayerVisuals"/>.
    /// Animasi: diam, lari, dash, memanjat. Di udara (lompat/jatuh) dan jongkok memakai sprite diam.
    /// Pasang pada objek "Visual" milik Player dan isi daftar frame di Inspector.
    /// </summary>
    public class PlayerSpriteAnimator : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private SpriteRenderer hair;

        [Header("Diam")]
        [SerializeField] private Sprite[] idleBody;
        [SerializeField] private Sprite[] idleHair;
        [SerializeField] private float idleFps = 5f;

        [Header("Lari")]
        [SerializeField] private Sprite[] runBody;
        [SerializeField] private Sprite[] runHair;
        [SerializeField] private float runFps = 12f;
        [Tooltip("Kecepatan (px/detik) di bawah ini dianggap diam.")]
        [SerializeField] private float runThreshold = 12f;

        [Header("Dash")]
        [SerializeField] private Sprite[] dashBody;
        [SerializeField] private Sprite[] dashHair;
        [Tooltip("4 frame dalam ±0,15 detik dash.")]
        [SerializeField] private float dashFps = 26f;

        [Header("Memanjat (frame hanya maju saat naik/turun)")]
        [SerializeField] private Sprite[] climbBody;
        [SerializeField] private Sprite[] climbHair;
        [SerializeField] private float climbFps = 10f;

        [Header("Di udara / lainnya")]
        [SerializeField] private Sprite stillBody;
        [SerializeField] private Sprite stillHair;

        private Sprite[] currentBody;

        // Dibaca layar Cara Bermain untuk memperagakan gerakan Rein dengan frame yang sama persis.
        public Sprite[] IdleBody => idleBody; public Sprite[] IdleHair => idleHair;
        public Sprite[] RunBody => runBody; public Sprite[] RunHair => runHair;
        public Sprite[] DashBody => dashBody; public Sprite[] DashHair => dashHair;
        public Sprite[] ClimbBody => climbBody; public Sprite[] ClimbHair => climbHair;
        public Sprite StillBody => stillBody; public Sprite StillHair => stillHair;
        public Color HairColor => hair != null ? hair.color : Color.white;

        // Pose adegan (duduk, gemetar, menunduk) yang menimpa animasi biasa selama Rein diam di tanah.
        private static Sprite[] poseBody, poseHair;
        private static float poseFps;

        /// <summary>Pasang pose adegan. Frame berulang pada <paramref name="fps"/>. Panggil <see cref="ClearPose"/> untuk melepas.</summary>
        public static void SetPose(Sprite[] bodyFrames, Sprite[] hairFrames, float fps = 4f)
        {
            poseBody = bodyFrames; poseHair = hairFrames; poseFps = fps;
        }

        public static void ClearPose() { poseBody = null; poseHair = null; }

        public static bool PoseActive => Has(poseBody);
        private float frameTime;
        private int frame;

        private void Reset()
        {
            player = GetComponentInParent<PlayerController>();
        }

        private void Awake()
        {
            if (player == null) player = GetComponentInParent<PlayerController>();
        }

        private void LateUpdate()
        {
            if (player == null || body == null) return;

            bool dashing = player.State == PlayerController.PlayerState.Dash && Has(dashBody);
            bool climbing = player.State == PlayerController.PlayerState.Climb && Has(climbBody);
            bool running = player.State == PlayerController.PlayerState.Normal && player.OnGround &&
                           Mathf.Abs(player.Speed.x) > runThreshold && Has(runBody);
            bool idle = !running && player.State == PlayerController.PlayerState.Normal && player.OnGround && Has(idleBody);

            bool posing = Has(poseBody) && !dashing && !climbing && !running && player.OnGround;
            Sprite[] wantBody = posing ? poseBody : dashing ? dashBody : climbing ? climbBody : running ? runBody : idle ? idleBody : null;
            Sprite[] wantHair = posing ? poseHair : dashing ? dashHair : climbing ? climbHair : running ? runHair : idle ? idleHair : null;
            if (wantBody != currentBody)
            {
                currentBody = wantBody;
                frame = 0;
                frameTime = 0f;
            }

            if (wantBody == null)
            {
                Set(stillBody, stillHair);
                return;
            }

            // Lari: kecepatan animasi ikut kecepatan gerak (berjalan pelan di cutscene = langkah pelan).
            float fps = dashing ? dashFps
                : climbing ? (Mathf.Abs(player.Speed.y) > 1f ? climbFps : 0f)
                : running ? runFps * Mathf.Clamp(Mathf.Abs(player.Speed.x) / 180f, 0.5f, 1.2f)
                : posing ? poseFps
                : idleFps;
            if (!player.IsFrozen) frameTime += Time.deltaTime * fps;
            while (frameTime >= 1f)
            {
                frameTime -= 1f;
                // Dash diputar sekali lalu berhenti di frame terakhir; yang lain berulang.
                frame = dashing ? Mathf.Min(frame + 1, wantBody.Length - 1) : (frame + 1) % wantBody.Length;
            }
            Set(wantBody[frame], Has(wantHair) ? wantHair[frame % wantHair.Length] : stillHair);
        }

        private void Set(Sprite b, Sprite h)
        {
            if (b != null) body.sprite = b;
            if (hair != null && h != null) hair.sprite = h;
        }

        private static bool Has(Sprite[] s) => s != null && s.Length > 0;
    }
}
