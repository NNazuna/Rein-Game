using Rein.Player;

namespace Rein.Level
{
    /// <summary>
    /// Dipanggil oleh <see cref="PlayerController"/> setiap langkah fisika selama
    /// hitbox player menyentuh trigger collider milik komponen ini.
    /// </summary>
    public interface IPlayerContact
    {
        void OnPlayerContact(PlayerController player);
    }

    /// <summary>Sumber sinyal untuk <see cref="Door"/> (pelat tekan, fragmen kenangan, ...).</summary>
    public interface ISwitchSource
    {
        bool IsActive { get; }
    }
}
