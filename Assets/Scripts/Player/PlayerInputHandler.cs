using UnityEngine;
using UnityEngine.InputSystem;

namespace Rein.Player
{
    /// <summary>
    /// Membaca input (keyboard + gamepad) dan menyediakan input buffer ala Celeste.
    /// Tombol default (ditampilkan di semua petunjuk) meniru Celeste: panah + Z / X / C / V.
    ///   Gerak : Panah  (alternatif: WASD)        | Left Stick / D-Pad
    ///   Jump  : C      (alternatif: Space, J)    | Gamepad South (A)
    ///   Dash  : X      (alternatif: K, Shift)    | Gamepad West (X) / East (B)
    ///   Grab  : Z      (alternatif: L, Ctrl)     | Shoulder / Trigger
    ///   Anchor: V      (alternatif: E)           | Gamepad North (Y)
    /// </summary>
    public class PlayerInputHandler : MonoBehaviour
    {
        [Tooltip("Lama (detik) penekanan tombol jump/dash tetap 'diingat' sebelum bisa dieksekusi.")]
        [SerializeField] private float bufferTime = 0.08f;
        [SerializeField, Range(0f, 1f)] private float stickDeadzone = 0.3f;

        private InputAction moveAction;
        private InputAction jumpAction;
        private InputAction dashAction;
        private InputAction grabAction;
        private InputAction anchorAction;

        private float jumpBufferTimer;
        private float dashBufferTimer;
        private float anchorBufferTimer;

        /// <summary>Arah horizontal digital: -1, 0, 1.</summary>
        public int MoveX { get; private set; }
        /// <summary>Arah vertikal digital: -1 (bawah), 0, 1 (atas).</summary>
        public int MoveY { get; private set; }
        /// <summary>Arah bidik 8 arah (untuk dash).</summary>
        public Vector2Int Aim => new Vector2Int(MoveX, MoveY);

        public bool JumpHeld => VirtualMode ? virtualJumpHeld : jumpAction.IsPressed();
        public bool GrabHeld => VirtualMode ? virtualGrabHeld : grabAction.IsPressed();

        /// <summary>
        /// Jika aktif, input dibaca dari <see cref="SetVirtual"/> / Press*() alih-alih perangkat.
        /// Dipakai untuk bot playtest otomatis, dan nanti bisa untuk replay/demo.
        /// </summary>
        public bool VirtualMode { get; set; }
        private Vector2Int virtualMove;
        private bool virtualJumpHeld;
        private bool virtualGrabHeld;
        public bool JumpBuffered => jumpBufferTimer > 0f;
        public bool DashBuffered => dashBufferTimer > 0f;
        public bool AnchorBuffered => anchorBufferTimer > 0f;

        private void Awake()
        {
            BuatAksi();
            Rein.Core.TombolPilihan.Berubah += BangunUlang;
        }

        /// <summary>
        /// Membuat aksi input. Tanpa ubahan, tombol bawaan beserta alternatifnya dipakai; bila pemain mengatur
        /// tombol sendiri (menu "Atur tombol"), setiap aksi memakai tepat satu tombol pilihannya.
        /// </summary>
        private void BuatAksi()
        {
            bool pilihan = Rein.Core.TombolPilihan.AdaUbahan;
            string J(Rein.Core.TombolPilihan.Aksi a) => Rein.Core.TombolPilihan.Jalur(Rein.Core.TombolPilihan.Get(a));

            moveAction = new InputAction("Move", InputActionType.Value);
            if (pilihan)
            {
                moveAction.AddCompositeBinding("2DVector")
                    .With("Up", J(Rein.Core.TombolPilihan.Aksi.Atas)).With("Down", J(Rein.Core.TombolPilihan.Aksi.Bawah))
                    .With("Left", J(Rein.Core.TombolPilihan.Aksi.Kiri)).With("Right", J(Rein.Core.TombolPilihan.Aksi.Kanan));
            }
            else
            {
                moveAction.AddCompositeBinding("2DVector")
                    .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                    .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
                moveAction.AddCompositeBinding("2DVector")
                    .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                    .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            }
            moveAction.AddBinding("<Gamepad>/leftStick");
            moveAction.AddBinding("<Gamepad>/dpad");

            jumpAction = new InputAction("Jump", InputActionType.Button);
            if (pilihan) jumpAction.AddBinding(J(Rein.Core.TombolPilihan.Aksi.Lompat));
            else { jumpAction.AddBinding("<Keyboard>/space"); jumpAction.AddBinding("<Keyboard>/c"); jumpAction.AddBinding("<Keyboard>/j"); }
            jumpAction.AddBinding("<Gamepad>/buttonSouth");

            dashAction = new InputAction("Dash", InputActionType.Button);
            if (pilihan) dashAction.AddBinding(J(Rein.Core.TombolPilihan.Aksi.Dash));
            else { dashAction.AddBinding("<Keyboard>/x"); dashAction.AddBinding("<Keyboard>/k"); dashAction.AddBinding("<Keyboard>/leftShift"); }
            dashAction.AddBinding("<Gamepad>/buttonWest");
            dashAction.AddBinding("<Gamepad>/buttonEast");

            grabAction = new InputAction("Grab", InputActionType.Button);
            if (pilihan) grabAction.AddBinding(J(Rein.Core.TombolPilihan.Aksi.Pegangan));
            else { grabAction.AddBinding("<Keyboard>/z"); grabAction.AddBinding("<Keyboard>/l"); grabAction.AddBinding("<Keyboard>/leftCtrl"); }
            grabAction.AddBinding("<Gamepad>/leftShoulder");
            grabAction.AddBinding("<Gamepad>/rightShoulder");
            grabAction.AddBinding("<Gamepad>/leftTrigger");
            grabAction.AddBinding("<Gamepad>/rightTrigger");

            anchorAction = new InputAction("Anchor", InputActionType.Button);
            if (pilihan) anchorAction.AddBinding(J(Rein.Core.TombolPilihan.Aksi.Pasak));
            else { anchorAction.AddBinding("<Keyboard>/v"); anchorAction.AddBinding("<Keyboard>/e"); }
            anchorAction.AddBinding("<Gamepad>/buttonNorth");
        }

        private void BangunUlang()
        {
            bool aktif = isActiveAndEnabled;
            foreach (var a in new[] { moveAction, jumpAction, dashAction, grabAction, anchorAction }) { a.Disable(); a.Dispose(); }
            BuatAksi();
            if (aktif) foreach (var a in new[] { moveAction, jumpAction, dashAction, grabAction, anchorAction }) a.Enable();
            ClearBuffers();
        }

        private void OnEnable()
        {
            moveAction.Enable();
            jumpAction.Enable();
            dashAction.Enable();
            grabAction.Enable();
            anchorAction.Enable();
        }

        private void OnDisable()
        {
            moveAction.Disable();
            jumpAction.Disable();
            dashAction.Disable();
            grabAction.Disable();
            anchorAction.Disable();
        }

        private void OnDestroy()
        {
            Rein.Core.TombolPilihan.Berubah -= BangunUlang;
            moveAction.Dispose();
            jumpAction.Dispose();
            dashAction.Dispose();
            grabAction.Dispose();
            anchorAction.Dispose();
        }

        private void Update()
        {
            if (VirtualMode)
            {
                MoveX = virtualMove.x;
                MoveY = virtualMove.y;
                return;
            }

            Vector2 move = moveAction.ReadValue<Vector2>();
            MoveX = Mathf.Abs(move.x) > stickDeadzone ? (int)Mathf.Sign(move.x) : 0;
            MoveY = Mathf.Abs(move.y) > stickDeadzone ? (int)Mathf.Sign(move.y) : 0;

            // Saat dialog/jeda, tombol dipakai UI dan tidak boleh "tersimpan" sebagai aksi.
            if (Time.timeScale <= 0f || Time.frameCount <= BlockedUntilFrame)
            {
                ClearBuffers();
                return;
            }

            // Ditangkap di Update agar penekanan singkat tidak hilang di antara FixedUpdate.
            if (jumpAction.WasPressedThisFrame()) jumpBufferTimer = bufferTime;
            if (dashAction.WasPressedThisFrame()) dashBufferTimer = bufferTime;
            if (anchorAction.WasPressedThisFrame()) anchorBufferTimer = bufferTime;
        }

        /// <summary>Dipanggil controller tiap langkah simulasi.</summary>
        public void Tick(float dt)
        {
            if (jumpBufferTimer > 0f) jumpBufferTimer -= dt;
            if (dashBufferTimer > 0f) dashBufferTimer -= dt;
            if (anchorBufferTimer > 0f) anchorBufferTimer -= dt;
        }

        public void ConsumeJump() => jumpBufferTimer = 0f;
        public void ConsumeDash() => dashBufferTimer = 0f;
        public void ConsumeAnchor() => anchorBufferTimer = 0f;

        /// <summary>Input aksi diabaikan sampai frame ini (dipakai saat UI cerita ditutup).</summary>
        public static int BlockedUntilFrame { get; set; } = -1;

        public void ClearBuffers()
        {
            jumpBufferTimer = 0f;
            dashBufferTimer = 0f;
            anchorBufferTimer = 0f;
        }

        // --- Input virtual ---
        public void SetVirtual(Vector2Int move, bool jumpHeld, bool grabHeld)
        {
            virtualMove = new Vector2Int(Mathf.Clamp(move.x, -1, 1), Mathf.Clamp(move.y, -1, 1));
            virtualJumpHeld = jumpHeld;
            virtualGrabHeld = grabHeld;
        }

        public void PressJump() => jumpBufferTimer = bufferTime;
        public void PressDash() => dashBufferTimer = bufferTime;
        public void PressAnchor() => anchorBufferTimer = bufferTime;
    }
}
