using System;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Encounters;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.Units;
using MercHavoc.Plugin.Worlds;

namespace MercHavoc.Plugin.GameMode;

/// <summary>
///     The outfit being played and its company. The company is saved into the outfit's slot when the game saves its own
///     documents (entering and leaving a mission, see <see cref="CompanyAutosave" />), on returning to the title screen,
///     and right after every action that changes it outside a mission: waiting, refits, repairs, installations, renames and
///     settings here, and the actions of <c>OutfitMarket</c>, <c>UnitBay</c>, <c>UnitRepairs</c>, <c>BaseUpgrades</c> and
///     <c>OutfitDebrief</c>.
/// </summary>
/// <remarks>Actions throw <see cref="InvalidOperationException" /> with a player-facing message when not possible.</remarks>
internal static class ActiveOutfit
{
    private const string RatesUnavailable = "The economy rates are unavailable; see the log.";

    private static ILogger _logger = null!;
    private static SlotStore _store = null!;
    private static Slot? _slot;
    private static bool _passing;

    /// <summary>
    ///     Raised after days passed on the outfit's calendar (<see cref="Wait" />, <see cref="WaitUntilNextEvent" />, the days
    ///     an encounter costs), before the company is saved.
    /// </summary>
    public static event Action? DaysPassed;

    /// <summary>Raised after the outfit's settings changed (<see cref="ChangeSetting" />, <see cref="SettingsChanged" />).</summary>
    public static event Action? SettingChanged;

    /// <summary>The outfit's name, or null when no outfit is being played.</summary>
    public static string? Name => _slot?.Metadata.Name;

    /// <summary>The outfit's slot, or null when no outfit is being played.</summary>
    public static SlotId? SlotId => _slot?.Id;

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
        SquadDeployment.ClearReport();
    }

    internal static void Stop()
    {
        _slot = null;
        Company = null;
    }

    /// <summary>
    ///     Writes the company into the outfit's slot and records the slot as played now; does nothing when no outfit is
    ///     being played, and while <see cref="DaysPassed" /> is raised, as the wait saves after it.
    /// </summary>
    public static void Save()
    {
        if (_slot == null || Company == null || _passing)
            return;

        _store.WriteCompany(_slot.Id, Company);
        _logger.Info($"Saved the company of outfit '{_slot.Metadata.Name}' ({Company.Date}, {Company.Funds} Scrip)");
        MarkPlayed(_slot);
    }

    /// <summary>Records the slot as played now; a failure is only logged, as it affects no more than the order of the outfits on the title screen.</summary>
    internal static void MarkPlayed(Slot slot)
    {
        try
        {
            _store.MarkPlayed(slot.Id);
        }
        catch (Exception e)
        {
            _logger.Warn($"Could not update slot '{slot.Id}' metadata: {e.Message}");
        }
    }

    /// <summary>
    ///     Lets <paramref name="days" /> days pass while the outfit waits, completing jobs and installations and charging
    ///     upkeep on the way, and saves the company. They end early with the day an encounter comes up on. Refused while the
    ///     vehicle builder is open. Without <paramref name="encounters" /> none comes up, so all the days pass.
    /// </summary>
    public static CalendarAdvance Wait(int days, bool encounters = true) => days < 1
        ? throw new InvalidOperationException("At least one day must pass.")
        : Pass((_, _) => days, encounters);

    /// <summary>
    ///     Lets days pass until the next event on the outfit's timeline, resolves that day's events and saves the company; no
    ///     encounter comes up. Refused while the vehicle builder is open.
    /// </summary>
    public static CalendarAdvance WaitUntilNextEvent() => Pass((company, upkeep) => company.DaysUntilNextEvent(upkeep), false);

    // Lets the days pass one by one, up to the one an encounter comes up on, and has the rest of the game mode follow, then
    // saves once with all that changed. Refused while an encounter waits for a choice.
    private static CalendarAdvance Pass(Func<Company, UpkeepRates, int> days, bool encounters)
    {
        var company = RunningCompany();
        OutfitEncounters.RequireAnswered();
        RequireBuilderClosed();
        var upkeep = Upkeep();
        WaitingEncounter? met = null;
        var advance = company.AdvanceDaily(days(company, upkeep), upkeep, () => encounters && (met = OutfitEncounters.Roll(company, upkeep)) != null);
        Report(advance);
        OutfitEncounters.Keep(met);
        FollowDays();
        OutfitEncounters.Tell();
        return advance;
    }

    /// <summary>Has the rest of the game mode follow days that passed (<see cref="DaysPassed" />), then saves the company once with all that changed.</summary>
    internal static void FollowDays()
    {
        _passing = true;
        try
        {
            DaysPassed?.Invoke();
        }
        finally
        {
            _passing = false;
            Save();
        }
    }

    /// <summary>
    ///     Refits the unit <paramref name="unitId" /> to <paramref name="loadout" />, charging Scrip and scheduling the
    ///     refit as a job, and saves the company if the unit's loadout changed; a refused refit changes nothing (see
    ///     <see cref="RefitOutcome.Refusal" />).
    /// </summary>
    public static RefitOutcome Refit(int unitId, UnitLoadout loadout)
    {
        var company = RunningCompany();
        var refit = EconomyRates.Refit ?? throw new InvalidOperationException(RatesUnavailable);
        var before = company.Unit(unitId).Loadout;
        var outcome = company.Refit(unitId, loadout, refit);
        if (outcome.Succeeded && !outcome.Unit.Loadout.SameAs(before))
            Save();
        return outcome;
    }

    /// <summary>
    ///     Gives the unit <paramref name="unitId" /> the nickname <paramref name="text" />, or its default name back for an
    ///     empty one (<see cref="UnitNickname" />), and saves the company if its name changed.
    /// </summary>
    public static UnitInstance Rename(int unitId, string? text)
    {
        var company = RunningCompany();
        UnitInstance unit;
        string before;
        try
        {
            before = company.Unit(unitId).Name;
            unit = company.Rename(unitId, text);
        }
        catch (ArgumentException e)
        {
            throw new InvalidOperationException(e.Message);
        }

        if (unit.Name != before)
        {
            _logger.Info($"Renamed unit #{unit.Id} from '{before}' to '{unit.Name}'");
            Save();
        }

        return unit;
    }

    /// <summary>
    ///     Sets the outfit's setting <paramref name="id" /> to <paramref name="text" /> (<see cref="SettingCatalog.Set" />)
    ///     and saves the company; returns the setting.
    /// </summary>
    public static SettingDefinition ChangeSetting(string id, string text)
    {
        var company = RunningCompany();
        var catalog = OutfitSettingsContent.Catalog;
        if (catalog.Set(company.Settings, id, text) is { } problem)
            throw new InvalidOperationException(problem);

        SettingsChanged();
        return catalog.Find(id)!;
    }

    /// <summary>
    ///     Saves the company after its settings were set in place (<see cref="SettingCatalog.Set" />) and raises
    ///     <see cref="SettingChanged" />.
    /// </summary>
    public static void SettingsChanged()
    {
        var company = RunningCompany();
        _logger.Info($"The outfit's settings are {string.Join(", ", company.Settings.Values.Select(value => $"{value.Key}={value.Value}"))}");
        Save();
        SettingChanged?.Invoke();
    }

    /// <summary>
    ///     Repairs the unit <paramref name="unitId" />, charging Scrip, scheduling the repair as a job and saving the
    ///     company; a refused repair changes nothing (see <see cref="RepairOutcome.Refusal" />).
    /// </summary>
    public static RepairOutcome Repair(int unitId)
    {
        var company = RunningCompany();
        var repair = UnitRepairs.Rates ?? throw new InvalidOperationException(RatesUnavailable);
        RepairOutcome outcome;
        try
        {
            outcome = company.Repair(unitId, repair, OutfitMarket.ItemPrice);
        }
        catch (ArgumentException e)
        {
            throw new InvalidOperationException(e.Message);
        }

        if (outcome.Succeeded)
            Save();
        return outcome;
    }

    /// <summary>
    ///     Installs the entry <paramref name="entryId" /> in the section <paramref name="sectionId" /> of the base, charging
    ///     Scrip and putting the section in work, and saves the company; a refused installation changes nothing (see
    ///     <see cref="InstallOutcome.Refusal" />).
    /// </summary>
    public static InstallOutcome Install(string sectionId, string entryId)
    {
        var company = RunningCompany();
        InstallOutcome outcome;
        try
        {
            outcome = company.Install(sectionId, entryId);
        }
        catch (ArgumentException e)
        {
            throw new InvalidOperationException(e.Message);
        }

        if (outcome.Succeeded)
            Save();
        return outcome;
    }

    /// <summary>
    ///     Repairs the damaged section <paramref name="sectionId" /> of the base, charging Scrip and putting it in work, and
    ///     saves the company; a refused repair changes nothing (see <see cref="SectionRepairOutcome.Refusal" />).
    /// </summary>
    public static SectionRepairOutcome RepairSection(string sectionId)
    {
        var company = RunningCompany();
        SectionRepairOutcome outcome;
        try
        {
            outcome = company.RepairSection(sectionId);
        }
        catch (ArgumentException e)
        {
            throw new InvalidOperationException(e.Message);
        }

        if (outcome.Succeeded)
            Save();
        return outcome;
    }

    /// <summary>
    ///     Takes the section <paramref name="sectionId" /> of the base down a level, or its module out, and saves the company;
    ///     a refusal changes nothing (see <see cref="Core.Bases.TakeDown.Refusal" />).
    /// </summary>
    public static TakeDown TakeDown(string sectionId)
    {
        var company = RunningCompany();
        TakeDown takeDown;
        try
        {
            takeDown = company.TakeDown(sectionId);
        }
        catch (ArgumentException e)
        {
            throw new InvalidOperationException(e.Message);
        }

        if (takeDown.Succeeded)
            Save();
        return takeDown;
    }

    /// <summary>The active outfit's company; throws with a player-facing message without one or once the outfit has ended.</summary>
    internal static Company RunningCompany()
    {
        var company = Company ?? throw new InvalidOperationException("No outfit is being played.");
        if (company.End != null)
            throw new InvalidOperationException($"The outfit has ended. {Slot.Describe(company.End)}.");
        return company;
    }

    /// <summary>
    ///     Refuses while the vehicle builder is open: what it fitted is the active unit's pending refit, charged and scheduled
    ///     only when the builder closes, so no days pass before then.
    /// </summary>
    internal static void RequireBuilderClosed()
    {
        if (UnitBay.IsAvailable && BuilderPanel.IsOpen())
            throw new InvalidOperationException("Close the vehicle builder first: its refit is applied when it closes.");
    }

    private static UpkeepRates Upkeep() => EconomyRates.Upkeep ?? throw new InvalidOperationException(RatesUnavailable);

    private static void Report(CalendarAdvance advance)
    {
        foreach (var job in advance.Completed)
            _logger.Info($"Outfit '{Name}', {job.Completes}: job on unit {Company!.Unit(job.UnitId)} done");
        foreach (var done in advance.Installed)
            _logger.Info($"Outfit '{Name}', {done.Date}: {BaseUpgrades.Describe(done)}");
        foreach (var charge in advance.Charges)
            _logger.Info($"Outfit '{Name}', {charge.Date}: {charge.Description} ({charge.Amount} Scrip)");
        if (advance.WentBankrupt)
            _logger.Warn($"Outfit '{Name}' went bankrupt on {advance.To} with {Company!.Funds} Scrip");
    }

    private static string Describe()
    {
        var company = Company;
        if (company == null)
            return "none";

        var ended = company.End == null ? "" : $", {Slot.Describe(company.End)}";
        return $"scenario {company.ScenarioId}, {company.Date}, {company.Funds} Scrip, " +
               $"{company.Units.Count} units, " +
               $"{company.Stock.Items.Sum(item => item.Count)} items in stock, {company.Ledger.Entries.Count} ledger entries, " +
               $"jobs [{string.Join(", ", company.Timeline.Jobs.Select(job => $"unit #{job.UnitId} until day {job.Completes.Day}"))}], " +
               $"base [{string.Join(", ", company.Base.Fitted.Select(entry => $"{entry.Key} {entry.Value}"))}], " +
               $"damaged [{string.Join(", ", company.Base.Damaged)}], " +
               $"in work [{string.Join(", ", company.Base.Installations.Select(work => $"{work.SectionId} {work.EntryId ?? "repair"} until day {work.Completes.Day}"))}], " +
               $"squad limit {company.SquadLimit}, berths {company.Base.Berths}{ended}";
    }
}
