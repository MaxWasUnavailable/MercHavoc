using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Derived;

/// <summary>
///     The rules that classify a chassis without content of its own: its tier from pooled health and armor, its roles
///     from how it moves and what it mounts, and its threat from its price. The bands are fitted to the vanilla chassis
///     list of plan 14.
/// </summary>
public static class DerivedRules
{
    /// <summary>Highest pooled health and armor of tiers 1, 2 and 3; a chassis above the last is tier 4.</summary>
    public static readonly IReadOnlyList<int> TierCeilings = [360, 575, 1750];

    /// <summary>Weapon mounts from which a chassis is fire support.</summary>
    public const int FireSupportMounts = 5;

    /// <summary>Rocket mounts, which take nothing but rockets, from which a chassis is fire support.</summary>
    public const int FireSupportRocketMounts = 2;

    /// <summary>Module slots from which a chassis carries cargo, which makes it a transport.</summary>
    public const int TransportSlots = 6;

    /// <summary>Weapon mounts a transport has at most; a chassis with more is armed first.</summary>
    public const int TransportMaxMounts = 2;

    /// <summary>The price that one point of threat stands for.</summary>
    public const int PricePerThreat = 2000;

    /// <summary>The item type of the rockets a rocket mount takes.</summary>
    public const string RocketType = "Rocket";

    /// <summary>The tier (1 to 4) of a chassis with <paramref name="pool" /> pooled health and armor.</summary>
    public static int Tier(int pool) => TierCeilings.Count(ceiling => pool > ceiling) + 1;

    /// <summary>The threat of something priced <paramref name="price" />: its price over <see cref="PricePerThreat" />, at least 1.</summary>
    public static int Threat(int price) => Math.Max(1, (int)Math.Round(price / (double)PricePerThreat, MidpointRounding.AwayFromZero));

    /// <summary>
    ///     The roles of <paramref name="chassis" /> (names as <c>UnitRoles</c>), at least one: a wheeled chassis of tier 1 or
    ///     2 is a scout and a technical, and a light one a scout; one that carries cargo and mounts little is a transport;
    ///     one with many weapon mounts or several rocket mounts is fire support; a heavy one is a line unit and, armed
    ///     with several mounts, an assault unit. A chassis that none of this fits is a line unit.
    /// </summary>
    public static IReadOnlyList<string> Roles(ChassisProfile chassis)
    {
        var tier = Tier(chassis.Pool);
        var mounts = chassis.Mounts.Weapons;
        var rocketMounts = mounts.Count(mount => mount.Types.Count > 0 && mount.Types.All(type => string.Equals(type, RocketType, StringComparison.OrdinalIgnoreCase)));
        var wheeledLight = chassis.Movement == MovementClass.Wheeled && tier <= 2;
        var roles = new List<string>();
        if (wheeledLight || tier == 1)
            roles.Add("scout");
        if (wheeledLight)
            roles.Add("technical");
        if (chassis.ModuleSlots >= TransportSlots && mounts.Count <= TransportMaxMounts)
            roles.Add("transport");
        if (mounts.Count >= FireSupportMounts || rocketMounts >= FireSupportRocketMounts)
            roles.Add("fire-support");
        if (tier >= 3)
            roles.Add("line");
        if (tier >= 3 && mounts.Count >= 2)
            roles.Add("assault");
        if (roles.Count == 0)
            roles.Add("line");
        return roles;
    }
}
