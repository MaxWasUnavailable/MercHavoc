using System;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.Scenarios;

namespace MercHavoc.Plugin.GameMode;

/// <summary>
///     The outfit being played and its company. The company is saved into the outfit's slot when the game saves its own
///     documents (entering and leaving a mission, see <see cref="CompanyAutosave" />), on returning to the title screen,
///     and as soon as the outfit goes bankrupt.
/// </summary>
/// <remarks>Actions throw <see cref="InvalidOperationException" /> with a player-facing message when not possible.</remarks>
internal static class ActiveOutfit
{
    private static ILogger _logger = null!;
    private static SlotStore _store = null!;
    private static Slot? _slot;

    /// <summary>The outfit's name, or null when no outfit is being played.</summary>
    public static string? Name => _slot?.Metadata.Name;

    /// <summary>The outfit's company, or null when no outfit is being played.</summary>
    public static Company? Company { get; private set; }

    internal static void Initialize(ILogger logger, SlotStore store)
    {
        _logger = logger;
        _store = store;
        DebugState.Register("outfit-company", Describe);
    }

    internal static void Start(Slot slot, Company company)
    {
        _slot = slot;
        Company = company;
    }

    internal static void Stop()
    {
        _slot = null;
        Company = null;
    }

    /// <summary>Writes the company into the outfit's slot; does nothing when no outfit is being played.</summary>
    public static void Save()
    {
        if (_slot == null || Company == null)
            return;

        _store.WriteCompany(_slot.Id, Company);
        _logger.Info($"Saved the company of outfit '{_slot.Metadata.Name}' ({Company.Date}, {Company.Funds} Scrip)");
    }

    /// <summary>Lets <paramref name="days" /> days pass while the outfit waits, charging upkeep on month rollovers.</summary>
    public static CalendarAdvance Wait(int days)
    {
        var company = Company ?? throw new InvalidOperationException("No outfit is being played.");
        if (company.End != null)
            throw new InvalidOperationException($"The outfit has ended. {Slot.Describe(company.End)}.");
        if (days < 1)
            throw new InvalidOperationException("At least one day must pass.");
        var upkeep = EconomyRates.Upkeep ?? throw new InvalidOperationException("The economy rates are unavailable; see the log.");

        var advance = company.Advance(days, upkeep);
        foreach (var charge in advance.Charges)
            _logger.Info($"Outfit '{Name}', {charge.Date}: {charge.Description} ({charge.Amount} Scrip)");
        if (advance.WentBankrupt)
        {
            _logger.Warn($"Outfit '{Name}' went bankrupt on {advance.To} with {company.Funds} Scrip");
            Save();
        }

        return advance;
    }

    private static string Describe()
    {
        var company = Company;
        if (company == null)
            return "none";

        var ended = company.End == null ? "" : $", {Slot.Describe(company.End)}";
        return $"scenario {company.ScenarioId}, {company.Date}, {company.Funds} Scrip, " +
               $"{StartingScenarios.DescribeContents(company.Units, company.Gear)}, {company.Ledger.Entries.Count} ledger entries{ended}";
    }
}
