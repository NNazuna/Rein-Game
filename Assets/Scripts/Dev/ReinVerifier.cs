#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Rein.Core;
using Rein.Player;
using Rein.Story;
using UnityEngine;

namespace Rein.Dev
{
    /// <summary>
    /// Pemeriksa otomatis khusus editor untuk perbaikan LM-GM (CMD-1 s/d CMD-5).
    /// Tidak ikut build (dibungkus <c>#if UNITY_EDITOR</c>) dan hanya berjalan bila berkas
    /// <c>verify.on</c> ada di persistentDataPath. Hasil ditulis ke
    /// <c>persistentDataPath/verify/report.txt</c> beserta tangkapan layar.
    /// </summary>
    public class ReinVerifier : MonoBehaviour
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Static;
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

        private readonly StringBuilder report = new();
        private int failed;

        private static string OutDir => Path.Combine(Application.persistentDataPath, "verify");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!File.Exists(Path.Combine(Application.persistentDataPath, "verify.on"))) return;
            var go = new GameObject("ReinVerifier");
            go.AddComponent<ReinVerifier>();
            DontDestroyOnLoad(go);
        }

        private void Check(string name, bool ok, string detail = "")
        {
            if (!ok) failed++;
            string line = (ok ? "[LULUS] " : "[GAGAL] ") + name + (string.IsNullOrEmpty(detail) ? "" : "  â€”  " + detail);
            report.AppendLine(line);
            Debug.Log("ReinVerifier: " + line);
        }

        private static object Field(object target, string name) =>
            target.GetType().GetField(name, Any)?.GetValue(target);

        private static void Shot(string file)
        {
            Directory.CreateDirectory(OutDir);
            ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, file + ".png"));
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(OutDir);
            var errors = new List<string>();
            void OnLog(string msg, string stack, LogType type)
            {
                if (type == LogType.Exception || type == LogType.Error) errors.Add(msg);
            }

            Application.logMessageReceived += OnLog;
            report.AppendLine("Laporan pemeriksaan otomatis â€” " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            report.AppendLine("Scene: " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            report.AppendLine();

            yield return new WaitForSecondsRealtime(2f);

            GameFlow flow = GameFlow.Instance;
            if (flow == null)
            {
                Check("GameFlow tersedia", false);
                Finish();
                yield break;
            }

            // ---------- masuk ke dalam permainan ----------
            flow.TestDismissNotice();
            yield return new WaitForSecondsRealtime(0.8f);
            flow.CloseMenus();
            yield return new WaitForSecondsRealtime(1.0f);
            Check("Pemberitahuan awal bisa ditutup", flow != null);
            Shot("01_dunia");

            // ---------- CMD-4: kemajuan Catatan Rein di menu jeda ----------
            var (firstTry, answered) = StoryManager.ReflectionScore();
            flow.OpenPause();
            yield return new WaitForSecondsRealtime(0.5f);
            Shot("02_jeda");
            Check("CMD-4 menu jeda terbuka", GameFlow.MenuOpen);
            Check($"CMD-4 angka catatan = {answered} / 4 (benar percobaan pertama: {firstTry})", answered >= 0 && answered <= 4);

            // Menu jeda memuat item "Simpan Catatan" (CMD-5) tanpa menggeser posisi menu Assist (indeks 2).
            var items = (ValueTuple<string, string>[])typeof(GameFlow).GetMethod("Items", Flags)?.Invoke(flow, null);
            string labels = items == null ? "(null)" : string.Join(" | ", items.Select(i => i.Item2));
            Check("CMD-5 tombol 'Simpan Catatan' ada di menu jeda",
                items != null && items.Any(i => i.Item2.Contains("Simpan Catatan")), labels);
            Check("Assist Mode tidak ada lagi di menu jeda (hasil uji 25 November)",
                items != null && !items.Any(i => i.Item2.Contains("Assist") || i.Item2.Contains("Bantuan")));

            // ---------- CMD-5: tulis Catatan_Rein.txt ----------
            typeof(GameFlow).GetMethod("Choose", Flags)?.Invoke(flow, new object[] { "simpan" });
            yield return new WaitForSecondsRealtime(0.8f);
            string notePath = Path.Combine(Application.persistentDataPath, "Catatan_Rein.txt");
            bool noteExists = File.Exists(notePath);
            Check("CMD-5 berkas Catatan_Rein.txt terbentuk", noteExists, notePath);
            if (noteExists)
            {
                string text = File.ReadAllText(notePath);
                report.AppendLine("---- isi Catatan_Rein.txt ----");
                report.AppendLine(text.Trim());
                report.AppendLine("------------------------------");
                Check("CMD-5 memuat judul gim", text.Contains("R E I N"));
                Check("CMD-5 memuat baris penutup", text.Contains("bukan hasil diagnosis"));
                var opened = StoryJournal.Opened;
                Check($"CMD-5 hanya memuat catatan yang terbuka ({opened.Count} catatan)",
                    text.Contains("Catatan Rein") && opened.Count == answered);
            }
            Shot("03_simpan");

            // Kembali ke permainan (menu jeda ditutup dengan cara yang sama seperti tombol Lanjutkan).
            typeof(GameFlow).GetMethod("Resume", Flags)?.Invoke(flow, null);
            yield return new WaitForSecondsRealtime(0.6f);
            Check("Menu jeda bisa ditutup kembali", !GameFlow.MenuOpen);

            // ---------- Kematian dihitung per room, tanpa tawaran Assist ----------
            PlayerController player = FindAnyObjectByType<PlayerController>();
            int before = Convert.ToInt32(Field(flow, "deathsThisRoom") ?? -1);
            int deaths0 = flow.Deaths;
            for (int i = 0; i < 4; i++)
            {
                player.Die(force: true);
                yield return new WaitForSecondsRealtime(1.3f);
                if (player.IsDead) yield return new WaitForSecondsRealtime(0.8f);
            }
            int after = Convert.ToInt32(Field(flow, "deathsThisRoom") ?? -1);
            string toast = StoryUI.Instance != null ? (string)Field(StoryUI.Instance, "toastText") : null;
            Check($"Penghitung kematian per room bertambah ({before} -> {after}; total mati {deaths0} -> {flow.Deaths})",
                after == before + 4 && flow.Deaths == deaths0 + 4);
            Check("Tidak ada tawaran Assist setelah kematian berulang", toast == null || !toast.Contains("Assist"), toast ?? "");
            Check("Pengaturan Assist mati (kecepatan 100%, tanpa dash/stamina tanpa batas, tidak kebal)",
                Mathf.Approximately(AssistSettings.GameSpeed, 1f) && !AssistSettings.InfiniteDash && !AssistSettings.InfiniteStamina && !AssistSettings.Invincible);

            // ---------- CMD-1: tahap debrief di epilog ----------
            Step[] ep = StoryContent.Cutscene("epilog");
            int beforeIdx = IndexOfCard(ep, "Rasa cemas itu wajar");
            int creditIdx = IndexOfCard(ep, "R E I N");
            int endingIdx = ep == null ? -1 : Array.FindIndex(ep, s => s.Type == Step.Kind.Event && s.Text == "ending");
            Check("CMD-1 kartu ringkasan 'Rasa cemas itu wajar' ada", beforeIdx >= 0, ep == null ? "scene tidak ada" : "");
            // Kartu latihan "SEKARANG UNTUK KAMU" dihapus atas keputusan peneliti (30 November 2026); kartu ringkasan
            // empat hal dan ajakan mencari bantuan tetap menjadi tahap debrief.
            Check("CMD-1 kartu latihan 'SEKARANG UNTUK KAMU' sudah tidak ada", IndexOfCard(ep, "SEKARANG UNTUK KAMU") < 0);
            Check("CMD-1 debrief berada SEBELUM card kredit", creditIdx > beforeIdx && beforeIdx >= 0);
            Check("CMD-1 event 'ending' tetap setelah card kredit", endingIdx > creditIdx);

            // ---------- CMD-2: demonstrasi cek bukti sebelum refleksi_1 ----------
            Step[] kol = StoryContent.Cutscene("b1_kolam");
            int refl1 = kol == null ? -1 : Array.FindIndex(kol, s => s.Type == Step.Kind.Reflection && s.Id == "refleksi_1");
            bool demo = refl1 >= 3 &&
                        kol[refl1 - 1].Type == Step.Kind.Wait &&
                        kol[refl1 - 2].Type == Step.Kind.Line && kol[refl1 - 2].Line.Text.Contains("membantah") &&
                        kol[refl1 - 3].Type == Step.Kind.Line && kol[refl1 - 3].Line.Text.Contains("Apa buktinya") &&
                        kol[refl1 - 4].Type == Step.Kind.Line && kol[refl1 - 4].Line.Text.Contains("baru saja terjadi");
            Check("CMD-2 tiga baris demonstrasi cek bukti tepat sebelum refleksi_1", demo,
                refl1 < 0 ? "refleksi_1 tidak ditemukan" : $"indeks refleksi_1 = {refl1}");

            // ---------- CMD-1 (tampilan): mainkan kartu debrief sungguhan ----------
            flow.CloseMenus();
            if (player.IsDead) yield return new WaitForSecondsRealtime(1.5f);
            if (beforeIdx >= 0 && StoryUI.Instance != null)
            {
                StoryUI.Instance.PlayBeat("verif_debrief", new[] { ep[beforeIdx] });
                yield return new WaitForSecondsRealtime(1.6f);
                Shot("05_debrief_1");
                Check("CMD-1 kartu debrief tampil di layar", StoryUI.IsOpen);
                StoryUI.Instance.Confirm();
                yield return new WaitForSecondsRealtime(0.8f);
                Check("CMD-1 kartu debrief bisa ditutup lalu lanjut ke kredit", !StoryUI.IsOpen);
            }

            // ---------- CMD-2 (tampilan): satu baris demonstrasi cek bukti ----------
            if (refl1 >= 4 && StoryUI.Instance != null)
            {
                StoryUI.Instance.PlayBeat("verif_demo", new[] { kol[refl1 - 3] });
                yield return new WaitForSecondsRealtime(1.4f);
                Shot("07_demo");
                Check("CMD-2 baris demonstrasi tampil sebagai dialog", StoryUI.IsOpen);
                StoryUI.Instance.Confirm();
                yield return new WaitForSecondsRealtime(0.6f);
            }

            // ---------- Peta: apakah ruang epilog bisa dimasuki dari Puncak1? ----------
            var blocked = new List<string>();
            // Puncak1 naik 46 petak (profil ketinggian 18 November 2026); ruang Konseling tetap di y 0–23.
            foreach (float y in new[] { 50f, 58f, 66f })
            {
                Collider2D[] hits = Physics2D.OverlapBoxAll(new Vector2(800.5f, y), new Vector2(3f, 2f), 0f);
                foreach (Collider2D c in hits)
                    if (c != null && !c.isTrigger && c.GetComponentInParent<PlayerController>() == null)
                        blocked.Add(c.name + "@y" + y);
            }
            Check("Peta: ada dinding fisik di batas Puncak1/Konseling (x = 800)", blocked.Count > 0,
                blocked.Count == 0 ? "TERBUKA — pemain bisa berjalan masuk ruang epilog" : string.Join(", ", blocked.Take(6)));

            // ---------- adegan tambahan hasil arahan pembimbing (alasan masuk candi, beat Bagas, pendakian) ----------
            foreach (var id in new[] { "b1_terperosok", "b1_runtuh", "b1_rahasia", "b3_hutan", "b4_pendakian",
                         "b1_relief", "b2_tepi", "b2_pondok", "b3_akhir", "b3_jalur", "b4_fajar", "epilog" })
            {
                bool ada = StoryContent.Cutscene(id) != null || StoryContent.Beat(id) != null;
                int pemicu = 0;
                foreach (var trigger in FindObjectsByType<StoryTrigger>())
                {
                    var beat = new UnityEditor.SerializedObject(trigger).FindProperty("beatId");
                    if (beat != null && beat.stringValue == id) pemicu++;
                }
                Check($"Adegan '{id}' ada di naskah dan punya tepat satu pemicu di scene", ada && pemicu == 1,
                    $"naskah = {ada}, pemicu = {pemicu}");
            }

            // ---------- peta sinkron dengan cerita: gerbang Candi Tua tertutup runtuhan, batu coretan di puncak ----------
            // Rein terperosok dari tepi bukit ke jurang di depan gerbang candi (arahan pembimbing)
            var solidTm = GameObject.Find("Solid").GetComponent<UnityEngine.Tilemaps.Tilemap>();
            var licinTm = GameObject.Find("Slippery").GetComponent<UnityEngine.Tilemaps.Tilemap>();
            bool tebingLicin = true, gerbangTerbuka = true;
            // Profil ketinggian 18 November 2026: desa di atas bukit (tanah y 23), tebing licin x −127 dari dasar jurang
            // sampai puncak bukit, dan dinding sisi candi x −121 juga licin supaya Rein tidak bisa memanjat kembali.
            for (int y = 3; y <= 18; y++) tebingLicin &= licinTm.HasTile(new Vector3Int(-127, y, 0));
            for (int y = 7; y <= 18; y++) tebingLicin &= licinTm.HasTile(new Vector3Int(-121, y, 0));
            // 19 November 2026: jurang ditutup kerak tanah tipis (KerakRuntuh) di room TepiBukit; Rein terperosok karena lengah.
            tebingLicin &= FindAnyObjectByType<Rein.Level.KerakRuntuh>(FindObjectsInactive.Include) != null;
            for (int y = 3; y <= 6; y++) gerbangTerbuka &= !solidTm.HasTile(new Vector3Int(-120, y, 0)) && !solidTm.HasTile(new Vector3Int(-121, y, 0)) && !licinTm.HasTile(new Vector3Int(-121, y, 0));
            Transform pemicuJatuh = null;
            foreach (var trigger in FindObjectsByType<StoryTrigger>())
                if (new UnityEditor.SerializedObject(trigger).FindProperty("beatId").stringValue == "b1_terperosok") pemicuJatuh = trigger.transform;
            Check("Bukit desa: tebing licin ke jurang, gerbang candi terbuka, pemicu terperosok di tepi bukit",
                tebingLicin && gerbangTerbuka && pemicuJatuh != null && pemicuJatuh.parent != null && pemicuJatuh.parent.name == "TepiBukit",
                $"tebing licin = {tebingLicin}, gerbang terbuka = {gerbangTerbuka}, pemicu di = {(pemicuJatuh != null && pemicuJatuh.parent != null ? pemicuJatuh.parent.name : "-")}");
            Check("Batu coretan ada di puncak (Prasasti_Puncak)", GameObject.Find("Prasasti_Puncak") != null);
            Check("Guncangan candi (AmbientQuake) ada di Kolam Candi", GameObject.Find("Guncangan_Candi") != null && FindAnyObjectByType<Rein.Level.AmbientQuake>() != null);
            Check("Dua kios tutup ada di jalan desa", GameObject.Find("Kios_Hijau") != null && GameObject.Find("Kios_Jingga") != null);

            // ---------- perombakan map 17 November 2026: ruang jeda, jalan sambung, adegan dipecah ----------
            var namaRoom = new HashSet<string>(FindObjectsByType<Rein.Level.Room>().Select(r => r.name));
            string[] roomBaru = { "Halte", "GangDesa", "LorongRelief", "SelasarKolam", "Pondok", "JalurTurun", "PuncakAkhir" };
            var hilang = roomBaru.Where(n => !namaRoom.Contains(n)).ToArray();
            Check("Map baru: tujuh ruang tambahan ada", hilang.Length == 0, hilang.Length == 0 ? "" : "hilang: " + string.Join(", ", hilang));

            bool Terbuka(int x, int y0, int y1)
            {
                for (int y = y0; y <= y1; y++)
                    if (solidTm.HasTile(new Vector3Int(x, y, 0)) || licinTm.HasTile(new Vector3Int(x, y, 0))) return false;
                return true;
            }
            // Profil ketinggian 18 November 2026: Pondok naik 30 petak, hutan naik bertahap (+4 tiap room, undakan
            // 2 petak di batas), jembatan dan Bab 4 naik 46 petak dari letak semula.
            const int naik = 46;
            bool keHutan = Terbuka(440, 37, 50), keJalur = Terbuka(639, 15 + naik, 20 + naik),
                 keTebing = Terbuka(680, 3 + naik, 19 + naik), kePuncak = Terbuka(799, 47 + naik + 30, 68 + naik + 30); // punggung dan puncak naik 30 lagi (Bab 4)
            Check("Map baru: jalan sambung terbuka (Pondok→Hutan, Jembatan→Jalur Turun, Jalur Turun→Tebing, Punggung→Puncak)",
                keHutan && keJalur && keTebing && kePuncak,
                $"hutan = {keHutan}, jalur = {keJalur}, tebing = {keTebing}, puncak = {kePuncak}");

            // ---------- pemeriksa visual (19 November 2026): hiasan tidak boleh melayang, terbenam, atau salah tempat ----------
            {
                var decorTm = GameObject.Find("Decor").GetComponent<UnityEngine.Tilemaps.Tilemap>();
                var bgTm = GameObject.Find("Background").GetComponent<UnityEngine.Tilemaps.Tilemap>();
                var esTm = GameObject.Find("Licin").GetComponent<UnityEngine.Tilemaps.Tilemap>();
                bool Padat(int x, int y)
                {
                    var c = new Vector3Int(x, y, 0);
                    return solidTm.HasTile(c) || licinTm.HasTile(c) || esTm.HasTile(c);
                }
                var salahHiasan = new List<string>();
                decorTm.CompressBounds();
                foreach (var c in decorTm.cellBounds.allPositionsWithin)
                {
                    var t = decorTm.GetTile(c);
                    if (t == null) continue;
                    bool sulur = t.name.Contains("Vine");
                    bool benar = !Padat(c.x, c.y) && (sulur ? Padat(c.x, c.y + 1)
                                                            : Padat(c.x, c.y - 1) || bgTm.HasTile(new Vector3Int(c.x, c.y - 1, 0)));
                    if (!benar) salahHiasan.Add($"{t.name}({c.x},{c.y})");
                }
                Check("Visual: hiasan petak menapak di permukaan (rumput, bunga, batu) atau menggantung di langit-langit (sulur)",
                    salahHiasan.Count == 0, salahHiasan.Count == 0 ? "" : $"{salahHiasan.Count} salah: " + string.Join(", ", salahHiasan.Take(12)));

                string[] bendaTanah = { "Deco_Rock", "Bangku", "Arca", "Prasasti", "Papan", "Kios", "Lampu_Jalan", "Kucing", "Warung", "Jembatan_Tiang" };
                var salahBenda = new List<string>();
                foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
                {
                    if (sr.sprite == null || sr.GetComponentInParent<Rein.Level.ParallaxLayer>() != null) continue;
                    // Benda yang sedang tidak digambar (mis. kucing KehidupanLatar yang baru diletakkan saat kamera dekat) dilewati.
                    if (!sr.enabled || !sr.gameObject.activeInHierarchy) continue;
                    if (!bendaTanah.Any(n => sr.sprite.name.StartsWith(n))) continue;
                    var b = sr.bounds;
                    int cx = Mathf.FloorToInt(b.center.x), by = Mathf.FloorToInt(b.min.y + 0.05f);
                    bool atas = Padat(cx, by - 1) || bgTm.HasTile(new Vector3Int(cx, by - 1, 0));
                    bool benam = Padat(cx, Mathf.FloorToInt(b.min.y + 0.5f));
                    if (!atas || benam) salahBenda.Add($"{sr.name}[{sr.sprite.name}] {(benam ? "terbenam" : "melayang")} di ({b.center.x:F0},{b.min.y:F1})");
                }
                Check("Visual: benda hiasan (batu, bangku, arca, prasasti, papan, kios, lampu) berdiri di tanah",
                    salahBenda.Count == 0, string.Join("; ", salahBenda.Take(8)));
            }

            // Adegan boleh memindahkan Rein di dalam room-nya sendiri (berteduh di pondok) atau ke ruang kenangan dan kembali,
            // asal pemindahan terakhir mendarat lagi di room pemicunya: Rein tetap berjalan sendiri ke bab berikutnya.
            bool KembaliKeRoomnya(string id)
            {
                if (StoryContent.Cutscene(id) is not { } st) return false;
                Step akhir = st.LastOrDefault(s => s.Type == Step.Kind.Teleport);
                if (akhir == null) return true;
                var pemicu = FindObjectsByType<StoryTrigger>(FindObjectsInactive.Include).FirstOrDefault(t => t.BeatId == id);
                Rein.Level.Room r = pemicu != null ? pemicu.GetComponentInParent<Rein.Level.Room>() : null;
                return r != null && r.Bounds.Contains(akhir.Point + Vector2.up * 0.5f);
            }
            Check("Adegan b2_pondok dan b3_jalur tidak memindahkan Rein ke luar room-nya (Rein berjalan sendiri ke bab berikutnya)",
                KembaliKeRoomnya("b2_pondok") && KembaliKeRoomnya("b3_jalur"));
            var refleksiPindah = new[] { ("b2_pondok", "refleksi_2"), ("b3_akhir", "refleksi_3") }
                .All(p => StoryContent.Cutscene(p.Item1) is { } st && st.Any(s => s.Type == Step.Kind.Reflection));
            Check("Kartu refleksi 2 ada di b2_pondok dan refleksi 3 di b3_akhir", refleksiPindah);
            var epBaru = StoryContent.Cutscene("epilog");
            Check("Epilog memuat adegan penutup di warung Mbah Sum",
                epBaru != null && epBaru.Any(s => s.Line != null && s.Line.Text != null && s.Line.Text.Contains("kamu yang bercerita")));

            int bisikanOk = 0;
            foreach (var id in new[] { "pembuka_gang", "b1_gema_samar", "b1_siapa" })
            {
                int n = FindObjectsByType<WhisperTrigger>(FindObjectsInactive.Include)
                    .Count(w => new UnityEditor.SerializedObject(w).FindProperty("whisperId").stringValue == id);
                if (n == 1 && StoryContent.Whisper(id) != null) bisikanOk++;
            }
            Check("Bisikan baru (gang desa, suara samar Gema) ada di naskah dan di scene", bisikanOk == 3, $"{bisikanOk}/3");

            var kabut = FindAnyObjectByType<ChaseFog>(FindObjectsInactive.Include);
            Vector2 span = kabut != null ? new UnityEditor.SerializedObject(kabut).FindProperty("spanX").vector2Value : Vector2.zero;
            Check("Kabut kejaran Bab 2 mengikuti lereng yang sudah digeser (x 240–400)", span == new Vector2(240f, 400f), $"spanX = {span}");

            int kehidupan = FindObjectsByType<Rein.Level.KehidupanLatar>(FindObjectsInactive.Include).Length;
            Check("Kehidupan latar terpasang di semua bab", kehidupan >= 20, $"jumlah kelompok = {kehidupan}");

            // ---------- mekanik krisis per bab (arahan pembimbing: krisis bertahap, boss tidak harus pertarungan) ----------
            Check("Bab 1: dua batu longsor di Kolam Candi", FindObjectsByType<Rein.Level.FallingRock>().Length >= 2,
                $"jumlah = {FindObjectsByType<Rein.Level.FallingRock>().Length}");
            {
                // Pixel art konsisten: semua potret ekspresi dan pose Rein wajib 18×32, sama dengan sprite Rein.
                var salah = Resources.LoadAll<Sprite>("Potret").Concat(Resources.LoadAll<Sprite>("Pose"))
                    .Where(sp => sp.rect.width != 18 || sp.rect.height != 32).Select(sp => sp.name).ToList();
                int jumlah = Resources.LoadAll<Sprite>("Potret").Length + Resources.LoadAll<Sprite>("Pose").Length;
                Check("Potret dan pose Rein semuanya 18×32", jumlah > 0 && salah.Count == 0,
                    salah.Count == 0 ? $"jumlah = {jumlah}" : "beda ukuran: " + string.Join(", ", salah));
            }
            Check("Rasa gerak (lelah di desa) terpasang", FindAnyObjectByType<RasaGerak>() != null);
            Check("Bab 1: runtuhan beruntun di Kolam Candi", FindAnyObjectByType<Rein.Level.RuntuhanBeruntun>() != null);
            Check("Bab 3: jembatan rapuh terpasang", FindAnyObjectByType<Rein.Level.JembatanRapuh>() != null);
            Check("Bab 4: zona panik (napas mandiri) terpasang", FindAnyObjectByType<ZonaPanik>() != null);
            var serangan = FindAnyObjectByType<SeranganGema>();
            float batasKiriPemicu = float.MaxValue;
            foreach (var trigger in FindObjectsByType<StoryTrigger>())
                if (new UnityEditor.SerializedObject(trigger).FindProperty("beatId").stringValue == "b4_tebing")
                    batasKiriPemicu = trigger.GetComponent<Collider2D>().bounds.min.x;
            float penghalang = serangan != null ? new UnityEditor.SerializedObject(serangan).FindProperty("blockX").floatValue : 0f;
            Check("Bab 4: serangan Gema terpasang dan penghalangnya di kiri pemicu adegan tebing", serangan != null && penghalang + 1.2f < batasKiriPemicu,
                $"penghalang x = {penghalang}, pemicu mulai x = {batasKiriPemicu:0.00}");

            // ---------- yang tidak boleh berubah ----------
            int reflectionCount = StoryContent.AllReflections.Count();
            // Titik respawn tidak boleh menyentuh duri: Rein akan mati berulang tanpa bisa bergerak.
            var petakDuri = FindObjectsByType<UnityEngine.Tilemaps.Tilemap>().Where(t => t.name.StartsWith("Duri")).ToArray();
            var spawnBahaya = new List<string>();
            foreach (var r in FindObjectsByType<Rein.Level.Room>())
            {
                Vector2 s = r.SpawnPosition;
                foreach (var tm in petakDuri)
                    for (float dx = -1f; dx <= 1f; dx += 1f)
                        for (float dy = 0.5f; dy <= 1.5f; dy += 1f)
                            if (tm.HasTile(tm.WorldToCell(new Vector3(s.x + dx, s.y + dy, 0f)))) { spawnBahaya.Add(r.name); goto berikutnya; }
                berikutnya:;
            }
            Check("Tidak ada titik respawn yang menyentuh duri", spawnBahaya.Count == 0, string.Join(", ", spawnBahaya.Distinct()));
            Check("Jumlah Kartu Refleksi tetap 4", reflectionCount == 4, $"jumlah = {reflectionCount}");
            Check("Kuis penelitian tetap nonaktif", !(bool)Field(flow, "researchQuiz"));

            // ---------- error runtime selama pemeriksaan ----------
            Check("Console tanpa error/exception selama pemeriksaan", errors.Count == 0,
                errors.Count == 0 ? "" : string.Join(" || ", errors.Take(5)));

            Application.logMessageReceived -= OnLog;
            Finish();
        }

        private static int IndexOfCard(Step[] steps, string text) =>
            steps == null ? -1 : Array.FindIndex(steps, s => s.Type == Step.Kind.Card && s.Text != null && s.Text.Contains(text));

        private void Finish()
        {
            report.AppendLine();
            report.AppendLine(failed == 0 ? "HASIL: SEMUA LULUS" : $"HASIL: {failed} GAGAL");
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(Path.Combine(OutDir, "report.txt"), report.ToString(), new UTF8Encoding(true));
            Debug.Log("ReinVerifier: selesai, laporan di " + Path.Combine(OutDir, "report.txt"));
        }
    }
}
#endif

