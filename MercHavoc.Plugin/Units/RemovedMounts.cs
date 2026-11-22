using System.Collections.Generic;
using System.Linq;
using ManagerData;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     Weapon mounts a variant removed, as the game's vehicle data has them: a unit's own copy of the chassis
///     (<see cref="UnitVehicles" />) gives a removed mount no sizes and no types, so the game's builder drops anything on it
///     (<c>LoadoutItemSelectionManager.CheckValidSelections</c>) and <c>P_WeaponSpawner</c> spawns nothing there. The
///     mount's spawner stays on the prefab, so weapon mount indexes and weapon sections don't change. Chassis data never
///     has removed mounts, so a vehicle outside merc mode never matches.
/// </summary>
internal static class RemovedMounts
{
    /// <summary>True if <paramref name="mount" /> is removed: it takes no size or no type.</summary>
    public static bool IsRemoved(EquipmentMount? mount) =>
        mount != null && ((mount.AllowedSizes?.Count ?? 0) == 0 || (mount.AllowedTypes?.Count(type => type != null) ?? 0) == 0);

    /// <summary>True if the weapon mount <paramref name="mount" /> of <paramref name="vehicle" /> is removed.</summary>
    public static bool IsRemoved(VehicleItemData? vehicle, int mount)
    {
        var mounts = vehicle == null ? null : vehicle.WeaponMounts;
        return mounts != null && mount >= 0 && mount < mounts.Count && IsRemoved(mounts[mount]);
    }

    /// <summary>The weapon mounts of <paramref name="vehicle" /> that aren't removed.</summary>
    public static int Remaining(VehicleItemData vehicle) => (vehicle.WeaponMounts ?? []).Count(mount => mount != null && !IsRemoved(mount));

    /// <summary>Takes the removed weapon mounts of <paramref name="vehicle" /> out of <paramref name="groups" />; the groups stay, in order.</summary>
    public static void Strip(IEnumerable<PlayerLoadoutData.WeaponGroup>? groups, VehicleItemData? vehicle)
    {
        if (groups == null || vehicle == null)
            return;
        foreach (var group in groups)
            group?.Weapons?.RemoveAll(mount => IsRemoved(vehicle, mount));
    }
}
