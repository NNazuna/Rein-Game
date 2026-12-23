using Rein.Player;
using UnityEngine;

namespace Rein.Level
{
    /// <summary>
    /// Duri. Seperti Celeste, duri hanya membunuh jika player bergerak KE ARAH duri
    /// (mis. duri menghadap atas tidak membunuh player yang sedang melompat ke atas melewatinya).
    /// Butuh trigger collider.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Spikes : MonoBehaviour, IPlayerContact
    {
        public enum Direction { Up, Down, Left, Right }

        [SerializeField] private Direction direction = Direction.Up;

        private Vector2 Outward => direction switch
        {
            Direction.Down => Vector2.down,
            Direction.Left => Vector2.left,
            Direction.Right => Vector2.right,
            _ => Vector2.up,
        };

        public void OnPlayerContact(PlayerController player)
        {
            if (Vector2.Dot(player.Speed, Outward) <= 0f) player.Die();
        }

        private void Reset() => GetComponent<Collider2D>().isTrigger = true;
    }
}
