using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Rein.EditorTools
{
    /// <summary>
    /// Memasang SFX yang dipilih sendiri oleh pengguna. Taruh file di Assets/Audio/Sfx/Pilihan/ dengan nama slot
    /// (mis. lompat.mp3), tulis sumbernya di SUMBER.txt, lalu jalankan menu Rein > Pasang SFX Pilihan.
    /// Tiap suara dipotong (hening di awal, panjang maksimum), diberi fade, dan disamakan kerasnya (RMS) supaya tidak
    /// ada yang menyakitkan telinga, lalu disimpan di Assets/Audio/Sfx/Terpasang/ dan dipasang ke scene.
    /// Slot tanpa file pilihan tetap memakai suara yang sekarang (ikut disamakan kerasnya).
    /// </summary>
    public static class ReinSfx
    {
        private const string Pilihan = "Assets/Audio/Sfx/Pilihan/";
        private const string Terpasang = "Assets/Audio/Sfx/Terpasang/";
        private static readonly string[] Ext = { ".wav", ".mp3", ".ogg" };

        private enum Target { Game, Dialog, Buzz, Ring, Heart, Rain }

        private class Slot
        {
            public string file, id, kapan, cari;
            public Target target;
            public float rms, maxLen;
            public Slot(string file, string id, Target target, float rms, float maxLen, string kapan, string cari)
            { this.file = file; this.id = id; this.target = target; this.rms = rms; this.maxLen = maxLen; this.kapan = kapan; this.cari = cari; }
        }

        // rms = kerasnya file setelah diproses (0..1). Angka ini sudah memperhitungkan pengali volume di kode.
        private static readonly Slot[] Slots =
        {
            new("lompat", "jump", Target.Game, 0.035f, 0.5f, "Rein melompat", "jump sound effect platformer"),
            new("mendarat", "land", Target.Game, 0.03f, 0.4f, "mendarat di tanah", "soft footstep / landing sound"),
            new("melesat", "dash", Target.Game, 0.05f, 0.5f, "melesat (dash)", "short whoosh / swoosh"),
            new("pegangan", "grab", Target.Game, 0.025f, 0.3f, "berpegangan ke dinding", "hand grab / cloth grab"),
            new("jatuh", "death", Target.Game, 0.06f, 0.8f, "kena duri / jatuh ke jurang", "hurt / hit impact"),
            new("muncul", "respawn", Target.Game, 0.045f, 0.8f, "muncul lagi di checkpoint", "magic appear / soft pop"),
            new("tancap_pasak", "plant", Target.Game, 0.05f, 0.5f, "menancapkan pasak", "metal stake hit / pickaxe"),
            new("tarik_pasak", "recall", Target.Game, 0.04f, 0.5f, "menarik pasak kembali", "reverse whoosh / pull"),
            new("sampai_pasak", "arrive", Target.Game, 0.045f, 0.6f, "Rein sampai di pasak", "soft thud"),
            new("pasak_patah", "anchorBreak", Target.Game, 0.05f, 0.6f, "pasak lepas / patah", "metal snap / break"),
            new("sentuh_bintang", "starTouch", Target.Game, 0.045f, 0.6f, "menyentuh bintang", "sparkle / twinkle"),
            new("dapat_bintang", "starGet", Target.Game, 0.06f, 1.2f, "bintang terkumpul", "collect item chime"),
            new("papan_runtuh", "crumble", Target.Game, 0.05f, 1.0f, "papan runtuh", "wood break / crumble"),
            new("tanah_retak", "crack", Target.Game, 0.06f, 1.2f, "tanah retak sebelum Rein jatuh", "rock crack / ground crack"),
            new("pintu", "door", Target.Game, 0.05f, 1.5f, "pintu terbuka", "door open"),
            new("cincin", "ring", Target.Game, 0.05f, 2.0f, "cincin pembuka gerbang", "bell chime"),
            new("rahasia", "secret", Target.Game, 0.05f, 2.0f, "rahasia ditemukan / Gema muncul", "mysterious reveal / shimmer"),
            new("piring", "plate", Target.Game, 0.04f, 1.0f, "piring (kenangan di dapur)", "plate clink"),
            new("menu_geser", "uiMove", Target.Game, 0.03f, 0.2f, "pindah pilihan di menu", "ui hover / soft click"),
            new("menu_pilih", "uiSelect", Target.Game, 0.04f, 0.6f, "memilih di menu", "ui confirm"),
            new("dialog", "blip", Target.Dialog, 0.2f, 0.08f, "suara dialog per huruf (KOSONG = suara bawaan gaya Celeste)", "dialogue blip / voice blip"),
            new("hp_getar", "buzz", Target.Buzz, 0.1f, 1.6f, "Notifikasi HP saat pesan Ibu masuk (SoundShelfST)", "phone notification"),
            new("hp_dering", "ring", Target.Ring, 0.08f, 1.6f, "HP berdering saat Ibu menelepon: SATU dering saja", "phone ringtone"),
            new("detak_jantung", "heartbeat", Target.Heart, 0.2f, 0.9f, "detak jantung saat cemas: SATU detak (lub-dub) saja", "single heartbeat"),
            new("hujan", "rain", Target.Rain, 0.09f, 60f, "hujan saat kejaran (diulang terus, jadi pilih yang bisa di-loop)", "rain loop ambience"),
        };

        [MenuItem("Rein/Pasang SFX Pilihan")]
        public static void Install()
        {
            Directory.CreateDirectory(Pilihan);
            Directory.CreateDirectory(Terpasang);
            WriteGuide();
            Dictionary<string, string> sumber = ReadSources();

            var ga = Object.FindAnyObjectByType<Rein.Core.GameAudio>(FindObjectsInactive.Include);
            var ui = Object.FindAnyObjectByType<Rein.Story.StoryUI>(FindObjectsInactive.Include);
            var rains = Object.FindObjectsByType<Rein.Level.PixelRain>(FindObjectsInactive.Include);
            if (ga == null || ui == null) { Debug.LogError("[Rein] Buka scene Prototype_Anchor dulu."); return; }
            var gaSo = new SerializedObject(ga);
            var uiSo = new SerializedObject(ui);

            var report = new StringBuilder("Hasil Rein > Pasang SFX Pilihan\n\n");
            foreach (Slot s in Slots)
            {
                string picked = Ext.Select(e => Pilihan + s.file + e).FirstOrDefault(File.Exists);
                AudioClip current = Current(s, gaSo, uiSo, rains);
                string src = picked ?? (current != null ? AssetDatabase.GetAssetPath(current) : null);

                AudioClip clip = current;
                string line;
                if (picked == null && s.target == Target.Dialog)
                {
                    clip = null;
                    line = "suara bawaan gaya Celeste";
                }
                else if (src == null) line = "KOSONG (belum ada suara)";
                else if (picked == null && src.StartsWith(Terpasang)) line = "tetap (sudah diproses) " + src;
                else
                {
                    clip = Process(s, src, out string info);
                    line = (picked != null ? "PILIHANMU " : "suara lama ") + src + "  " + info;
                    if (picked != null && !sumber.ContainsKey(s.file)) line += "  !! sumber belum ditulis di SUMBER.txt";
                }
                Assign(s, clip, gaSo, uiSo, rains);
                report.AppendLine($"{s.file,-15} {line}");
            }
            gaSo.ApplyModifiedProperties();
            uiSo.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(ga.gameObject.scene);
            EditorSceneManager.SaveScene(ga.gameObject.scene);

            File.WriteAllText(Pilihan + "LAPORAN.txt", report.ToString());
            AssetDatabase.Refresh();
            Debug.Log("[Rein] SFX terpasang & disamakan kerasnya. Rincian: " + Pilihan + "LAPORAN.txt\n" + report);
        }

        private static AudioClip Current(Slot s, SerializedObject ga, SerializedObject ui, Rein.Level.PixelRain[] rains)
        {
            switch (s.target)
            {
                case Target.Game:
                    SerializedProperty e = GameSound(ga, s.id);
                    return e?.FindPropertyRelative("clip").objectReferenceValue as AudioClip;
                case Target.Dialog: return ui.FindProperty("blip").objectReferenceValue as AudioClip;
                case Target.Buzz: return ui.FindProperty("buzz").objectReferenceValue as AudioClip;
                case Target.Ring: return ui.FindProperty("ring").objectReferenceValue as AudioClip;
                case Target.Heart: return ui.FindProperty("heartbeat").objectReferenceValue as AudioClip;
                default:
                    return rains.Length > 0 ? new SerializedObject(rains[0]).FindProperty("rainLoop").objectReferenceValue as AudioClip : null;
            }
        }

        private static void Assign(Slot s, AudioClip clip, SerializedObject ga, SerializedObject ui, Rein.Level.PixelRain[] rains)
        {
            switch (s.target)
            {
                case Target.Game:
                    SerializedProperty e = GameSound(ga, s.id);
                    if (e == null) return;
                    e.FindPropertyRelative("clip").objectReferenceValue = clip;
                    e.FindPropertyRelative("volume").floatValue = 1f; // kerasnya sudah diatur di file
                    break;
                case Target.Dialog: ui.FindProperty("blip").objectReferenceValue = clip; break;
                case Target.Buzz: ui.FindProperty("buzz").objectReferenceValue = clip; break;
                case Target.Ring: ui.FindProperty("ring").objectReferenceValue = clip; break;
                case Target.Heart:
                    ui.FindProperty("heartbeat").objectReferenceValue = clip;
                    ga.FindProperty("heartbeat").objectReferenceValue = clip;
                    break;
                default:
                    foreach (var r in rains)
                    {
                        var so = new SerializedObject(r);
                        so.FindProperty("rainLoop").objectReferenceValue = clip;
                        so.ApplyModifiedProperties();
                    }
                    break;
            }
        }

        private static SerializedProperty GameSound(SerializedObject ga, string id)
        {
            SerializedProperty list = ga.FindProperty("sounds");
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue == id) return list.GetArrayElementAtIndex(i);
            return null;
        }

        /// <summary>Potong, beri fade, samakan kerasnya, lalu simpan sebagai WAV di folder Terpasang.</summary>
        private static AudioClip Process(Slot s, string src, out string info)
        {
            var imp = (AudioImporter)AssetImporter.GetAtPath(src);
            AudioImporterSampleSettings set = imp.defaultSampleSettings;
            if (set.loadType != AudioClipLoadType.DecompressOnLoad)
            {
                set.loadType = AudioClipLoadType.DecompressOnLoad;
                imp.defaultSampleSettings = set;
                imp.SaveAndReimport();
            }
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(src);
            int ch = clip.channels, rate = clip.frequency;
            var all = new float[clip.samples * ch];
            clip.GetData(all, 0);
            int frames = clip.samples;

            float peak = 0f;
            foreach (float v in all) peak = Mathf.Max(peak, Mathf.Abs(v));
            if (peak < 1e-4f) { info = "(file hening, dilewati)"; return clip; }
            // Awal dipotong di -26 dB dari puncak; ekor baru dipotong di -40 dB supaya gaung alaminya tidak hilang.
            float gate = Mathf.Max(0.004f, peak * 0.05f), tail = Mathf.Max(0.002f, peak * 0.01f);
            bool loud(int f, float g) { for (int c = 0; c < ch; c++) if (Mathf.Abs(all[f * ch + c]) > g) return true; return false; }

            bool loop = s.target == Target.Rain;
            int start = 0, end = frames;
            if (!loop)
            {
                while (start < frames - 1 && !loud(start, gate)) start++;
                start = Mathf.Max(0, start - rate / 200);
                while (end > start + 1 && !loud(end - 1, tail)) end--;
                end = Mathf.Min(frames, end + rate / 50);
            }
            end = Mathf.Min(end, start + Mathf.RoundToInt(s.maxLen * rate));
            int n = end - start;

            var o = new float[n * ch];
            double sum = 0; int cnt = 0;
            int fadeIn = loop ? 0 : rate / 300, fadeOut = loop ? 0 : Mathf.Min(n / 3, rate * 3 / 100);
            for (int f = 0; f < n; f++)
            {
                float env = 1f;
                if (f < fadeIn) env = f / (float)fadeIn;
                if (f >= n - fadeOut) env = Mathf.Min(env, (n - f) / (float)fadeOut);
                for (int c = 0; c < ch; c++)
                {
                    float v = all[(start + f) * ch + c] * env;
                    o[f * ch + c] = v;
                    if (Mathf.Abs(v) > gate) { sum += v * v; cnt++; }
                }
            }
            float rms = cnt > 0 ? Mathf.Sqrt((float)(sum / cnt)) : peak;
            float gain = Mathf.Min(s.rms / rms, 0.95f / peak);
            for (int i = 0; i < o.Length; i++) o[i] *= gain;

            string dst = Terpasang + s.file + ".wav";
            ReinPixelArt.WriteWav(dst, o, rate, ch);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
            var di = (AudioImporter)AssetImporter.GetAtPath(dst);
            AudioImporterSampleSettings ds = di.defaultSampleSettings;
            ds.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            ds.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            di.defaultSampleSettings = ds;
            di.SaveAndReimport();

            info = $"{n / (float)rate:0.00}s, keras {rms:0.000}->{rms * gain:0.000}";
            return AssetDatabase.LoadAssetAtPath<AudioClip>(dst);
        }

        /// <summary>Baca SUMBER.txt: baris "nama_slot | link | pembuat | lisensi".</summary>
        private static Dictionary<string, string> ReadSources()
        {
            var d = new Dictionary<string, string>();
            string p = Pilihan + "SUMBER.txt";
            if (!File.Exists(p)) return d;
            foreach (string raw in File.ReadAllLines(p))
            {
                string l = raw.Trim();
                if (l.Length == 0 || l.StartsWith("#")) continue;
                string[] parts = l.Split('|');
                if (parts.Length >= 2 && parts[1].Trim().Length > 0) d[parts[0].Trim()] = l;
            }
            return d;
        }

        private static void WriteGuide()
        {
            var sb = new StringBuilder();
            sb.AppendLine("CARA MENGGANTI SUARA (SFX) REIN");
            sb.AppendLine("================================");
            sb.AppendLine("1. Cari suara yang kamu suka (YouTube \"no copyright sound effect\", Pixabay, Freesound, dll.) dan dengarkan dulu.");
            sb.AppendLine("2. Simpan file ke folder ini dengan NAMA SLOT di bawah, format .wav / .mp3 / .ogg");
            sb.AppendLine("   (mis. lompat.mp3). File .m4a / .webm dari YouTube harus diubah dulu ke .mp3.");
            sb.AppendLine("3. Tulis sumbernya di SUMBER.txt (untuk daftar pustaka & kredit): nama_slot | link | pembuat | lisensi");
            sb.AppendLine("4. Di Unity: menu Rein > Pasang SFX Pilihan. Suara otomatis dipotong & disamakan kerasnya,");
            sb.AppendLine("   hasilnya bisa dicek di LAPORAN.txt. Slot yang tidak kamu isi tetap memakai suara lama.");
            sb.AppendLine("   Tidak perlu potong sendiri, asal bunyi utamanya ada di awal file.");
            sb.AppendLine();
            sb.AppendLine("NAMA SLOT           DIPAKAI SAAT                                     KATA KUNCI PENCARIAN");
            foreach (Slot s in Slots) sb.AppendLine($"{s.file,-19} {s.kapan,-48} {s.cari}");
            File.WriteAllText(Pilihan + "BACA_DULU.txt", sb.ToString());

            string sp = Pilihan + "SUMBER.txt";
            if (!File.Exists(sp))
                File.WriteAllText(sp, "# nama_slot | link | pembuat/channel | lisensi\n# contoh:\n# lompat | https://www.youtube.com/watch?v=xxxx | NamaChannel | bebas dipakai (tertulis di deskripsi video)\n");
        }
    }
}
