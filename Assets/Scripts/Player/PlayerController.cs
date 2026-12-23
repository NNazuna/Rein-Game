using System;
using Rein.Level;
using UnityEngine;

namespace Rein.Player
{
    /// <summary>
    /// Controller platformer 2D presisi untuk Rein.
    ///
    /// Basis gerak mengacu pada Celeste (akselerasi lari, coyote time, jump buffer,
    /// variable jump, half-gravity di puncak, wall slide/jump, climb + stamina,
    /// dash 8 arah, super/hyper dash, wall bounce, corner correction), lalu
    /// ditambah mekanik khas Rein: JANGKAR (liontin jangkar pemberian Kakek).
    ///
    /// Jangkar:
    ///   - Belum ada jangkar : tekan Anchor = tanam jangkar (di udara/dinding butuh jatah).
    ///   - Ada jangkar       : Rein ditarik kembali ke jangkar (di tanah, udara, dinding,
    ///                         atau saat dash). Saat tiba, Rein melayang sesaat, boleh
    ///                         melompat seolah berpijak, dash &amp; stamina pulih.
    ///   - Bawah + Anchor di tanah : pindahkan jangkar ke posisi sekarang.
    ///   - Jangkar putus bila terlalu jauh (anchorMaxRange), terlalu lama
    ///     (anchorDuration), atau jalur tarikan terhalang.
    ///   - Jatah jangkar udara terisi ulang saat menyentuh tanah.
    ///
    /// Satuan tuning: PIKSEL dengan skala 16 px = 1 tile = 1 unit Unity.
    /// Fisika kinematik (bukan Rigidbody dinamis). Pivot player berada di KAKI.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(PlayerInputHandler))]
    public class PlayerController : MonoBehaviour
    {
        public enum PlayerState { Normal, Climb, Dash, Recall }

        [Header("Skala & Tabrakan")]
        [Tooltip("Piksel per unit Unity. Rein: 1 tile = 16 px = 1 unit.")]
        [SerializeField] private float pixelsPerUnit = 16f;
        [Tooltip("Layer yang dianggap tanah/dinding padat.")]
        [SerializeField] private LayerMask solidMask = 1;
        [Tooltip("Hitbox berdiri (px). Sprite 16x24, hitbox lebih kecil agar terasa adil.")]
        [SerializeField] private Vector2 normalHitbox = new Vector2(10f, 18f);
        [SerializeField] private Vector2 duckHitbox = new Vector2(10f, 10f);

        [Header("Lari")]
        [SerializeField] private float maxRun = 180f;
        [SerializeField] private float runAccel = 2000f;
        [SerializeField] private float runReduce = 800f;
        [SerializeField] private float airMult = 0.65f;
        [SerializeField] private float duckFriction = 1000f;

        [Header("Gravitasi")]
        [SerializeField] private float gravity = 1800f;
        [SerializeField] private float maxFall = 320f;
        [SerializeField] private float fastMaxFall = 480f;
        [SerializeField] private float fastMaxAccel = 600f;
        [Tooltip("Di bawah kecepatan vertikal ini (puncak lompatan) gravitasi dibagi dua selama tombol jump ditahan.")]
        [SerializeField] private float halfGravThreshold = 80f;

        [Header("Lompat")]
        [SerializeField] private float jumpSpeed = 210f;
        [SerializeField] private float jumpHBoost = 80f;
        [SerializeField] private float varJumpTime = 0.2f;
        [Tooltip("Coyote time: masih boleh lompat sesaat setelah meninggalkan pijakan.")]
        [SerializeField] private float jumpGraceTime = 0.1f;
        [SerializeField] private int upwardCornerCorrection = 8;

        [Header("Dinding")]
        [SerializeField] private float wallJumpCheckDist = 6f;
        [SerializeField] private float wallJumpForceTime = 0.16f;
        [SerializeField] private float wallJumpHSpeed = 260f;
        [SerializeField] private float wallSlideStartMax = 40f;
        [SerializeField] private float wallSlideTime = 1.2f;
        [SerializeField] private float wallSpeedRetentionTime = 0.06f;

        [Header("Dash")]
        [SerializeField] private int maxDashes = 1;
        [SerializeField] private float dashSpeed = 480f;
        [SerializeField] private float endDashSpeed = 320f;
        [SerializeField] private float endDashUpMult = 0.75f;
        [SerializeField] private float dashTime = 0.15f;
        [SerializeField] private float dashCooldown = 0.2f;
        [SerializeField] private float dashRefillCooldown = 0.1f;
        [Tooltip("Freeze frame singkat saat dash dimulai (memberi 'impact' dan waktu untuk membidik).")]
        [SerializeField] private float dashFreezeTime = 0.05f;
        [SerializeField] private float dodgeSlideSpeedMult = 1.2f;
        [SerializeField] private int dashCornerCorrection = 8;

        [Header("Super / Hyper / Wall Bounce")]
        [SerializeField] private float superJumpH = 520f;
        [SerializeField] private float superWallJumpSpeed = 320f;
        [SerializeField] private float superWallJumpVarTime = 0.25f;
        [SerializeField] private float superWallJumpH = 340f;
        [SerializeField] private float duckSuperJumpXMult = 1.25f;
        [SerializeField] private float duckSuperJumpYMult = 0.5f;

        [Header("Memanjat & Stamina")]
        [SerializeField] private float climbMaxStamina = 110f;
        [SerializeField] private float climbUpCost = 100f / 2.2f;
        [SerializeField] private float climbStillCost = 100f / 10f;
        [SerializeField] private float climbJumpCost = 110f / 4f;
        [SerializeField] private float climbTiredThreshold = 20f;
        [SerializeField] private float climbUpSpeed = 90f;
        [SerializeField] private float climbDownSpeed = 160f;
        [SerializeField] private float climbSlipSpeed = 60f;
        [SerializeField] private float climbAccel = 1800f;
        [SerializeField] private float climbGrabYMult = 0.2f;
        [SerializeField] private float climbNoMoveTime = 0.1f;
        [SerializeField] private int climbCheckDist = 4;
        [SerializeField] private int climbUpCheckDist = 4;
        [SerializeField] private float climbJumpBoostTime = 0.2f;
        [SerializeField] private float climbHopX = 200f;
        [SerializeField] private float climbHopY = 240f;
        [SerializeField] private float climbHopForceTime = 0.2f;
        [Tooltip("Kedalaman (px dari atas hitbox) posisi 'tangan' untuk mendeteksi tepi dinding.")]
        [SerializeField] private float slipCheckDepth = 8f;

        [Header("Jangkar (mekanik khas Rein)")]
        [SerializeField] private int maxAnchors = 1;
        [Tooltip("Lama jangkar bertahan (detik). 0 = tidak pernah pudar.")]
        [SerializeField] private float anchorDuration = 5f;
        [Tooltip("Jarak maksimum (px) dari jangkar sebelum putus. 0 = tanpa batas.")]
        [SerializeField] private float anchorMaxRange = 192f;
        [SerializeField] private float recallStartSpeed = 120f;
        [SerializeField] private float recallSpeed = 400f;
        [SerializeField] private float recallAccel = 2400f;
        [SerializeField] private float recallFreezeTime = 0.03f;
        [Tooltip("Setelah tiba di jangkar: melayang tanpa gravitasi dan boleh melompat seolah berpijak.")]
        [SerializeField] private float anchorHangTime = 0.2f;
        [SerializeField] private bool recallRefillsDash = true;
        [SerializeField] private bool recallRestoresStamina = true;
        [Tooltip("Jika sisa jarak lebih kecil dari ini (px) saat terhalang, dianggap sudah tiba.")]
        [SerializeField] private float recallArriveTolerance = 4f;
        [Tooltip("Tarikan yang tersangkut bibir pijakan diangkat/diturunkan hingga sejauh ini (px).")]
        [SerializeField] private int recallCornerCorrection = 10;

        [Header("Kematian & Respawn")]
        [Tooltip("Jeda antara mati dan muncul kembali di titik respawn room.")]
        [SerializeField] private float deathDuration = 0.6f;
        [Tooltip("Mati jika jatuh di bawah ketinggian ini.")]
        [SerializeField] private float respawnBelowY = -30f;

        // --- Event untuk visual / audio / kamera ---
        public event Action Jumped;
        public event Action WallJumped;
        public event Action SuperJumped;
        public event Action DashStarted;
        public event Action<Vector2> Dashed;
        public event Action<float> Landed;
        public event Action DashRefilled;
        public event Action ClimbStarted;
        public event Action Died;
        public event Action Respawned;
        public event Action<Vector2> AnchorPlaced;
        public event Action AnchorRecalled;
        public event Action AnchorArrived;
        public event Action AnchorBroken;

        // --- Status yang bisa dibaca komponen lain ---
        public PlayerState State { get; private set; } = PlayerState.Normal;
        /// <summary>Kecepatan dalam px/detik (sumbu Y ke atas).</summary>
        public Vector2 Speed => speed;
        public int Facing { get; private set; } = 1;
        public int Dashes { get; private set; }
        public int MaxDashes => maxDashes;
        public float Stamina { get; private set; }
        public float MaxStamina => climbMaxStamina;
        public bool IsTired => Stamina < climbTiredThreshold;
        public bool OnGround { get; private set; }
        /// <summary>Daya cengkeram lantai saat ini (1 = normal, &lt; 1 = lantai licin <see cref="Icy"/>).</summary>
        public float GroundTraction { get; private set; } = 1f;
        public bool Ducking { get; private set; }
        public bool IsFrozen => freezeTimer > 0f;
        public bool IsDead { get; private set; }
        public int WallSlideDir { get; private set; }
        public Vector2 DashDir => dashDir;
        public float PixelsPerUnit => pixelsPerUnit;
        /// <summary>Ukuran hitbox saat ini dalam unit Unity.</summary>
        public Vector2 HitboxSize => (Ducking ? duckHitbox : normalHitbox) / pixelsPerUnit;
        public Vector2 NormalHitboxSize => normalHitbox / pixelsPerUnit;
        /// <summary>Titik tengah badan player (unit dunia).</summary>
        public Vector2 BodyCenter => (Vector2)transform.position + new Vector2(0f, HitboxSize.y * 0.5f);

        /// <summary>
        /// Pengali gerak untuk adegan panik yang dimainkan: lari &amp; lompat melemah,
        /// supaya pemain ikut merasakan tubuh yang "berat" saat cemas. 1 = normal.
        /// </summary>
        public float MoveMultiplier { get; set; } = 1f;
        /// <summary>Dash dan jangkar tidak bisa dipakai (mis. saat panik).</summary>
        public bool AbilitiesLocked { get; set; }
        /// <summary>Hanya jangkar/pasak yang dikunci (mis. pasak hilang di Bab 4); dash tetap bisa.</summary>
        public bool AnchorLocked { get; set; }
        /// <summary>Dash belum dipelajari (dibuka lewat momen cerita di jembatan runtuh, lihat DashIntro).</summary>
        public bool DashLocked { get; set; }

        /// <summary>Assist Mode: dash selalu terisi.</summary>
        public bool InfiniteDashes { get; set; }
        /// <summary>Assist Mode: stamina memanjat tidak berkurang.</summary>
        public bool InfiniteStamina { get; set; }
        /// <summary>Assist Mode: duri tidak melukai, jatuh ke jurang tidak dihitung mati.</summary>
        public bool Invincible { get; set; }

        public bool HasAnchor { get; private set; }
        public int AnchorCharges { get; private set; }
        public int MaxAnchors => maxAnchors;
        /// <summary>Posisi kaki saat jangkar ditanam.</summary>
        public Vector2 AnchorPosition => anchorPos;
        public Vector2 AnchorCenter => anchorPos + new Vector2(0f, NormalHitboxSize.y * 0.5f);
        /// <summary>1 = baru ditanam, 0 = akan pudar.</summary>
        public float AnchorTimeLeft01 => anchorDuration > 0f ? Mathf.Clamp01(anchorTimer / anchorDuration) : 1f;
        public float AnchorSecondsLeft => anchorDuration > 0f ? anchorTimer : float.PositiveInfinity;
        /// <summary>0 = dekat, 1 = di batas jangkauan (tali menegang).</summary>
        public float AnchorStrain01 =>
            anchorMaxRange > 0f ? Mathf.Clamp01(Vector2.Distance(pos, anchorPos) * pixelsPerUnit / anchorMaxRange) : 0f;

        // Box2D menambah "contact offset" (default 0.01) ke setiap shape saat query,
        // jadi skin harus lebih besar dari total offset dua shape agar sekadar
        // menyentuh dinding tidak terbaca sebagai tumpang-tindih.
        private const float Skin = 0.03f;

        private Rigidbody2D body;
        private BoxCollider2D box;
        private PlayerInputHandler input;
        private ContactFilter2D solidFilter;
        private ContactFilter2D triggerFilter;
        private readonly Collider2D[] overlapResults = new Collider2D[8];
        private readonly Collider2D[] contactResults = new Collider2D[16];
        private float deathTimer;
        private readonly RaycastHit2D[] castResults = new RaycastHit2D[8];

        private Vector2 pos;
        private Vector2 speed;
        private Vector2 spawnPoint;
        private int moveX;
        private int moveY;

        private float maxFallCurrent;
        private float varJumpTimer;
        private float varJumpSpeed;
        private float jumpGraceTimer;
        private bool autoJump;
        private int forceMoveX;
        private float forceMoveXTimer;
        private float wallSlideTimer;
        private float wallSpeedRetentionTimer;
        private float wallSpeedRetained;
        private float wallBoostTimer;
        private int wallBoostDir;
        private int hopWaitX;
        private float hopWaitXSpeed;

        private float freezeTimer;
        private float dashCooldownTimer;
        private float dashRefillCooldownTimer;
        private float dashTimer;
        private bool dashLaunched;
        private Vector2 dashDir;
        private Vector2 beforeDashSpeed;

        private float climbNoMoveTimer;
        private int lastClimbMove;

        private Vector2 anchorPos;
        private bool anchorWasDucking;
        private float anchorTimer;
        private float anchorHangTimer;
        private float recallCurrentSpeed;
        private Vector2 recallLastPos;
        private float recallExpectedStep;

        private float Px(float pixels) => pixels / pixelsPerUnit;

        /// <summary>Jarak probe "bersebelahan" (1 px, tapi tidak lebih kecil dari batas presisi query).</summary>
        private float OnePx => Mathf.Max(Px(1f), 0.06f);

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            box = GetComponent<BoxCollider2D>();
            input = GetComponent<PlayerInputHandler>();

            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;

            solidFilter = new ContactFilter2D { useTriggers = false };
            solidFilter.SetLayerMask(solidMask);
            triggerFilter = new ContactFilter2D { useTriggers = true };

            pos = body.position;
            spawnPoint = pos;
            Dashes = maxDashes;
            AnchorCharges = maxAnchors;
            Stamina = climbMaxStamina;
            maxFallCurrent = maxFall;
            wallSlideTimer = wallSlideTime;
            SetDucking(false);
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;

            if (IsDead)
            {
                deathTimer -= dt;
                if (deathTimer <= 0f) Respawn();
                return;
            }

            if (freezeTimer > 0f)
            {
                freezeTimer -= dt;
                return;
            }

            UpdateTimersAndChecks(dt);

            PlayerState next = State switch
            {
                PlayerState.Climb => ClimbUpdate(dt),
                PlayerState.Dash => DashUpdate(dt),
                PlayerState.Recall => RecallUpdate(dt),
                _ => NormalUpdate(dt),
            };
            if (next != State) SetState(next);

            MoveHorizontal(Px(speed.x * dt));
            MoveVertical(Px(speed.y * dt));

            CheckContacts();
            if (!IsDead && pos.y < respawnBelowY) Die();

            if (!IsDead) body.MovePosition(pos);
            input.Tick(dt);
        }

        /// <summary>Beri tahu trigger (duri, fragmen, room, dst.) yang sedang disentuh hitbox.</summary>
        private void CheckContacts()
        {
            int count = Physics2D.OverlapBox(Center(pos), HitboxSize - Vector2.one * (Skin * 2f), 0f,
                triggerFilter, contactResults);
            for (int i = 0; i < count; i++)
            {
                Collider2D c = contactResults[i];
                if (c == box || !c.isTrigger) continue;
                if (c.TryGetComponent(out IPlayerContact contact)) contact.OnPlayerContact(this);
                if (IsDead) return;
            }
        }

        #region Update umum

        private void UpdateTimersAndChecks(float dt)
        {
            OnGround = speed.y <= 0f && CollideAt(pos + Vector2.down * OnePx);
            GroundTraction = OnGround ? TractionAt(pos + Vector2.down * OnePx) : 1f;

            if (varJumpTimer > 0f) varJumpTimer -= dt;
            if (dashCooldownTimer > 0f) dashCooldownTimer -= dt;
            if (dashRefillCooldownTimer > 0f) dashRefillCooldownTimer -= dt;
            else if (OnGround) RefillDash();

            // Assist Mode
            if (InfiniteDashes && State != PlayerState.Dash) Dashes = maxDashes;
            if (InfiniteStamina) Stamina = climbMaxStamina;

            if (OnGround) jumpGraceTimer = jumpGraceTime;
            else if (jumpGraceTimer > 0f) jumpGraceTimer -= dt;

            if (OnGround && State != PlayerState.Climb)
            {
                autoJump = false;
                Stamina = climbMaxStamina;
                wallSlideTimer = wallSlideTime;
            }

            UpdateAnchor(dt);

            if (WallSlideDir != 0)
            {
                wallSlideTimer = Mathf.Max(wallSlideTimer - dt, 0f);
                WallSlideDir = 0;
            }

            if (forceMoveXTimer > 0f)
            {
                forceMoveXTimer -= dt;
                moveX = forceMoveX;
            }
            else
            {
                moveX = input.MoveX;
            }
            moveY = input.MoveY;

            if (moveX != 0 && State != PlayerState.Climb && State != PlayerState.Recall) Facing = moveX;

            // Wall boost: climb jump tanpa input arah lalu menekan menjauhi dinding
            // -> stamina dikembalikan dan berubah menjadi wall jump.
            if (wallBoostTimer > 0f)
            {
                wallBoostTimer -= dt;
                if (moveX == wallBoostDir)
                {
                    speed.x = wallJumpHSpeed * moveX;
                    Stamina += climbJumpCost;
                    wallBoostTimer = 0f;
                }
            }

            // Wall speed retention: kecepatan horizontal dipulihkan jika dinding
            // yang ditabrak sesaat lalu sudah terlewati (mis. lewat corner correction).
            if (wallSpeedRetentionTimer > 0f)
            {
                if (Sign(speed.x) == -Sign(wallSpeedRetained))
                    wallSpeedRetentionTimer = 0f;
                else if (!CollideAt(pos + Vector2.right * Sign(wallSpeedRetained) * OnePx))
                {
                    speed.x = wallSpeedRetained;
                    wallSpeedRetentionTimer = 0f;
                }
                else
                    wallSpeedRetentionTimer -= dt;
            }

            // Climb hop: tunggu sampai lepas dari tepi dinding, baru dorong ke depan.
            if (hopWaitX != 0)
            {
                if (Sign(speed.x) == -hopWaitX || speed.y < 0f)
                    hopWaitX = 0;
                else if (!CollideAt(pos + Vector2.right * hopWaitX * OnePx))
                {
                    speed.x = hopWaitXSpeed;
                    hopWaitX = 0;
                }
            }
        }

        private void SetState(PlayerState next)
        {
            State = next;
            switch (next)
            {
                case PlayerState.Climb: ClimbBegin(); break;
                case PlayerState.Dash: DashBegin(); break;
                case PlayerState.Recall: RecallBegin(); break;
            }
        }

        #endregion

        #region State: Normal

        private PlayerState NormalUpdate(float dt)
        {
            // Mulai memanjat
            if (input.GrabHeld && !IsTired && !Ducking)
            {
                if (speed.y <= 0f && Sign(speed.x) != -Facing)
                {
                    if (ClimbCheck(Facing))
                    {
                        SetDucking(false);
                        return PlayerState.Climb;
                    }

                    // Sedikit "naik" untuk meraih tepi dinding yang hampir terlewat.
                    if (moveY > -1)
                    {
                        for (int i = 1; i <= climbUpCheckDist; i++)
                        {
                            if (!CollideAt(pos + Vector2.up * Px(i)) && ClimbCheck(Facing, Px(i)))
                            {
                                pos.y += Px(i);
                                SetDucking(false);
                                return PlayerState.Climb;
                            }
                        }
                    }
                }
            }

            if (HandleAnchorInput(allowRecall: true)) return PlayerState.Recall;
            if (CanDash) return PlayerState.Dash;

            // Jongkok
            if (Ducking)
            {
                if (OnGround && moveY != -1 && CanUnDuck) SetDucking(false);
            }
            else if (OnGround && moveY == -1 && speed.y <= 0f)
            {
                SetDucking(true);
            }

            // Lari
            if (Ducking && OnGround)
            {
                speed.x = Approach(speed.x, 0f, duckFriction * GroundTraction * dt);
            }
            else
            {
                float mult = OnGround ? GroundTraction : airMult;
                float run = maxRun * MoveMultiplier;
                if (Mathf.Abs(speed.x) > run && Sign(speed.x) == moveX)
                    speed.x = Approach(speed.x, run * moveX, runReduce * mult * dt); // momentum dipertahankan
                else
                    speed.x = Approach(speed.x, run * moveX, runAccel * mult * MoveMultiplier * dt);
            }

            // Kecepatan jatuh maksimum (tahan bawah = fast fall)
            if (moveY == -1 && speed.y <= -maxFall)
                maxFallCurrent = Approach(maxFallCurrent, fastMaxFall, fastMaxAccel * dt);
            else
                maxFallCurrent = Approach(maxFallCurrent, maxFall, fastMaxAccel * dt);

            // Gravitasi + wall slide (tidak berlaku saat "tenang" setelah tiba di jangkar)
            if (!OnGround && anchorHangTimer <= 0f)
            {
                float max = maxFallCurrent;

                if ((moveX == Facing || (moveX == 0 && input.GrabHeld)) && moveY != -1)
                {
                    if (speed.y <= 0f && wallSlideTimer > 0f && CanUnDuck &&
                        CollideClimbableAt(pos + Vector2.right * Facing * OnePx))
                    {
                        SetDucking(false);
                        WallSlideDir = Facing;
                    }

                    if (WallSlideDir != 0)
                        max = Mathf.Lerp(maxFall, wallSlideStartMax, wallSlideTimer / wallSlideTime);
                }

                float gravMult = Mathf.Abs(speed.y) < halfGravThreshold && (input.JumpHeld || autoJump) ? 0.5f : 1f;
                speed.y = Approach(speed.y, -max, gravity * gravMult * dt);
            }

            // Variable jump height: lompatan berhenti naik saat tombol dilepas
            if (varJumpTimer > 0f)
            {
                if (autoJump || input.JumpHeld)
                    speed.y = Mathf.Max(speed.y, varJumpSpeed);
                else
                    varJumpTimer = 0f;
            }

            // Lompat (memakai input buffer)
            if (input.JumpBuffered)
            {
                if (jumpGraceTimer > 0f)
                {
                    Jump();
                }
                else if (CanUnDuck)
                {
                    if (WallJumpCheck(1))
                    {
                        if (Facing == 1 && input.GrabHeld && Stamina > 0f) ClimbJump();
                        else WallJump(-1);
                    }
                    else if (WallJumpCheck(-1))
                    {
                        if (Facing == -1 && input.GrabHeld && Stamina > 0f) ClimbJump();
                        else WallJump(1);
                    }
                }
            }

            return PlayerState.Normal;
        }

        #endregion

        #region State: Climb

        private void ClimbBegin()
        {
            autoJump = false;
            speed.x = 0f;
            speed.y *= climbGrabYMult;
            wallSlideTimer = wallSlideTime;
            climbNoMoveTimer = climbNoMoveTime;
            wallBoostTimer = 0f;
            lastClimbMove = 0;

            // Tempelkan badan ke dinding.
            MoveXRaw(Facing * Px(climbCheckDist), out _);
            ClimbStarted?.Invoke();
        }

        private PlayerState ClimbUpdate(float dt)
        {
            climbNoMoveTimer -= dt;
            if (OnGround) Stamina = climbMaxStamina;

            if (input.JumpBuffered && (!Ducking || CanUnDuck))
            {
                if (moveX == -Facing) WallJump(-Facing);
                else ClimbJump();
                return PlayerState.Normal;
            }

            if (HandleAnchorInput(allowRecall: true)) return PlayerState.Recall;
            if (CanDash) return PlayerState.Dash;

            if (!input.GrabHeld) return PlayerState.Normal;

            // Dinding habis -> lepas (dan hop ke atas tepi jika sedang naik).
            if (!CollideClimbableAt(pos + Vector2.right * Facing * OnePx))
            {
                if (speed.y > 0f) ClimbHop();
                return PlayerState.Normal;
            }

            float target = 0f;
            bool trySlip = false;
            if (climbNoMoveTimer <= 0f)
            {
                if (moveY == 1)
                {
                    target = climbUpSpeed;
                    if (CollideAt(pos + Vector2.up * OnePx))
                    {
                        if (speed.y > 0f) speed.y = 0f;
                        target = 0f;
                        trySlip = true;
                    }
                    else if (SlipCheck())
                    {
                        ClimbHop();
                        return PlayerState.Normal;
                    }
                }
                else if (moveY == -1)
                {
                    target = -climbDownSpeed;
                    if (OnGround)
                    {
                        if (speed.y < 0f) speed.y = 0f;
                        target = 0f;
                    }
                }
                else
                {
                    trySlip = true;
                }
            }
            else
            {
                trySlip = true;
            }

            lastClimbMove = Sign(target);

            // Tangan sudah di atas tepi dinding tanpa input -> merosot turun.
            if (trySlip && SlipCheck()) target = -climbSlipSpeed;

            speed.y = Approach(speed.y, target, climbAccel * dt);

            // Jangan merosot melewati ujung bawah dinding.
            if (moveY != -1 && speed.y < 0f && !CollideClimbableAt(pos + new Vector2(Facing * OnePx, -OnePx)))
                speed.y = 0f;

            if (climbNoMoveTimer <= 0f)
            {
                if (lastClimbMove == 1) Stamina -= climbUpCost * dt;
                else if (lastClimbMove == 0) Stamina -= climbStillCost * dt;
            }

            speed.x = 0f;

            if (Stamina <= 0f) return PlayerState.Normal;
            return PlayerState.Climb;
        }

        private void ClimbHop()
        {
            if (hopWaitX == 0)
            {
                hopWaitX = Facing;
                hopWaitXSpeed = Facing * climbHopX;
            }
            speed.y = Mathf.Max(speed.y, climbHopY);
            forceMoveX = 0;
            forceMoveXTimer = climbHopForceTime;
        }

        #endregion

        #region State: Dash

        private bool CanDash => input.DashBuffered && dashCooldownTimer <= 0f && Dashes > 0 && !AbilitiesLocked && !DashLocked;

        private void DashBegin()
        {
            input.ConsumeDash();
            Dashes = Mathf.Max(0, Dashes - 1);
            freezeTimer = dashFreezeTime;
            dashCooldownTimer = dashCooldown;
            dashRefillCooldownTimer = dashRefillCooldown;
            wallSlideTimer = wallSlideTime;
            anchorHangTimer = 0f;
            beforeDashSpeed = speed;
            speed = Vector2.zero;
            dashDir = Vector2.zero;
            dashLaunched = false;
            if (!OnGround && Ducking && CanUnDuck) SetDucking(false);
            DashStarted?.Invoke();
        }

        /// <summary>Arah dash dibaca SETELAH freeze frame, seperti Celeste.</summary>
        private void LaunchDash()
        {
            Vector2Int aim = input.Aim;
            Vector2 dir = aim == Vector2Int.zero ? new Vector2(Facing, 0f) : ((Vector2)aim).normalized;

            Vector2 newSpeed = dir * dashSpeed;
            if (Sign(beforeDashSpeed.x) == Sign(newSpeed.x) && Mathf.Abs(beforeDashSpeed.x) > Mathf.Abs(newSpeed.x))
                newSpeed.x = beforeDashSpeed.x;

            speed = newSpeed;
            dashDir = dir;
            if (dir.x != 0f) Facing = Sign(dir.x);

            // Dash diagonal-bawah di tanah -> berubah jadi slide (bahan hyper dash).
            if (OnGround && dir.x != 0f && dir.y < 0f && speed.y < 0f)
                ConvertToDashSlide();

            dashTimer = dashTime;
            dashLaunched = true;
            Dashed?.Invoke(dashDir);
        }

        private PlayerState DashUpdate(float dt)
        {
            if (!dashLaunched) LaunchDash();

            // Jangkar boleh ditanam di tengah dash, dan tarikan boleh membatalkan dash.
            if (HandleAnchorInput(allowRecall: true)) return PlayerState.Recall;

            if (input.JumpBuffered && CanUnDuck)
            {
                // Super dash (dash horizontal + jump di tanah). Jika jongkok -> hyper dash.
                if (Mathf.Abs(dashDir.y) < 0.01f && jumpGraceTimer > 0f)
                {
                    SuperJump();
                    return PlayerState.Normal;
                }

                bool upDash = Mathf.Abs(dashDir.x) < 0.01f && dashDir.y > 0.99f;
                if (WallJumpCheck(1))
                {
                    if (upDash) SuperWallJump(-1); else WallJump(-1);
                    return PlayerState.Normal;
                }
                if (WallJumpCheck(-1))
                {
                    if (upDash) SuperWallJump(1); else WallJump(1);
                    return PlayerState.Normal;
                }
            }

            dashTimer -= dt;
            if (dashTimer <= 0f)
            {
                DashEnd();
                return PlayerState.Normal;
            }
            return PlayerState.Dash;
        }

        private void DashEnd()
        {
            if (dashDir.y >= 0f) speed = dashDir * endDashSpeed;
            if (speed.y > 0f) speed.y *= endDashUpMult;
            autoJump = true;
        }

        private void ConvertToDashSlide()
        {
            dashDir = new Vector2(Sign(dashDir.x), 0f);
            speed.y = 0f;
            speed.x *= dodgeSlideSpeedMult;
            SetDucking(true);
        }

        private void RefillDash()
        {
            if (Dashes >= maxDashes) return;
            Dashes = maxDashes;
            DashRefilled?.Invoke();
        }

        #endregion

        #region Jangkar & State: Recall

        private void UpdateAnchor(float dt)
        {
            if (anchorHangTimer > 0f) anchorHangTimer -= dt;

            if (HasAnchor)
            {
                if (anchorDuration > 0f)
                {
                    anchorTimer -= dt;
                    if (anchorTimer <= 0f) BreakAnchor();
                }

                if (HasAnchor && anchorMaxRange > 0f &&
                    Vector2.Distance(pos, anchorPos) * pixelsPerUnit > anchorMaxRange)
                    BreakAnchor();
            }

            if (OnGround && State != PlayerState.Recall)
                AnchorCharges = maxAnchors;
        }

        /// <returns>true jika player harus masuk state Recall.</returns>
        private bool HandleAnchorInput(bool allowRecall)
        {
            if (!input.AnchorBuffered) return false;
            if (AbilitiesLocked || AnchorLocked)
            {
                input.ConsumeAnchor();
                return false;
            }

            // Jangkar aktif -> tarik kembali (di tanah, udara, dinding, atau saat dash).
            // Pengecualian: Bawah + Anchor di tanah = pindahkan jangkar ke sini
            // ("jongkok menyentuh tanah"), atau sudah berdiri tepat di jangkar.
            bool replantHere = OnGround && (input.MoveY < 0 ||
                Vector2.Distance(pos, anchorPos) * pixelsPerUnit < recallArriveTolerance);
            if (HasAnchor && !replantHere)
            {
                if (!allowRecall) return false;
                input.ConsumeAnchor();
                return true;
            }

            // Di tanah: tanam (gratis). Di udara: butuh jatah, terisi ulang saat menyentuh tanah.
            if (OnGround || AnchorCharges > 0)
            {
                input.ConsumeAnchor();
                if (!OnGround) AnchorCharges--;
                HasAnchor = true;
                anchorPos = pos;
                // Hanya perlu tiba sambil jongkok jika badan tegak tidak muat di titik ini.
                anchorWasDucking = Ducking && CollideAt(pos, normalHitbox / pixelsPerUnit);
                anchorTimer = anchorDuration;
                AnchorPlaced?.Invoke(anchorPos);
            }
            return false;
        }

        private void BreakAnchor()
        {
            if (!HasAnchor) return;
            HasAnchor = false;
            AnchorBroken?.Invoke();
        }

        private void RecallBegin()
        {
            // Jangkar "dipakai" saat tarikan dimulai; tujuannya tetap anchorPos.
            HasAnchor = false;
            freezeTimer = recallFreezeTime;
            speed = Vector2.zero;
            varJumpTimer = 0f;
            autoJump = false;
            forceMoveXTimer = 0f;
            hopWaitX = 0;
            wallBoostTimer = 0f;
            if (anchorWasDucking) SetDucking(true);
            else if (Ducking && CanUnDuck) SetDucking(false);
            recallCurrentSpeed = recallStartSpeed;
            recallLastPos = pos;
            recallExpectedStep = 0f;
            AnchorRecalled?.Invoke();
        }

        private PlayerState RecallUpdate(float dt)
        {
            Vector2 delta = anchorPos - pos;
            float distPx = delta.magnitude * pixelsPerUnit;

            // Terhalang: langkah sebelumnya hampir tidak bergerak. Kalau masih bisa bergeser
            // menyusuri dinding (mis. tersangkut sudut tebing), tarikan diteruskan.
            float movedPx = (pos - recallLastPos).magnitude * pixelsPerUnit;
            bool blocked = recallExpectedStep > 0f && movedPx < recallExpectedStep * 0.5f;
            if (distPx < 0.5f || (blocked && distPx <= recallArriveTolerance))
            {
                ArriveAtAnchor();
                return PlayerState.Normal;
            }
            if (blocked)
            {
                speed = Vector2.zero;
                AnchorBroken?.Invoke();
                return PlayerState.Normal;
            }

            // Tarikan bisa dibatalkan dengan dash.
            if (CanDash) return PlayerState.Dash;

            recallCurrentSpeed = Approach(recallCurrentSpeed, recallSpeed, recallAccel * dt);
            float speedPx = Mathf.Min(recallCurrentSpeed, distPx / dt);
            speed = delta.normalized * speedPx;

            recallLastPos = pos;
            recallExpectedStep = speedPx * dt;
            return PlayerState.Recall;
        }

        private void ArriveAtAnchor()
        {
            speed = Vector2.zero;
            anchorHangTimer = anchorHangTime;
            jumpGraceTimer = anchorHangTime;  // boleh lompat seolah berpijak
            wallSlideTimer = wallSlideTime;
            if (recallRefillsDash) RefillDash();
            if (recallRestoresStamina) Stamina = climbMaxStamina;
            AnchorArrived?.Invoke();
        }

        #endregion

        #region Aksi lompat

        private void ResetJumpState()
        {
            input.ConsumeJump();
            jumpGraceTimer = 0f;
            autoJump = false;
            wallSlideTimer = wallSlideTime;
            wallBoostTimer = 0f;
            anchorHangTimer = 0f;
        }

        private void Jump()
        {
            ResetJumpState();
            varJumpTimer = varJumpTime;
            speed.x += jumpHBoost * moveX * MoveMultiplier;
            speed.y = jumpSpeed * Mathf.Lerp(0.7f, 1f, MoveMultiplier);
            varJumpSpeed = speed.y;
            Jumped?.Invoke();
        }

        private void ClimbJump()
        {
            if (!OnGround) Stamina -= climbJumpCost;
            Jump();
            if (moveX == 0)
            {
                wallBoostDir = -Facing;
                wallBoostTimer = climbJumpBoostTime;
            }
        }

        private void WallJump(int dir)
        {
            SetDucking(false);
            ResetJumpState();
            varJumpTimer = varJumpTime;
            if (moveX != 0)
            {
                forceMoveX = dir;
                forceMoveXTimer = wallJumpForceTime;
            }
            speed.x = wallJumpHSpeed * dir;
            speed.y = jumpSpeed;
            varJumpSpeed = speed.y;
            WallJumped?.Invoke();
        }

        private void SuperWallJump(int dir)
        {
            SetDucking(false);
            ResetJumpState();
            varJumpTimer = superWallJumpVarTime;
            speed.x = superWallJumpH * dir;
            speed.y = superWallJumpSpeed;
            varJumpSpeed = speed.y;
            SuperJumped?.Invoke();
        }

        private void SuperJump()
        {
            ResetJumpState();
            varJumpTimer = varJumpTime;
            speed.x = superJumpH * Facing;
            speed.y = jumpSpeed;
            if (Ducking)
            {
                SetDucking(false);
                speed.x *= duckSuperJumpXMult;
                speed.y *= duckSuperJumpYMult;
            }
            varJumpSpeed = speed.y;
            SuperJumped?.Invoke();
        }

        #endregion

        #region Gerak & tabrakan

        private void MoveHorizontal(float amount)
        {
            if (!MoveXRaw(amount, out float moved)) return;

            float remaining = amount - moved;
            if (TryDashCornerCorrection(Sign(amount)) || TryRecallCornerCorrection(Sign(amount)))
            {
                MoveXRaw(remaining, out _);
                return;
            }
            OnCollideH();
        }

        private void MoveVertical(float amount)
        {
            if (!MoveYRaw(amount, out float moved)) return;

            float remaining = amount - moved;
            if (amount > 0f && TryUpwardCornerCorrection())
            {
                MoveYRaw(remaining, out _);
                return;
            }
            OnCollideV(amount);
        }

        private bool TryDashCornerCorrection(int dir)
        {
            if (State != PlayerState.Dash) return false;

            // Dash menyusur tanah ke celah rendah -> otomatis jongkok.
            if (OnGround && !Ducking && !CollideAt(pos + Vector2.right * dir * OnePx, duckHitbox / pixelsPerUnit))
            {
                SetDucking(true);
                return true;
            }

            if (Mathf.Abs(speed.y) < 0.01f && speed.x != 0f)
            {
                for (int i = 1; i <= dashCornerCorrection; i++)
                {
                    for (int j = -1; j <= 1; j += 2)
                    {
                        Vector2 offset = new Vector2(dir * OnePx, j * Px(i));
                        if (!CollideAt(pos + offset))
                        {
                            pos.y += offset.y;
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        /// <summary>Tarikan jangkar tersangkut bibir pijakan -> geser sedikit ke arah jangkar agar lolos.</summary>
        private bool TryRecallCornerCorrection(int dir)
        {
            if (State != PlayerState.Recall) return false;

            int vdir = anchorPos.y >= pos.y ? 1 : -1;
            for (int i = 1; i <= recallCornerCorrection; i++)
            {
                Vector2 offset = new Vector2(dir * OnePx, vdir * Px(i));
                if (!CollideAt(pos + offset))
                {
                    pos.y += offset.y;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Kepala menyentuh sudut langit-langit -> geser sedikit agar lolos.</summary>
        private bool TryUpwardCornerCorrection()
        {
            if (State == PlayerState.Climb) return false;

            int amount = State == PlayerState.Dash ? dashCornerCorrection : upwardCornerCorrection;
            for (int pass = 0; pass < 2; pass++)
            {
                int dir = pass == 0 ? -1 : 1;
                if (dir == -1 && speed.x > 0.01f) continue;
                if (dir == 1 && speed.x < -0.01f) continue;

                for (int i = 1; i <= amount; i++)
                {
                    Vector2 offset = new Vector2(dir * Px(i), OnePx);
                    if (!CollideAt(pos + offset))
                    {
                        pos.x += offset.x;
                        return true;
                    }
                }
            }
            return false;
        }

        private void OnCollideH()
        {
            if (wallSpeedRetentionTimer <= 0f)
            {
                wallSpeedRetained = speed.x;
                wallSpeedRetentionTimer = wallSpeedRetentionTime;
            }
            speed.x = 0f;
        }

        private void OnCollideV(float amount)
        {
            if (amount < 0f)
            {
                if (State == PlayerState.Dash && dashDir.x != 0f && dashDir.y < 0f)
                {
                    // Dash diagonal-bawah menyentuh tanah -> slide.
                    ConvertToDashSlide();
                    return;
                }

                if (State != PlayerState.Climb && State != PlayerState.Recall) Landed?.Invoke(-speed.y);
            }
            else
            {
                varJumpTimer = 0f;
            }
            speed.y = 0f;
        }

        /// <returns>true jika menabrak sesuatu.</returns>
        private bool MoveXRaw(float amount, out float moved) => MoveRaw(Vector2.right, amount, out moved, ref pos.x);

        private bool MoveYRaw(float amount, out float moved) => MoveRaw(Vector2.up, amount, out moved, ref pos.y);

        private bool MoveRaw(Vector2 axis, float amount, out float moved, ref float component)
        {
            moved = 0f;
            if (Mathf.Abs(amount) < 1e-6f) return false;

            float dir = Mathf.Sign(amount);
            float distance = Mathf.Abs(amount);
            Vector2 size = HitboxSize - Vector2.one * (Skin * 2f);
            int count = Physics2D.BoxCast(Center(pos), size, 0f, axis * dir, solidFilter, castResults, distance + Skin);

            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (castResults[i].collider == box) continue;
                nearest = Mathf.Min(nearest, castResults[i].distance);
            }

            if (nearest == float.MaxValue)
            {
                moved = amount;
                component += amount;
                return false;
            }

            moved = dir * Mathf.Clamp(nearest - Skin, 0f, distance);
            component += moved;
            return true;
        }

        private Vector2 Center(Vector2 feet) => feet + new Vector2(0f, HitboxSize.y * 0.5f);

        private bool CollideAt(Vector2 feet) => CollideAt(feet, HitboxSize);

        private bool CollideAt(Vector2 feet, Vector2 size)
        {
            Vector2 center = feet + new Vector2(0f, size.y * 0.5f);
            int count = Physics2D.OverlapBox(center, size - Vector2.one * (Skin * 2f), 0f, solidFilter, overlapResults);
            for (int i = 0; i < count; i++)
                if (overlapResults[i] != box) return true;
            return false;
        }

        /// <summary>Daya cengkeram lantai di bawah kaki: 1 normal, lebih kecil di lantai licin (<see cref="Icy"/>).</summary>
        private float TractionAt(Vector2 feet)
        {
            Vector2 center = feet + new Vector2(0f, HitboxSize.y * 0.5f);
            int count = Physics2D.OverlapBox(center, HitboxSize - Vector2.one * (Skin * 2f), 0f, solidFilter, overlapResults);
            float traction = 1f;
            for (int i = 0; i < count; i++)
                if (overlapResults[i] != box && overlapResults[i].TryGetComponent(out Icy icy)) traction = Mathf.Min(traction, icy.traction);
            return traction;
        }

        /// <summary>Seperti CollideAt, tetapi mengabaikan permukaan licin (<see cref="NonClimbable"/>).</summary>
        private bool CollideClimbableAt(Vector2 feet)
        {
            Vector2 size = HitboxSize;
            Vector2 center = feet + new Vector2(0f, size.y * 0.5f);
            int count = Physics2D.OverlapBox(center, size - Vector2.one * (Skin * 2f), 0f, solidFilter, overlapResults);
            for (int i = 0; i < count; i++)
                if (overlapResults[i] != box && !overlapResults[i].TryGetComponent(out NonClimbable _)) return true;
            return false;
        }

        private bool PointClimbable(Vector2 point)
        {
            int count = Physics2D.OverlapBox(point, Vector2.one * Skin, 0f, solidFilter, overlapResults);
            for (int i = 0; i < count; i++)
                if (overlapResults[i] != box && !overlapResults[i].TryGetComponent(out NonClimbable _)) return true;
            return false;
        }

        private bool OverlapsColliderAt(Collider2D target, Vector2 feet)
        {
            int count = Physics2D.OverlapBox(Center(feet), HitboxSize - Vector2.one * (Skin * 2f), 0f, solidFilter, overlapResults);
            for (int i = 0; i < count; i++)
                if (overlapResults[i] == target) return true;
            return false;
        }

        private bool CanUnDuck => !Ducking || !CollideAt(pos, normalHitbox / pixelsPerUnit);

        private bool ClimbCheck(int dir, float yAdd = 0f) =>
            CollideClimbableAt(pos + new Vector2(dir * Px(climbCheckDist), yAdd));

        private bool WallJumpCheck(int dir) =>
            CollideClimbableAt(pos + Vector2.right * dir * Px(wallJumpCheckDist));

        /// <summary>True jika "tangan" sudah berada di atas tepi dinding.</summary>
        private bool SlipCheck()
        {
            Vector2 size = HitboxSize;
            float edgeX = pos.x + Facing * (size.x * 0.5f + OnePx);
            float top = pos.y + size.y;
            return !PointClimbable(new Vector2(edgeX, top - Px(slipCheckDepth))) &&
                   !PointClimbable(new Vector2(edgeX, top - OnePx));
        }

        private void SetDucking(bool value)
        {
            Ducking = value;
            Vector2 size = HitboxSize;
            box.size = size;
            box.offset = new Vector2(0f, size.y * 0.5f);
        }

        #endregion

        #region Utilitas publik

        /// <summary>Pindahkan player secara instan (respawn, checkpoint, transisi room).</summary>
        public void Teleport(Vector2 feetPosition)
        {
            IsDead = false;
            pos = feetPosition;
            body.position = pos;
            transform.position = pos;
            speed = Vector2.zero;
            freezeTimer = 0f;
            forceMoveXTimer = 0f;
            varJumpTimer = 0f;
            anchorHangTimer = 0f;
            hopWaitX = 0;
            State = PlayerState.Normal;
            SetDucking(false);
            Dashes = maxDashes;
            Stamina = climbMaxStamina;
            BreakAnchor();
            AnchorCharges = maxAnchors;
        }

        public void SetSpawnPoint(Vector2 feetPosition) => spawnPoint = feetPosition;

        /// <summary>Hentikan laju horizontal (dipakai saat adegan mulai, supaya Rein tidak meluncur di lantai licin).</summary>
        public void HaltHorizontal()
        {
            if (State == PlayerState.Normal) speed.x = 0f;
        }

        /// <summary>Ubah jumlah dash maksimum (mis. dash kedua setelah berdamai dengan Gema) dan isi ulang.</summary>
        public void SetMaxDashes(int count)
        {
            maxDashes = Mathf.Max(1, count);
            Dashes = maxDashes;
        }

        /// <param name="force">Abaikan <see cref="Invincible"/> (mis. "Ulangi dari titik cek").</param>
        public void Die(bool force = false)
        {
            if (IsDead) return;
            if (Invincible && !force)
            {
                // Duri tidak melukai; jatuh ke jurang langsung kembali ke titik cek tanpa dihitung mati.
                if (pos.y < respawnBelowY)
                {
                    Teleport(spawnPoint);
                    Respawned?.Invoke();
                }
                return;
            }
            IsDead = true;
            deathTimer = deathDuration;
            speed = Vector2.zero;
            State = PlayerState.Normal;
            BreakAnchor();
            Died?.Invoke();
        }

        public void Respawn()
        {
            IsDead = false;
            Teleport(spawnPoint);
            Respawned?.Invoke();
        }

        /// <summary>True jika player sedang berdiri di atas, atau memanjat, collider ini.</summary>
        public bool IsTouching(Collider2D target)
        {
            if (IsDead || target == null || !target.enabled) return false;
            if (OnGround && OverlapsColliderAt(target, pos + Vector2.down * OnePx)) return true;
            if (State == PlayerState.Climb && OverlapsColliderAt(target, pos + Vector2.right * Facing * OnePx)) return true;
            return false;
        }

        /// <summary>Hitbox player saat ini dalam koordinat dunia.</summary>
        public Rect HitboxRect
        {
            get
            {
                Vector2 size = HitboxSize;
                return new Rect(pos.x - size.x * 0.5f, pos.y, size.x, size.y);
            }
        }

        private static int Sign(float v) => v > 0f ? 1 : v < 0f ? -1 : 0;

        private static float Approach(float value, float target, float maxDelta) =>
            value < target ? Mathf.Min(value + maxDelta, target) : Mathf.Max(value - maxDelta, target);

        #endregion

        private void OnValidate()
        {
            pixelsPerUnit = Mathf.Max(1f, pixelsPerUnit);
        }

        private void OnDrawGizmos()
        {
            float ppu = Mathf.Max(1f, pixelsPerUnit);
            Vector2 feet = Application.isPlaying ? pos : (Vector2)transform.position;
            Vector2 size = Application.isPlaying ? HitboxSize : normalHitbox / ppu;
            Gizmos.color = State == PlayerState.Dash ? Color.cyan : Color.green;
            Gizmos.DrawWireCube(feet + new Vector2(0f, size.y * 0.5f), size);

            if (anchorMaxRange > 0f)
            {
                Vector2 rangeCenter = Application.isPlaying && HasAnchor ? anchorPos : feet;
                Gizmos.color = new Color(0.4f, 0.9f, 0.8f, 0.25f);
                Gizmos.DrawWireSphere(rangeCenter, anchorMaxRange / ppu);
            }
        }
    }
}
