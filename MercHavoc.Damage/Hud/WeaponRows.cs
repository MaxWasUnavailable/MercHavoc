using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MercHavoc.Damage.Hud;

/// <summary>
///     The mission HUD's weapon rows (<see cref="HudWeaponGroupRowHandler" />, one per weapon mount). The HUD may build
///     or rebuild them after the vehicle spawns, so <see cref="DamageRuntime" /> keeps marking the rows of destroyed
///     sections. The HUD is searched only while a mount has no marked row.
/// </summary>
internal static class WeaponRows
{
    private const string DestroyedAmmo = "X";
    private const float DestroyedAlpha = 0.35f;

    private static readonly List<HudWeaponGroupRowHandler> Marked = [];

    /// <summary>Marks the rows of <paramref name="mountIds" /> destroyed: no ammo, an X for the count, faded. Returns the number of rows newly marked.</summary>
    public static int MarkDestroyed(IReadOnlyCollection<int> mountIds)
    {
        Marked.RemoveAll(row => row == null);
        if (mountIds.All(id => Marked.Any(row => row._weaponId == id)))
            return 0;

        var marked = 0;
        foreach (var row in Object.FindObjectsByType<HudWeaponGroupRowHandler>(FindObjectsSortMode.None).Where(row => mountIds.Contains(row._weaponId)))
        {
            var group = row.GetComponent<CanvasGroup>();
            if (group != null && Mathf.Approximately(group.alpha, DestroyedAlpha))
                continue;

            row._currentAmmo = 0;
            if (row._ammoText != null)
                row._ammoText.text = DestroyedAmmo;
            if (group == null)
                group = row.gameObject.AddComponent<CanvasGroup>();
            group.alpha = DestroyedAlpha;
            Marked.Add(row);
            marked++;
        }

        return marked;
    }
}
