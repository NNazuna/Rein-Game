#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Rein.Player;
using UnityEngine;

namespace Rein.Dev
{
    /// <summary>
    /// Bot uji khusus editor: menjalankan "naskah tombol" pada Rein untuk memastikan sebuah room bisa dilewati.
    /// Tidak ikut ke build. Token naskah (dipisah spasi):
    ///   &gt; &lt; |   arah horizontal kanan / kiri / lepas
    ///   ^ v -   arah vertikal atas / bawah / lepas
    ///   j J     tekan + tahan lompat / lepas lompat
    ///   x       tekan dash          a  tekan pasak
    ///   g G     tahan / lepas pegang (panjat)
    ///   w0.3    tunggu 0,3 detik
    ///   @&gt;12 @&lt;12 @^5 @v5   tunggu sampai x ≥ 12 / x ≤ 12 / y ≥ 5 / y ≤ 5 (posisi kaki, dunia)
    ///   @g      tunggu sampai menapak   @f  tunggu sampai mulai jatuh (puncak lompatan)
    ///   t12.5   kemudi: arah horizontal otomatis menuju x = 12,5 (di tanah dan di udara)   t-  matikan kemudi
    /// </summary>
    public class RoomBot : MonoBehaviour
    {
        public static RoomBot Current { get; private set; }
        public static string Report { get; private set; } = "";
        public static bool Done { get; private set; } = true;

        private PlayerController player;
        private PlayerInputHandler input;
        private string[] tokens;
        private int index;
        private float wait, elapsed, sampleTimer, after, lastX;
        private Rect goal;
        private int deaths;
        private bool reached;
        private Vector2Int move;
        private bool jumpHeld, grabHeld;
        private readonly StringBuilder trace = new();

        public static void Run(string script, Vector2 startFeet, Rect goalRect)
        {
            if (Current != null) Destroy(Current.gameObject);
            var go = new GameObject("RoomBot");
            Current = go.AddComponent<RoomBot>();
            Current.Begin(script, startFeet, goalRect);
        }

        private void Begin(string script, Vector2 startFeet, Rect goalRect)
        {
            player = FindAnyObjectByType<PlayerController>();
            input = player.GetComponent<PlayerInputHandler>();
            tokens = script.Split(new[] { ' ', '\n', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
            goal = goalRect;
            Done = false;
            Report = "";
            input.VirtualMode = true;
            input.SetVirtual(Vector2Int.zero, false, false);
            player.Teleport(startFeet);
            player.SetSpawnPoint(startFeet);
            player.Died += OnDied;
            trace.Clear();
        }

        private void OnDied() => deaths++;

        private void OnDestroy()
        {
            if (player != null) player.Died -= OnDied;
            if (input != null) input.VirtualMode = false;
            if (Current == this) Current = null;
        }

        private bool sync;

        /// <summary>
        /// Jalankan naskah secara sinkron dalam satu panggilan: semua FixedUpdate di scene dipanggil langkah demi langkah
        /// (logika gim memakai Time.fixedDeltaTime), lalu fisika 2D disimulasikan manual. Tidak bergantung pada
        /// kecepatan editor, jadi tetap jalan walau jendela Unity tidak aktif.
        /// </summary>
        /// <summary>
        /// Jalankan berkas uji. Tiap baris: <c>nama|x,y awal|x,y,w,h tujuan|bendera|naskah</c>
        /// (bendera "B4" = pasak terkunci + dash ganda). <paramref name="only"/> = daftar nama dipisah koma (kosong = semua).
        /// Pemicu cerita dimatikan selama uji. Hasil ringkas: satu baris per uji, jejak hanya untuk yang gagal/mati.
        /// </summary>
        public static string RunFile(string path, string only = "")
        {
            Rein.Core.GameFlow.Instance.TestDismissNotice();
            Rein.Core.GameFlow.Instance.CloseMenus();
            foreach (var m in FindObjectsByType<MonoBehaviour>())
            {
                string n = m.GetType().Name;
                if (n == "StoryTrigger" || n == "WhisperTrigger" || n == "TutorialSteps" || n == "DashIntro" ||
                    n == "GemaChaser" || n == "DoubleDashUnlock") m.enabled = false;
            }
            var p = FindAnyObjectByType<PlayerController>();
            var filter = new HashSet<string>((only ?? "").Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries));
            var sb = new StringBuilder();
            foreach (string line in System.IO.File.ReadAllLines(path))
            {
                if (line.Trim().Length == 0 || line.StartsWith("#")) continue;
                string[] f = line.Split(new[] { '|' }, 5);
                if (filter.Count > 0 && !filter.Contains(f[0])) continue;
                float[] a = System.Array.ConvertAll(f[1].Split(','), s => float.Parse(s, CultureInfo.InvariantCulture));
                float[] g = System.Array.ConvertAll(f[2].Split(','), s => float.Parse(s, CultureInfo.InvariantCulture));
                bool b4 = f[3].Contains("B4");
                p.AbilitiesLocked = false; p.AnchorLocked = b4; p.DashLocked = false; p.MoveMultiplier = 1f;
                p.SetMaxDashes(b4 ? 2 : 1);
                ResetHazards();
                string r = RunSync("w5.2 " + f[4], new Vector2(a[0], a[1]), new Rect(g[0], g[1], g[2], g[3]));
                int nl = r.IndexOf('\n');
                string head = r.Substring(0, nl), trace = r.Substring(nl + 1);
                int i = trace.IndexOf(" 5.3:");
                if (i > 0) trace = trace.Substring(i);
                if (trace.Length > 1300) trace = trace.Substring(0, 1300);
                sb.AppendLine(f[0] + ": " + head + (head.StartsWith("REACHED") && head.Contains("deaths=0") ? "" : "\n   " + trace));
            }
            p.AnchorLocked = false; p.SetMaxDashes(1);
            return sb.ToString();
        }

        /// <summary>Mulai ulang irama semua Batu Napas supaya uji bisa diulang persis.</summary>
        public static void ResetHazards()
        {
            foreach (var b in FindObjectsByType<Rein.Level.TimedBlock>()) b.ResetCycle();
        }

        public static string RunSync(string script, Vector2 startFeet, Rect goalRect)
        {
            Run(script, startFeet, goalRect);
            var bot = Current;
            bot.sync = true;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var steps = new List<(MonoBehaviour mb, MethodInfo m)>();
            foreach (var mb in FindObjectsByType<MonoBehaviour>())
            {
                if (mb == bot || mb is PlayerController) continue;
                var m = mb.GetType().GetMethod("FixedUpdate", flags, null, System.Type.EmptyTypes, null);
                if (m != null) steps.Add((mb, m));
            }
            MethodInfo playerStep = typeof(PlayerController).GetMethod("FixedUpdate", flags);
            MethodInfo inputUpdate = typeof(PlayerInputHandler).GetMethod("Update", flags);
            var mode = Physics2D.simulationMode;
            Physics2D.simulationMode = SimulationMode2D.Script;
            try
            {
                float dt = Time.fixedDeltaTime;
                for (int i = 0; i < Mathf.CeilToInt(61f / dt) && !Done; i++)
                {
                    bot.Step();
                    inputUpdate.Invoke(bot.input, null);
                    foreach (var (mb, m) in steps) if (mb != null && mb.isActiveAndEnabled) m.Invoke(mb, null);
                    playerStep.Invoke(bot.player, null);
                    Physics2D.Simulate(dt);
                }
            }
            finally { Physics2D.simulationMode = mode; }
            return Report;
        }

        private void FixedUpdate()
        {
            if (!sync) Step();
        }

        private void Step()
        {
            if (Done) return;
            float dt = Time.fixedDeltaTime;
            elapsed += dt;
            sampleTimer -= dt;
            if (sampleTimer <= 0f)
            {
                sampleTimer = 0.1f;
                Vector2 p = player.transform.position;
                trace.Append(string.Format(CultureInfo.InvariantCulture, "{0:0.0}:({1:0.0},{2:0.0}){3}{4}{5} ", elapsed, p.x, p.y, player.OnGround ? "g" : "", player.State == PlayerController.PlayerState.Normal ? "" : player.State.ToString().Substring(0, 1), input.MoveX != 0 && Mathf.Abs(p.x - lastX) < 0.01f ? "!" : ""));
                lastX = p.x;
            }
            if (goal.Contains(player.BodyCenter)) reached = true;

            while (wait <= 0f && !Waiting() && index < tokens.Length) Exec(tokens[index++]);
            if (wait > 0f) wait -= dt;
            if (steer.HasValue)
            {
                float dx = steer.Value - player.transform.position.x;
                move.x = Mathf.Abs(dx) < 0.15f ? 0 : (int)Mathf.Sign(dx);
            }
            input.SetVirtual(move, jumpHeld, grabHeld);

            if (reached || (index >= tokens.Length && wait <= 0f && (after += dt) > 1.5f) || elapsed > 60f) Finish();
        }

        private string until;
        private float? steer;

        /// <summary>Masih menunggu syarat posisi dari token @…?</summary>
        private bool Waiting()
        {
            if (until == null) return false;
            Vector2 p = player.transform.position;
            bool ok = until[0] switch
            {
                '>' => p.x >= Num(until),
                '<' => p.x <= Num(until),
                '^' => p.y >= Num(until),
                'v' => p.y <= Num(until),
                'g' => player.OnGround,
                'f' => player.Speed.y < 0f,
                _ => true,
            };
            if (ok) until = null;
            return !ok;
        }

        private static float Num(string s) => float.Parse(s.Substring(1), CultureInfo.InvariantCulture);

        private void Exec(string t)
        {
            switch (t[0])
            {
                case '@': until = t.Substring(1); break;
                case 't': steer = t == "t-" ? null : Num(t); break;
                case '>': move.x = 1; break;
                case '<': move.x = -1; break;
                case '|': move.x = 0; break;
                case '^': move.y = 1; break;
                case 'v': move.y = -1; break;
                case '-': move.y = 0; break;
                case 'j': jumpHeld = true; input.PressJump(); break;
                case 'J': jumpHeld = false; break;
                case 'x': input.PressDash(); break;
                case 'a': input.PressAnchor(); break;
                case 'g': grabHeld = true; break;
                case 'G': grabHeld = false; break;
                case 'w': wait += float.Parse(t.Substring(1), CultureInfo.InvariantCulture); break;
            }
        }

        private void Finish()
        {
            Done = true;
            Vector2 p = player.transform.position;
            Report = string.Format(CultureInfo.InvariantCulture, "{0} deaths={1} t={2:0.0} end=({3:0.0},{4:0.0})\n{5}",
                reached ? "REACHED" : "FAILED", deaths, elapsed, p.x, p.y, trace);
            input.SetVirtual(Vector2Int.zero, false, false);
            input.VirtualMode = false;
            Destroy(gameObject);
        }
    }
}
#endif
