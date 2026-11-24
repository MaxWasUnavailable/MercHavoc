using System.Linq;
using Combat;

namespace MercHavoc.Common.Weapons;

/// <summary>How a weapon takes rounds from its magazine.</summary>
public static class WeaponRounds
{
    /// <summary>True if the weapon takes a round per projectile of a salvo rather than one per shot.</summary>
    public static bool TakesOnePerProjectile(ProjectileWeaponHandler weapon) =>
        Enumerable.Range(0, weapon.OnProjectileSpawn.GetPersistentEventCount())
            .Any(listener => weapon.OnProjectileSpawn.GetPersistentMethodName(listener) == nameof(PlayerWeaponHandler.ConsumeAmmo));
}
