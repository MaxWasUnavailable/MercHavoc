using System.Linq;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Derived;

/// <summary>How a chassis moves, by the game's move controller.</summary>
public enum MovementClass
{
    /// <summary>Legs or hover: the walker controller.</summary>
    Walker,

    /// <summary>Tracks.</summary>
    Tracked,

    /// <summary>Wheels.</summary>
    Wheeled,

    /// <summary>Anything else, or unknown.</summary>
    Other
}

/// <summary>The plain stats of a chassis that its derived content is worked out from.</summary>
/// <param name="Guid">The game's identifier for the chassis.</param>
/// <param name="Name">The chassis's display name.</param>
/// <param name="Movement">How it moves.</param>
/// <param name="Health">Its pooled health.</param>
/// <param name="Armor">Its pooled armor.</param>
/// <param name="Mounts">Its weapon and module mounts.</param>
public sealed record ChassisProfile(string Guid, string Name, MovementClass Movement, int Health, int Armor, ChassisMounts Mounts)
{
    /// <summary>Pooled health and armor.</summary>
    public int Pool => Health + Armor;

    /// <summary>The number of module slots over all module mounts: what the chassis can carry besides weapons.</summary>
    public int ModuleSlots => Mounts.Modules.Sum(mount => mount.Slots);
}
