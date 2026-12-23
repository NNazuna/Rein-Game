using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Penanda permukaan licin: tetap padat, tetapi tidak bisa dipanjat,
    /// tidak bisa wall slide, dan tidak bisa dipakai wall jump.
    /// Pasang pada GameObject yang memiliki collider padat (mis. Tilemap "Slippery").
    /// </summary>
    public class NonClimbable : MonoBehaviour
    {
    }
}
