using MercHavoc.Common.Requirements;
using UI.Hud;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     A support's row of the mission HUD while its strike runs: it counts the strike down as the game does and hides once
///     the last shell has landed. The rearming and readying that the row schedules as its support is used are cancelled.
/// </summary>
[RequiresMember(typeof(HudSupportRowHandler), nameof(HudSupportRowHandler._index))]
internal sealed class SpentSupportRow : MonoBehaviour
{
    private HudSupportRowHandler _row = null!;
    private float _until;

    /// <summary>Follows the rows of the support in <paramref name="slot" />, whose last shell lands <paramref name="seconds" /> from now.</summary>
    public static void Follow(int slot, float seconds)
    {
        foreach (var row in FindObjectsByType<HudSupportRowHandler>(FindObjectsSortMode.None))
        {
            if (row._index != slot)
                continue;
            var spent = row.gameObject.AddComponent<SpentSupportRow>();
            spent._row = row;
            spent._until = Time.time + seconds;
        }
    }

    private void LateUpdate()
    {
        _row.CancelInvoke();
        if (Time.time >= _until)
            gameObject.SetActive(false);
    }
}
