using System;
using System.Collections.Generic;
using System.Globalization;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Tips;

/// <summary>The numbers of other content files that tips can name.</summary>
public static class TipNumbers
{
    /// <summary>The numbers by placeholder, as a tip shows them; those of rules that couldn't be loaded (null) are left out.</summary>
    public static IReadOnlyDictionary<string, string?> Of(RefitRates? refit, DebriefRules? debrief, PilotRules? pilots, BoardRules? board)
    {
        var numbers = new Dictionary<string, string?>();
        if (board != null)
            numbers["renewDays"] = Formats.Days(board.RenewDays);
        if (refit != null)
            numbers["refitDays"] = Formats.Days(refit.Days);
        if (debrief != null)
        {
            numbers["piecesPerChassis"] = debrief.Salvage.PiecesPerChassis.ToString(CultureInfo.InvariantCulture);
            numbers["sectionItemLoss"] = Percent(1 - debrief.Losses.SectionItemSurvival);
            numbers["recoveryCompleted"] = Percent(debrief.Losses.RecoveryChanceCompleted);
            numbers["recoveryFailed"] = Percent(debrief.Losses.RecoveryChanceFailed);
        }

        if (pilots != null)
        {
            numbers["killedCompleted"] = Percent(pilots.KilledInCompleted);
            numbers["killedFailed"] = Percent(pilots.KilledInFailed);
        }

        return numbers;
    }

    private static string Percent(double share) => $"{Math.Round(share * 100).ToString(CultureInfo.InvariantCulture)}%";
}
