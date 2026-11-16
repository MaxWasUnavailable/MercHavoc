using System;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     The game's elimination score of an enemy-side player vehicle, on the scale of the HIVE units' (1 to 8): one point
///     per <see cref="HealthPerPoint" /> of its pooled health and armor, rounded up, at least 1 and at most <see cref="Max" />.
/// </summary>
public static class EnemyVehicleScore
{
    /// <summary>The highest score a HIVE unit gives (the Auger, the Scavengers and the Armed Response).</summary>
    public const int Max = 8;

    /// <summary>The pooled health and armor worth one point.</summary>
    public const double HealthPerPoint = 300;

    /// <summary>The score of a vehicle with <paramref name="maxHealth" /> and <paramref name="maxArmor" />.</summary>
    public static int Of(double maxHealth, double maxArmor) =>
        (int)Math.Min(Max, Math.Max(1, Math.Ceiling((maxHealth + maxArmor) / HealthPerPoint)));
}
