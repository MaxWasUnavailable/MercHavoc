using System.Linq;
using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>The mission HUD's kill feed (<see cref="HudCombatLogHandler" />).</summary>
[Feature(EnemyVehicles.FeatureName)]
[RequiresMember(typeof(HudCombatLogHandler), nameof(HudCombatLogHandler.HandleCoreDestroyed))]
internal static class KillFeed
{
    /// <summary>Shows "[<paramref name="name" />] Destroyed", as for a core.</summary>
    public static void Show(string name)
    {
        foreach (var feed in Object.FindObjectsByType<HudCombatLogHandler>(FindObjectsSortMode.None).Where(f => f.isActiveAndEnabled))
            feed.HandleCoreDestroyed(name);
    }
}
