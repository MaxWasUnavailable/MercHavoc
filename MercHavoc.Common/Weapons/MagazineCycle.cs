using System;

namespace MercHavoc.Common.Weapons;

/// <summary>A weapon's cycle of firing its magazine out and reloading it.</summary>
public static class MagazineCycle
{
    /// <summary>
    ///     The shots per second of a weapon held on fire: a magazine of <paramref name="rounds" /> fired
    ///     <paramref name="roundsPerShot" /> at a time, a shot every <paramref name="interval" /> seconds, then a reload of
    ///     <paramref name="reload" /> seconds; over the first seconds from a full magazine when <paramref name="within" /> that many.
    /// </summary>
    public static float ShotsPerSecond(int rounds, int roundsPerShot, float interval, float reload, float within = float.PositiveInfinity)
    {
        var shots = Math.Max(1, (rounds + roundsPerShot - 1) / roundsPerShot);
        var cycle = (shots - 1) * interval + Math.Max(interval, reload);
        return cycle <= 0f ? 0f : shots / Math.Min(cycle, Math.Max(within, shots * interval));
    }
}
