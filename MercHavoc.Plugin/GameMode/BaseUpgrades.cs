using System;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.UI;

namespace MercHavoc.Plugin.GameMode;

/// <summary>The upgrades of the active outfit's base, for the menu tabs and the debug channel.</summary>
/// <remarks>Actions throw <see cref="InvalidOperationException" /> with a player-facing message when not possible.</remarks>
internal static class BaseUpgrades
{
    /// <summary>
    ///     Installs the entry <paramref name="entryId" /> in the section <paramref name="sectionId" /> and saves the company; a
    ///     refused installation throws with the reason.
    /// </summary>
    public static InstallOutcome Install(string sectionId, string entryId)
    {
        var outcome = ActiveOutfit.Install(sectionId, entryId);
        var company = ActiveOutfit.Company!;
        if (!outcome.Succeeded)
            throw new InvalidOperationException(Refusal(company, outcome));

        MercHavocPlugin.Log.Info($"Installing {outcome.Section.Id} {outcome.Entry.Id} for {outcome.Cost} Scrip, " +
                                 (outcome.Installation is { } work ? $"in work until day {work.Completes.Day}" : "fitted at once"));
        return outcome;
    }

    /// <summary>
    ///     Takes the section <paramref name="sectionId" /> down a level, or its module out, and saves the company; a refusal
    ///     throws with the reason.
    /// </summary>
    public static TakeDown TakeDown(string sectionId)
    {
        var takeDown = ActiveOutfit.TakeDown(sectionId);
        if (!takeDown.Succeeded)
            throw new InvalidOperationException(takeDown.Refusal == TakeDownRefusal.SectionInWork
                ? InWork(ActiveOutfit.Company!, takeDown.Section)
                : $"{takeDown.Section.Label}: nothing to take down.");

        MercHavocPlugin.Log.Info($"Took {takeDown.Section.Id} {takeDown.Taken!.Id} down to {takeDown.Left?.Id ?? "nothing"}");
        return takeDown;
    }

    /// <summary>
    ///     Fits the entry <paramref name="entryId" /> in the section <paramref name="sectionId" /> at once and for free,
    ///     whatever is fitted there, ends the section's work and saves the company; a development aid.
    /// </summary>
    public static void Fit(string sectionId, string entryId)
    {
        var company = ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");
        try
        {
            company.Fit(sectionId, entryId);
        }
        catch (ArgumentException e)
        {
            throw new InvalidOperationException(e.Message);
        }

        MercHavocPlugin.Log.Info($"Fitted {sectionId} {entryId} at once");
        ActiveOutfit.Save();
    }

    private static string Refusal(Company company, InstallOutcome outcome) => outcome.Refusal switch
    {
        InstallRefusal.AlreadyFitted => $"{outcome.Entry.Label}: already fitted.",
        InstallRefusal.SectionInWork => InWork(company, outcome.Section),
        InstallRefusal.NotTheNextLevel => $"{outcome.Entry.Label}: not the next level.",
        InstallRefusal.InsufficientFunds => $"{outcome.Entry.Label}: {MercText.Scrip(outcome.Cost)}; funds {MercText.Scrip(company.Funds)}.",
        _ => $"{outcome.Entry.Label}: installation refused."
    };

    private static string InWork(Company company, BaseSection section) =>
        $"{section.Label} in work until {MercText.Date(company.Base.InstallationIn(section.Id)!.Completes)}.";
}
