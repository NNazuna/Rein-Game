using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Membuat gumpalan kabut terasa hidup: perlahan mengembang-mengempis dan bergoyang sedikit ke samping.
    /// Hanya mengubah skala dan geseran gambar anak, jadi aman dipakai bersama pengatur kabut lain
    /// (<c>FogLayer</c>, <c>ChaseFog</c>) yang mengatur posisi dan kepekatan.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class FogPuff : MonoBehaviour
    {
        [Tooltip("Besar kembang-kempis (0.06 = ±6%).")]
        [SerializeField, Range(0f, 0.3f)] private float breathe = 0.06f;
        [Tooltip("Lama satu kali kembang-kempis (detik).")]
        [SerializeField] private float period = 7f;

        private Vector3 baseScale;
        private float phase;

        private void Awake()
        {
            baseScale = transform.localScale;
            // Fase berbeda tiap gumpalan (dari posisinya) supaya tidak bergerak serempak.
            Vector3 p = transform.position;
            phase = Mathf.Repeat(p.x * 0.37f + p.y * 0.71f, 1f) * Mathf.PI * 2f;
        }

        private void Update()
        {
            float t = Time.time * Mathf.PI * 2f / Mathf.Max(0.5f, period) + phase;
            float k = 1f + breathe * Mathf.Sin(t);
            float j = 1f + breathe * 0.6f * Mathf.Sin(t * 0.7f + 1.3f);
            transform.localScale = new Vector3(baseScale.x * k, baseScale.y * j, baseScale.z);
        }
    }
}
