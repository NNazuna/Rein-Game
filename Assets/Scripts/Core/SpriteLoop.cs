using UnityEngine;

namespace Rein.Core
{
    /// <summary>
    /// Animasi sederhana: memutar daftar sprite berulang (mis. NPC bernapas/diam).
    /// Pasang di objek yang punya SpriteRenderer dan isi Frames di Inspector.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteLoop : MonoBehaviour
    {
        [SerializeField] private Sprite[] frames;
        [SerializeField] private float fps = 2.5f;
        [Tooltip("Geser awal animasi supaya beberapa NPC tidak bergerak serempak.")]
        [SerializeField] private float timeOffset;

        private SpriteRenderer render;

        private void Awake() => render = GetComponent<SpriteRenderer>();

        private void Update()
        {
            if (frames == null || frames.Length == 0) return;
            int i = Mathf.FloorToInt((Time.time + timeOffset) * fps) % frames.Length;
            if (frames[i] != null) render.sprite = frames[i];
        }
    }
}
