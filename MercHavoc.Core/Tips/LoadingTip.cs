using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Tips;

/// <summary>A tip of the loading screen: a text of the mod's own, or one of the game's tips.</summary>
/// <param name="Text">The text shown; null for one of the game's.</param>
/// <param name="GameTip">The asset name of one of the game's tips; null for a text of the mod's own.</param>
/// <param name="When">The contracts whose mission it can show before; without conditions, it can show on every load.</param>
/// <param name="Weight">Its weight in the draw, at least 1.</param>
public sealed record LoadingTip(string? Text, string? GameTip, BriefingCondition When, int Weight)
{
    /// <summary>True if it can show while the mission of <paramref name="contract" /> loads, or on a load without a contract (null).</summary>
    public bool Fits(Contract? contract, ContractContent content) =>
        When.Count == 0 || (contract != null && When.Matches(BriefingCondition.Facts(contract, content), contract.Difficulty));
}

/// <summary>Draws the loading screen's tips by weight from those that fit the load, never the same one twice in a row while another fits.</summary>
public sealed class TipPicker(IReadOnlyList<LoadingTip> tips, SeededRandom random)
{
    private LoadingTip? _last;

    /// <summary>
    ///     The next tip while the mission of <paramref name="contract" /> loads, or on a load without a contract (null); null
    ///     if none fits. The kinds of its factions come from <paramref name="content" />.
    /// </summary>
    public LoadingTip? Next(Contract? contract, ContractContent content)
    {
        var fitting = tips.Where(tip => tip.Fits(contract, content)).ToList();
        if (fitting.Count == 0)
            return null;
        if (fitting.Count > 1 && _last != null)
            fitting.Remove(_last);
        return _last = random.PickWeighted(fitting, tip => tip.Weight);
    }
}
