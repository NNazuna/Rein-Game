using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Penanda lantai licin (es / papan basah): Rein sulit mempercepat dan sulit berhenti
    /// saat berdiri di atasnya, jadi mudah tergelincir. Dalam cerita melambangkan ruminasi,
    /// pikiran yang terus berputar tanpa ujung.
    /// Pasang pada GameObject yang memiliki collider padat (mis. Tilemap "Licin").
    /// </summary>
    public class Icy : MonoBehaviour
    {
        [Tooltip("Pengali percepatan & pengereman di atas permukaan ini (1 = normal, makin kecil makin licin).")]
        [Range(0.02f, 1f)] public float traction = 0.25f;
    }
}
