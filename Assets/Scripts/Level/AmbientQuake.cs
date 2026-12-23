using Rein.Core;
using Rein.Story;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Guncangan kecil berkala di sebuah room (kamera bergetar, debu jatuh dari langit-langit, bunyi runtuhan) untuk
    /// memberi tekanan waktu pada room teka-teki tanpa menambah rintangan yang bisa membunuh. Dipakai di Kolam Candi:
    /// setelah gerbang tertutup, candi terus bergetar sampai Rein keluar. Aktif hanya selama Rein berada di room ini,
    /// flag mulai sudah ada, dan flag selesai belum ada.
    /// </summary>
    public class AmbientQuake : MonoBehaviour
    {
        [Tooltip("Flag yang harus ada agar guncangan mulai (kosong = langsung aktif).")]
        [SerializeField] private string startFlag = "done:b1_runtuh";
        [Tooltip("Flag yang menghentikan guncangan (misalnya adegan kolam selesai).")]
        [SerializeField] private string stopFlag = "done:b1_kolam";
        [SerializeField] private float minInterval = 4f;
        [SerializeField] private float maxInterval = 7f;
        [SerializeField] private float shakeDuration = 0.35f;
        [SerializeField] private float shakeMagnitude = 0.18f;

        private Room room;
        private float timer;

        private void Awake()
        {
            room = GetComponentInParent<Room>();
            timer = Random.Range(minInterval, maxInterval);
        }

        private void Update()
        {
            if (room == null || Room.Current != room || GameFlow.MenuOpen || CutscenePlayer.Playing) return;
            if (!string.IsNullOrEmpty(startFlag) && !StoryManager.HasFlag(startFlag)) return;
            if (!string.IsNullOrEmpty(stopFlag) && StoryManager.HasFlag(stopFlag)) return;

            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = Random.Range(minInterval, maxInterval);

            GameFx.CameraShake(shakeDuration, shakeMagnitude, Vector2.zero);
            GameAudio.Play("crumble", 0.35f, Random.Range(0.8f, 0.95f));
            Rect b = room.Bounds;
            for (int i = 0; i < 3; i++)
            {
                var p = new Vector2(Random.Range(b.xMin + 2f, b.xMax - 2f), b.yMax - 2f);
                GameFx.Burst(p, GameFx.Dust, 6, 1.5f, 1.2f, 0.15f, 6f);
            }
        }
    }
}
