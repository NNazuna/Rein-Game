using System;
using System.Collections;
using System.Collections.Generic;
using Rein.CameraSystem;
using Rein.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rein.Story
{
    /// <summary>
    /// Memutar cutscene: urutan langkah dunia (Rein berjalan sendiri, NPC bergerak, kamera
    /// bergeser, layar bergoyang/menggelap) yang diselingi dialog. Selama cutscene, kendali
    /// pemain dikunci dan bilah sinematik (letterbox) tampil.
    ///
    /// Cutscene yang sudah pernah ditonton boleh dilewati (tahan Esc); dialog terkunci
    /// (materi psikoedukasi) dan materi Buku Catatan tetap diputar.
    /// </summary>
    [RequireComponent(typeof(StoryUI))]
    public class CutscenePlayer : MonoBehaviour
    {
        [SerializeField] private float skipHoldTime = 1f;
        [Tooltip("Perlambatan lari Rein (px/detik²) untuk memperkirakan jarak berhenti saat berjalan otomatis.")]
        [SerializeField] private float walkStopDecel = 2000f;

        public static CutscenePlayer Instance { get; private set; }
        public static bool Playing => Instance != null && Instance.running;

        private StoryUI ui;
        private PlayerController player;
        private PlayerInputHandler input;
        private CameraFollow2D cam;
        private bool running;
        private bool skipping;
        private bool ducking;
        private bool prevVirtual;
        private float skipHold;
        private string currentId;

        public float SkipProgress => skipHoldTime > 0f ? Mathf.Clamp01(skipHold / skipHoldTime) : 0f;
        public bool CanSkip => running && !skipping && StoryProgress.IsSeen("cut:" + currentId);

        private void Awake()
        {
            Instance = this;
            ui = GetComponent<StoryUI>();
            player = FindAnyObjectByType<PlayerController>();
            input = player != null ? player.GetComponent<PlayerInputHandler>() : null;
            cam = FindAnyObjectByType<CameraFollow2D>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Play(string id, Step[] steps, Action onDone = null)
        {
            if (steps == null)
            {
                onDone?.Invoke();
                return;
            }
            StartCoroutine(Run(id, steps, onDone));
        }

        private void Update()
        {
            // Tahan Esc di bagian non-dialog untuk melewati cutscene yang sudah pernah ditonton.
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            bool held = (k != null && k.escapeKey.isPressed) || (g != null && g.startButton.isPressed);
            if (CanSkip && !StoryUI.IsOpen && held)
            {
                skipHold += Time.unscaledDeltaTime;
                if (skipHold >= skipHoldTime) skipping = true;
            }
            else skipHold = 0f;
        }

        private IEnumerator Run(string id, Step[] steps, Action onDone)
        {
            running = true;
            skipping = false;
            ducking = false;
            currentId = id;
            prevVirtual = input != null && input.VirtualMode;
            if (input != null)
            {
                input.VirtualMode = true;
                input.SetVirtual(Vector2Int.zero, false, false);
            }
            ui.Letterbox = true;
            // Bisikan sisa permainan (mis. ejekan Gema saat dikejar) tidak boleh muncul di tengah adegan.
            ui.ClearWhispers();
            // Rein berhenti di tempat adegan dimulai (di lantai licin ia bisa meluncur jauh ke celah).
            if (player != null)
            {
                player.HaltHorizontal();
                startPos = player.transform.position;
            }

            int i = 0;
            while (i < steps.Length)
            {
                yield return WaitAlive();
                if (steps[i].IsUi)
                {
                    int start = i;
                    var batch = new List<Step>();
                    while (i < steps.Length && steps[i].IsUi) batch.Add(steps[i++]);
                    if (skipping) batch = Essential(batch);
                    if (batch.Count == 0) continue;

                    bool done = false;
                    ui.PlayBeat($"{id}#{start}", batch, () => done = true);
                    while (!done) yield return null;
                    continue;
                }
                yield return RunWorld(steps[i++]);
            }

            if (input != null)
            {
                input.SetVirtual(Vector2Int.zero, false, false);
                input.VirtualMode = prevVirtual;
            }
            if (cam != null)
            {
                cam.Focus = null;
                cam.ZoomOverride = 0f;
            }
            ui.Letterbox = false;
            StoryProgress.MarkSeen("cut:" + id);
            running = false;
            onDone?.Invoke();
        }

        private Vector2 startPos;

        /// <summary>
        /// Jika Rein mati di tengah adegan (mis. jatuh saat kendali dikembalikan ketika panik), adegan menunggu
        /// sampai ia muncul lagi, lalu Rein dikembalikan ke tempat adegan dimulai sebelum adegan berlanjut.
        /// </summary>
        private IEnumerator WaitAlive()
        {
            if (player == null || !player.IsDead) yield break;
            while (player.IsDead) yield return null;
            yield return new WaitForFixedUpdate();
            if (Vector2.Distance(player.transform.position, startPos) > 0.5f)
            {
                player.Teleport(startPos);
                yield return new WaitForFixedUpdate();
                if (cam != null) cam.Snap();
            }
        }

        /// <summary>Saat dilewati: hanya materi psikoedukasi dan perubahan status yang tetap diputar.</summary>
        private static List<Step> Essential(List<Step> batch)
        {
            var kept = new List<Step>();
            foreach (Step s in batch)
            {
                bool keep = s.Type switch
                {
                    Step.Kind.Line => s.Line.Locked,
                    Step.Kind.Card => false,
                    Step.Kind.Message => false,
                    _ => true,
                };
                if (keep) kept.Add(s);
            }
            return kept;
        }

        private IEnumerator RunWorld(Step s)
        {
            switch (s.Type)
            {
                case Step.Kind.Wait:
                    if (!skipping) yield return new WaitForSeconds(s.Value);
                    break;

                case Step.Kind.Walk:
                    yield return WalkTo(s.Value);
                    break;

                case Step.Kind.Duck:
                    ducking = s.Flag;
                    input?.SetVirtual(new Vector2Int(0, ducking ? -1 : 0), false, false);
                    break;

                case Step.Kind.Actor:
                {
                    CutsceneActor a = CutsceneActor.Find(s.Id);
                    // "fromRein": berhenti di samping Rein, di mana pun Rein berdiri (tidak menumpuk di atasnya).
                    float targetX = s.Flag && player != null ? player.transform.position.x + s.Value : s.Value;
                    if (a != null) yield return a.MoveTo(targetX, skipping ? 0f : s.Value2);
                    break;
                }

                case Step.Kind.ActorFade:
                {
                    CutsceneActor a = CutsceneActor.Find(s.Id);
                    if (a == null) break;
                    if (skipping) a.SetAlpha(s.Value);
                    else yield return a.FadeTo(s.Value, s.Value2);
                    break;
                }

                case Step.Kind.Face:
                {
                    // id "rein" = pemain (value < 0 menghadap kiri); id lain = NPC.
                    if (s.Id == "rein") input?.SetVirtual(new Vector2Int(s.Value < 0f ? -1 : 1, 0), false, false);
                    else CutsceneActor.Find(s.Id)?.Face(s.Value < 0f);
                    if (s.Id == "rein")
                    {
                        yield return new WaitForFixedUpdate();
                        yield return new WaitForFixedUpdate();
                        input?.SetVirtual(new Vector2Int(0, ducking ? -1 : 0), false, false);
                    }
                    break;
                }

                case Step.Kind.Breathing:
                    // Latihan napas termasuk materi psikoedukasi: tetap dimainkan walau cutscene dilewati.
                    if (BreathingMiniGame.Instance != null)
                    {
                        ui.Letterbox = false;
                        yield return BreathingMiniGame.Instance.Run(Mathf.RoundToInt(s.Value));
                        ui.Letterbox = true;
                    }
                    break;

                case Step.Kind.Phone:
                    ui.PhoneCall(s.Id, s.Text, skipping ? 0.1f : s.Value);
                    while (ui.PhoneBusy && !skipping) yield return null;
                    break;

                case Step.Kind.Camera:
                    if (cam != null) cam.Focus = s.Flag ? s.Point : null;
                    break;

                case Step.Kind.Zoom:
                    if (cam != null) cam.ZoomOverride = s.Value;
                    break;

                case Step.Kind.Shake:
                    if (!skipping && cam != null) cam.Shake(s.Value2, s.Value);
                    break;

                case Step.Kind.Fade:
                    ui.FadeTo(s.Value, skipping ? 0f : s.Value2);
                    if (!skipping && s.Value2 > 0f) yield return new WaitForSeconds(s.Value2);
                    break;

                case Step.Kind.Whisper:
                    ui.Whisper(StoryContent.Whisper(s.Id));
                    break;

                case Step.Kind.PanicPlay:
                    if (!skipping) yield return s.Value2 != 0f ? PanicWalk(s.Value, s.Lines, s.Value2) : PanicPlay(s.Value, s.Lines);
                    break;

                case Step.Kind.FreezePlay:
                    if (!skipping) yield return FreezePlay(s.Value, s.Lines);
                    break;

                case Step.Kind.Teleport:
                    if (player == null) break;
                    player.Teleport(s.Point);
                    // Tunggu kontak ruangan baru (batas kamera & titik respawn) lalu kamera menyusul.
                    yield return new WaitForFixedUpdate();
                    yield return null;
                    if (cam != null) cam.Snap();
                    break;
            }
        }

        /// <summary>
        /// Kendali dikembalikan ke pemain, tetapi tubuh Rein "berat": lari &amp; lompat melemah,
        /// dash &amp; jangkar terkunci, pikiran mengganggu bermunculan, dan kabut menutup jalan
        /// pulang. Pemain merasakan sendiri dorongan untuk lari — dan bahwa lari tidak menolong.
        /// </summary>
        private IEnumerator PanicPlay(float seconds, string[] thoughts)
        {
            ui.Letterbox = false;
            // Tubuh berat & vinyet diatur oleh PanicOverlay; panik tetap ada sampai diturunkan
            // (mis. oleh latihan napas).
            if (PanicOverlay.Instance != null) PanicOverlay.Instance.SetTarget(1f);
            else ui.PanicLevel = 1f;
            StoryUI.RaiseEvent("panic_start");
            if (player != null)
            {
                if (PanicOverlay.Instance == null) player.MoveMultiplier = 0.4f;
                player.AbilitiesLocked = true;
            }
            if (input != null) input.VirtualMode = prevVirtual;
            ui.StartIntrusive(thoughts, seconds);

            yield return new WaitForSeconds(seconds);

            if (input != null)
            {
                input.VirtualMode = true;
                input.SetVirtual(Vector2Int.zero, false, false);
            }
            if (player != null)
            {
                if (PanicOverlay.Instance == null) player.MoveMultiplier = 1f;
                player.AbilitiesLocked = false;
            }
            StoryUI.RaiseEvent("panic_end");
            ui.Letterbox = true;
            // Biarkan Rein berhenti sebelum adegan berlanjut.
            while (player != null && Mathf.Abs(player.Speed.x) > 1f) yield return null;
        }

        /// <summary>
        /// Versi adegan dari <see cref="PanicPlay"/>: tubuh berat dan pikiran cemas yang sama, tetapi Rein berjalan sendiri
        /// ke <paramref name="x"/> tanpa kendali pemain (permintaan peneliti, 9 Desember 2026: kabur dari ruang ujian
        /// menjadi adegan animasi, bukan bagian yang dimainkan).
        /// </summary>
        private IEnumerator PanicWalk(float seconds, string[] thoughts, float x)
        {
            ui.Letterbox = false;
            if (PanicOverlay.Instance != null) PanicOverlay.Instance.SetTarget(1f);
            else ui.PanicLevel = 1f;
            StoryUI.RaiseEvent("panic_start");
            if (player != null && PanicOverlay.Instance == null) player.MoveMultiplier = 0.4f;
            ui.StartIntrusive(thoughts, seconds);
            float mulai = Time.time;
            yield return WalkTo(x);
            while (Time.time - mulai < seconds) yield return null;
            if (player != null && PanicOverlay.Instance == null) player.MoveMultiplier = 1f;
            StoryUI.RaiseEvent("panic_end");
            ui.Letterbox = true;
        }

        /// <summary>
        /// Rein membeku: kendali tetap terkunci. Setiap kali pemain menekan tombol, layar
        /// bergetar dan muncul "...nggak bisa gerak" — pemain merasakan sendiri tubuh yang
        /// tidak mau menurut, persis seperti respons membeku dari alarm tubuh.
        /// </summary>
        private IEnumerator FreezePlay(float seconds, string[] thoughts)
        {
            ui.Letterbox = false;
            ui.PanicLevel = 1f;
            ui.StartIntrusive(thoughts, seconds);
            float end = Time.time + seconds;
            float nextPress = 0f;
            while (Time.time < end)
            {
                Keyboard k = Keyboard.current;
                Gamepad g = Gamepad.current;
                bool pressed = (k != null && k.anyKey.wasPressedThisFrame) ||
                               (g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame ||
                                              g.leftStick.ReadValue().sqrMagnitude > 0.5f));
                if (pressed && Time.time > nextPress)
                {
                    nextPress = Time.time + 0.35f;
                    if (cam != null) cam.Shake(0.15f, 0.05f);
                    ui.Whisper(new[] { new DialogueLine(Speaker.Rein, "...nggak bisa gerak.") });
                }
                yield return null;
            }
            ui.Letterbox = true;
        }

        private IEnumerator WalkTo(float x)
        {
            if (player == null || input == null) yield break;
            if (skipping)
            {
                player.Teleport(new Vector2(x, player.transform.position.y));
                yield break;
            }

            float timeout = 6f;
            while (timeout > 0f && !skipping)
            {
                float dx = x - player.transform.position.x;
                float speed = Mathf.Abs(player.Speed.x);
                // Lepas tombol lebih awal agar Rein berhenti tepat di tujuan.
                float stopDist = speed * speed / (2f * walkStopDecel) / player.PixelsPerUnit + 0.03f;
                if (Mathf.Abs(dx) <= stopDist) break;
                input.SetVirtual(new Vector2Int(dx > 0f ? 1 : -1, 0), false, false);
                timeout -= Time.deltaTime;
                yield return null;
            }
            input.SetVirtual(new Vector2Int(0, ducking ? -1 : 0), false, false);
            while (Mathf.Abs(player.Speed.x) > 1f && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }
        }
    }
}
