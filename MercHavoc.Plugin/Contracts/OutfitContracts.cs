using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.Units;
using UnityEngine.SceneManagement;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The active outfit's contracts (<see cref="ContractsDocument.FileName" /> in its slot): the board, offering a
///     contract for the squad selection, accepting it with the chosen squad and launching its mission, and settling it
///     into the company once the mission is over. The document is
///     written on every change.
/// </summary>
/// <remarks>
///     <para>
///         How a mission ended is written to the contracts document before its end screen shows it (<see cref="Conclude" />).
///         A settlement is written there too and then applied to the company: its debrief
///         (<see cref="OutfitDebrief.Resolve" />), then the ledger entry referencing the contract
///         (<see cref="ContractBook.ApplyLastTo" />). Whenever the contracts are used, and when the main game menu loads,
///         they are reconciled with the company: a settled contract the company lacks is applied, and a contract still
///         accepted with no mission running is settled by how its mission ended, or as abandoned if the game was closed
///         during it.
///     </para>
///     <para>Actions throw <see cref="InvalidOperationException" /> with a player-facing message when not possible.</para>
/// </remarks>
internal static class OutfitContracts
{
    private static ILogger _logger = null!;
    private static SlotStore _store = null!;
    private static ContractBook? _book;
    private static Company? _bookCompany;
    private static bool _reconciling;

    internal static void Initialize(ILogger logger, SlotStore store)
    {
        _logger = logger;
        _store = store;
        DebugState.Register("outfit-contracts", Describe);
        SceneManager.sceneLoaded += (scene, _) =>
        {
            if (scene.name == SessionFlow.HubScene && ActiveOutfit.Company != null)
                ReconcileQuietly();
        };
    }

    /// <summary>The active outfit's contracts, with standing recovered up to today, reconciled with its company.</summary>
    public static ContractBook Book()
    {
        var company = ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");
        var book = Load(company);
        if (book.Reputation.Recover(company.Date))
            Save(book);
        Reconcile(book, company);
        return book;
    }

    // The active outfit's contracts, read from its slot once per session (a new session has a new company instance).
    private static ContractBook Load(Company company)
    {
        if (_book != null && _bookCompany == company)
            return _book;

        var rules = ContractRules.Reputation ?? throw new InvalidOperationException("The reputation content is unavailable; see the log.");
        var read = ContractsDocument.Read(_store.ReadDocument(ActiveOutfit.SlotId!, ContractsDocument.FileName), rules);
        _book = read.Failure switch
        {
            ContractsReadFailure.None => read.Book!,
            ContractsReadFailure.Missing => ContractBook.New(DateTime.UtcNow.Ticks, rules),
            _ => throw Unreadable(read)
        };
        _bookCompany = company;
        return _book;
    }

    private static void Reconcile(ContractBook book, Company company)
    {
        if (_reconciling || ContractRun.Active || company.HasEnded || EconomyRates.Upkeep is not { } upkeep)
            return;

        _reconciling = true;
        try
        {
            if (book.Accepted != null)
            {
                _logger.Warn($"Contract '{book.Accepted.Name}' is accepted but no mission is running; settling it as {(book.Concluded == null ? "abandoned" : "its mission concluded")}");
                Settle(book, company, upkeep);
            }
            else if (book.History.LastOrDefault() is { } last && !company.Ledger.HasReference(last.ContractId))
            {
                _logger.Warn($"Applying settled contract '{last.Name}' to the company, which lacks it");
                Apply(book, last, company, upkeep);
            }
        }
        finally
        {
            _reconciling = false;
        }
    }

    private static void ReconcileQuietly()
    {
        try
        {
            Book();
        }
        catch (Exception e)
        {
            _logger.Error("Could not reconcile the outfit's contracts", e);
        }
    }

    /// <summary>
    ///     The contracts on offer, posting a new board if there is none. Contracts without a briefing, such as those
    ///     saved before briefings existed, get one.
    /// </summary>
    public static IReadOnlyList<Contract> Board()
    {
        var book = Book();
        var changed = false;
        if (book.Accepted == null && book.Board.Count == 0)
        {
            var content = Installed();
            book.PostBoard(Generator(content, ActiveOutfit.Company!.SquadLimit), content.BoardSize);
            changed = true;
            _logger.Info($"Posted a board of {book.Board.Count} contract(s) from seed {book.Seed}");
            foreach (var contract in book.Board)
                _logger.Info($"  {contract.Name} vs {contract.TargetName}, difficulty {contract.Difficulty}: " + (contract.Force switch
                {
                    { Origin: { } o } => $"{o.Kind} ({o.Recipe}), {o.StartSquads} squad(s), {o.StartUnits} unit(s), threat {o.StartThreat}",
                    { } force => $"force '{force.Id}'",
                    null => "the map's own spawning"
                }) + (contract.Hostility == Hostility.None ? "" : $", hostility {contract.Hostility}")
                   + (contract.Twist == null ? "" : $", twist {contract.Twist.Id}"));
        }

        if (ContractRules.Content is { } contracts && ContractRules.Briefings is { } briefings)
            changed |= book.Brief(contract => briefings.Write(contract, contracts));
        if (changed)
            Save(book);
        return book.Board;
    }

    /// <summary>
    ///     Changes the outfit's reputation by <paramref name="change" /> and posts a new board, which follows it, for testing.
    /// </summary>
    public static void ChangeReputation(Action<Reputation> change)
    {
        var book = Book();
        book.ClearBoard();
        change(book.Reputation);
        Save(book);
        Board();
    }

    /// <summary>Gives the board's contract at <paramref name="index" /> <paramref name="force" /> (null for none), for testing; returns it.</summary>
    public static Contract AttachForce(int index, ContractForce? force)
    {
        var board = Board();
        if (index < 0 || index >= board.Count)
            throw new InvalidOperationException($"Pick a contract from 0 to {board.Count - 1}.");
        var book = Book();
        var contract = book.AttachForce(board[index].Id, force);
        Save(book);
        return contract;
    }

    /// <summary>
    ///     Replaces the board's contract at <paramref name="index" /> with one generated from the template
    ///     <paramref name="templateId" />, of any difficulty of its range, with the pay and stakes of the outfit's reputation
    ///     and, where it fits, the twist <paramref name="twistId" /> (null for none), whatever the outfit's squad limit, for
    ///     testing; returns it. The same <paramref name="seedGiven" /> gives the same contract to outfits alike; without one it is drawn.
    /// </summary>
    public static Contract Repost(int index, string templateId, string? twistId = null, long? seedGiven = null)
    {
        var board = Board();
        if (index < 0 || index >= board.Count)
            throw new InvalidOperationException($"Pick a contract from 0 to {board.Count - 1}.");
        var content = Installed();
        var template = content.Template(templateId) ?? throw new InvalidOperationException($"There is no template '{templateId}'.");
        var problems = MissionTemplates.Problems(template, content, MissionTemplates.EnemyTypeNames());
        if (problems.Count > 0)
            throw new InvalidOperationException($"Template '{templateId}' can't be played: {string.Join("; ", problems)}.");
        var twist = twistId == null
            ? null
            : ContractRules.Twists?.Twist(twistId) ?? throw new InvalidOperationException($"There is no twist '{twistId}'.");

        var book = Book();
        var seed = seedGiven ?? DateTime.UtcNow.Ticks;
        ContractGenerator generator;
        try
        {
            generator = new ContractGenerator(content, [template], InstalledForces(), ContractRules.Recipes, twist == null ? null : new TwistContent(1, [twist]));
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException($"Template '{templateId}' can't be offered against any of its targets; see the log.");
        }

        var contract = generator.Generate(seed, 1, book.Reputation)[0] with { Id = $"{unchecked((uint)seed):x8}-r{index}" };
        book.Replace(board[index].Id, contract);
        Save(book);
        return Board()[index];
    }

    /// <summary>Gives the board's contract at <paramref name="index" /> <paramref name="objectives" />, for testing; returns it.</summary>
    public static Contract ChangeObjectives(int index, Func<Contract, IReadOnlyList<ContractObjective>> objectives)
    {
        var board = Board();
        if (index < 0 || index >= board.Count)
            throw new InvalidOperationException($"Pick a contract from 0 to {board.Count - 1}.");
        var book = Book();
        var contract = book.ChangeObjectives(board[index].Id, objectives(board[index]));
        Save(book);
        return contract;
    }

    /// <summary>Turns the map of the board's contract at <paramref name="index" />, or back, for testing; returns it.</summary>
    public static Contract Turn(int index)
    {
        var board = Board();
        if (index < 0 || index >= board.Count)
            throw new InvalidOperationException($"Pick a contract from 0 to {board.Count - 1}.");
        var book = Book();
        var contract = book.Replace(board[index].Id, board[index] with { Turned = !board[index].Turned });
        Save(book);
        return contract;
    }

    /// <summary>
    ///     The board's contract at <paramref name="index" />, once it is checked that a squad can be chosen for it now:
    ///     contracts are available, no mission runs, the outfit is running in the main game menu, its after-action report
    ///     is closed, and the contract's mission can be played. Nothing changes.
    /// </summary>
    public static Contract Offer(int index)
    {
        RequireCanAccept();
        var board = Board();
        if (index < 0 || index >= board.Count)
            throw new InvalidOperationException($"Pick a contract from 0 to {board.Count - 1}.");
        var contract = board[index];
        var problems = MissionTemplates.Problems(contract);
        if (problems.Count > 0)
            throw new InvalidOperationException($"Contract '{contract.Name}' can't be played: {string.Join("; ", problems)}.");
        return contract;
    }

    /// <summary>
    ///     Accepts the board's contract <paramref name="contractId" /> and loads its mission with the squad in
    ///     <paramref name="slots" />: the main unit is swapped into the active loadout, its squadmates deploy beside it,
    ///     and the squad is remembered (<see cref="OutfitSquad" />). Everything is checked before anything changes: the contract,
    ///     the slots (<see cref="SquadSlots.Check" />: their number, the main unit, every unit able to deploy) and the
    ///     active loadout, which must hold no pending refit (<see cref="UnitBay.PendingRefusal" />). A refusal after the
    ///     swap (a backstop) swaps the previous unit back in.
    /// </summary>
    public static Contract Deploy(string contractId, SquadSlots slots)
    {
        RequireCanAccept();
        var contract = Board().FirstOrDefault(c => c.Id == contractId)
                       ?? throw new InvalidOperationException("The contract is no longer on the board.");
        var problems = MissionTemplates.Problems(contract);
        if (problems.Count > 0)
            throw new InvalidOperationException($"Contract '{contract.Name}' can't be played: {string.Join("; ", problems)}.");
        RequireDeployable(contract, slots);
        if (UnitBay.PendingRefusal() is { } pending)
            throw new InvalidOperationException(pending);

        var squad = slots.ToSquad();
        var previous = UnitBay.ActiveUnit;
        UnitBay.Load(squad.Main!.Value);
        try
        {
            RequireDeployable(contract, slots);
            if (UnitBay.DeployRefusal() is { } refusal)
                throw new InvalidOperationException(refusal);
        }
        catch (InvalidOperationException)
        {
            if (previous != null && previous != UnitBay.ActiveUnit)
                UnitBay.Load(previous.Id);
            throw;
        }

        var book = Book();
        book.Accept(contract.Id);
        Save(book);
        try
        {
            ContractRun.Launch(contract, squad);
        }
        catch
        {
            book.CancelAcceptance();
            Save(book);
            throw;
        }

        try
        {
            OutfitSquad.Remember(OutfitSquad.Remembered.AfterDeploying(squad, slots.Count, ActiveOutfit.Company!));
        }
        catch (Exception e)
        {
            _logger.Error("Could not keep the deployed squad for the next selection", e);
        }

        _logger.Info($"Accepted contract '{contract.Name}' ({contract.Id}) for {contract.EmployerName} with main unit #{squad.Main}" +
                     (squad.Squadmates.Count == 0 ? "" : $" and squadmates {string.Join(", ", squad.Squadmates.Select(id => $"#{id}"))}"));
        return contract;
    }

    private static void RequireCanAccept()
    {
        if (!ContractRun.Available)
            throw new InvalidOperationException("Contracts are unavailable; see the log.");
        if (!SessionFlow.InHub)
            throw new InvalidOperationException("Contracts can only be accepted from the main game menu.");
        if (ContractRun.Active)
            throw new InvalidOperationException("A contract's mission is already running.");
        var company = ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");
        if (company.End != null)
            throw new InvalidOperationException($"The outfit has ended. {Slot.Describe(company.End)}.");
        if (EconomyRates.Upkeep == null)
            throw new InvalidOperationException("The economy rates are unavailable; see the log.");
        if (OutfitDebrief.AcceptRefusal(company) is { } refusal)
            throw new InvalidOperationException(refusal);
    }

    // Refuses unless the slots can deploy for the contract now; unit states may have changed since they were placed.
    private static void RequireDeployable(Contract contract, SquadSlots slots)
    {
        var company = ActiveOutfit.Company!;
        switch (slots.Check(contract.MaxSquadmates, company.SquadLimit))
        {
            case SquadCheck.SlotsChanged:
                throw new InvalidOperationException("The squad's slots no longer match the contract; choose the squad again.");
            case SquadCheck.NoMainUnit:
                throw new InvalidOperationException("Choose the main unit for the first slot.");
            case SquadCheck.UnitCantDeploy:
                throw new InvalidOperationException(string.Join(" ", slots.Refused().Select(r =>
                    $"{company.Units.FirstOrDefault(u => u.Id == r.UnitId)?.ToString() ?? $"#{r.UnitId}"} can't deploy: {OutfitSquad.Describe(r.Refusal)}.")));
        }
    }

    /// <summary>
    ///     Keeps how the accepted contract's mission ended, and the company with the damage its units took, so the contract
    ///     settles the same way if the game is closed before the mission is left.
    /// </summary>
    internal static void Conclude(MissionReport report, MissionOutcome outcome)
    {
        var book = Load(ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played."));
        book.Conclude(report, outcome);
        ActiveOutfit.Save();
        Save(book);
    }

    /// <summary>Settles the accepted contract by its mission's <paramref name="report" /> and <paramref name="outcome" />.</summary>
    internal static void Settle(MissionReport report, MissionOutcome outcome)
    {
        var company = ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");
        var book = Load(company);
        var upkeep = EconomyRates.Upkeep ?? throw new InvalidOperationException("The economy rates are unavailable; see the log.");
        book.Conclude(report, outcome);
        Settle(book, company, upkeep);
    }

    // Settles the accepted contract by how its mission concluded: writes the contracts, then applies it to the company.
    private static void Settle(ContractBook book, Company company, UpkeepRates upkeep)
    {
        var record = book.SettleConcluded(company.Date);
        Save(book);
        _logger.Info($"Settled contract '{record.Name}': {record.Ending}, {record.Pay} Scrip, " +
                     $"standing with {record.EmployerName} {record.StandingChange:+0;-0;0}, notoriety {record.NotorietyChange:+0;-0;0}" +
                     (record.Opposition is { } opposition ? $", standing with {opposition.Name} {opposition.Change:+0;-0;0}" : ""));
        Apply(book, record, company, upkeep);
    }

    // Resolves the debrief of the contract settled last into the company, books the contract there and saves the company,
    // unless it has the contract already.
    private static void Apply(ContractBook book, ContractRecord record, Company company, UpkeepRates upkeep)
    {
        if (!company.Ledger.HasReference(record.ContractId))
        {
            try
            {
                OutfitDebrief.Resolve(company, record, book.OutcomeOf(record));
            }
            catch (Exception e)
            {
                _logger.Error($"Could not resolve the debrief of contract '{record.Name}'; it settles without one", e);
            }
        }

        if (book.ApplyLastTo(company, upkeep) is { } days)
            LogDays(days);
        ActiveOutfit.Save();
    }

    /// <summary>The record <see cref="Settle" /> would book for the accepted contract by <paramref name="report" /> today; nothing changes.</summary>
    internal static ContractRecord Preview(MissionReport report)
    {
        var company = ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");
        return Load(company).Preview(report, company.Date);
    }

    private static void LogDays(CalendarAdvance days)
    {
        _logger.Info($"Outfit '{ActiveOutfit.Name}': days {days.From.Day} to {days.To.Day}");
        foreach (var job in days.Completed)
            _logger.Info($"Outfit '{ActiveOutfit.Name}', {job.Completes}: job on unit #{job.UnitId} done");
        foreach (var done in days.Installed)
            _logger.Info($"Outfit '{ActiveOutfit.Name}', {done.Date}: {BaseUpgrades.Describe(done)}");
        foreach (var charge in days.Charges)
            _logger.Info($"Outfit '{ActiveOutfit.Name}', {charge.Date}: {charge.Description} ({charge.Amount} Scrip)");
        if (days.WentBankrupt)
            _logger.Warn($"Outfit '{ActiveOutfit.Name}' went bankrupt on {days.To} with {ActiveOutfit.Company?.Funds} Scrip");
    }

    /// <summary>
    ///     The content boards are generated from, with the factions fielding only what is installed: the variants that can
    ///     be spawned, with threats from their market prices, the modded units their catalogues draw
    ///     (<see cref="ModdedUnits.Drawable" />) and the units that can be imported (<see cref="UnitImports.Available" />). A
    ///     target that can no longer field a template's recipes isn't offered for it, so no contract posts a force that can't
    ///     be spawned. Each entry left out is logged as info.
    /// </summary>
    public static ContractContent Installed()
    {
        var content = ContractRules.Content ?? throw new InvalidOperationException("The contract content is unavailable; see the log.");
        var market = OutfitMarket.Current(out _);
        var available = content.Available(GameContent.Catalog(), out var notes)
            .Fielding(Spawnable(), id => market?.FindVariant(id)?.Price, DrawnUnits(), out var fielding)
            .Importing(UnitImports.Available, out var importing);
        foreach (var note in notes.Concat(fielding).Concat(importing))
            _logger.Info(note);
        return available;
    }

    /// <summary>What the outfit's sensors tell of the force of <paramref name="contract" /> (<see cref="ForceIntel" />); nothing without sensors.</summary>
    public static IReadOnlyList<SheetRow> Intel(Contract contract)
    {
        var level = ActiveOutfit.Company?.Base.Intel ?? 0;
        return level == 0 ? [] : ForceIntel.Of(contract, level, Catalogue(contract.Force?.Faction));
    }

    // The units a faction's forces are made up of, whether they can be fielded now or not.
    private static IReadOnlyList<CatalogueUnit> Catalogue(string? factionId) =>
        factionId == null || ContractRules.Content?.Faction(factionId) is not { } faction ? []
        : faction.DrawsModdedUnits ? faction.Units.Concat(DrawnUnits()).ToList()
        : faction.Units;

    // The modded units faction catalogues draw.
    private static IReadOnlyList<CatalogueUnit> DrawnUnits() =>
        ModdedUnits.Drawable.Select(entry => entry.AsCatalogueUnit()).Where(unit => unit != null).Select(unit => unit!).ToList();

    // The hand-written forces, those whose variants can't be spawned left out of contracts; null when the content is unavailable.
    private static ForceContent? InstalledForces()
    {
        if (ContractRules.Forces is not { } forces)
            return null;

        var available = forces.Fielding(Spawnable(), out var notes);
        foreach (var note in notes)
            _logger.Info(note);
        return available;
    }

    // Whether a variant can be spawned, by id: the one rule for faction catalogues and hand-written forces.
    private static Func<string, bool> Spawnable()
    {
        var variants = UnitVariants.Current;
        return id => variants.Find(id) is { } variant && EnemyVehicles.CanSpawn(variant);
    }

    private static ContractGenerator Generator(ContractContent content, int squadLimit)
    {
        if (!MissionTemplates.Loaded)
            throw new InvalidOperationException("The game's missions are not loaded yet; open the main game menu first.");

        var usable = new List<ContractTemplate>();
        var enemyTypes = MissionTemplates.EnemyTypeNames();
        foreach (var template in content.Templates)
        {
            var problems = MissionTemplates.Problems(template, content, enemyTypes);
            if (problems.Count == 0)
                usable.Add(template);
            else
                _logger.Warn($"Contract template '{template.Id}' is left out: {string.Join("; ", problems)}");
        }

        if (usable.Count == 0)
            throw new InvalidOperationException("No contract template matches the game's missions; see the log.");
        ContractGenerator generator;
        try
        {
            generator = new ContractGenerator(content, usable, InstalledForces(), ContractRules.Recipes, ContractRules.Twists, squadLimit);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException("No contract template can be offered against a target that can field it; see the log.");
        }

        foreach (var withheld in generator.Withheld)
            _logger.Info($"Contract template '{withheld.TemplateId}' isn't offered against '{withheld.FactionId}': it can't field the template's forces or recipes");
        return generator;
    }

    private static void Save(ContractBook book) =>
        _store.WriteDocument(ActiveOutfit.SlotId!, ContractsDocument.FileName, ContractsDocument.From(book));

    private static InvalidOperationException Unreadable(ContractsRead read)
    {
        _logger.Error($"{ContractsDocument.FileName} of outfit '{ActiveOutfit.Name}' can't be read: {read.Detail}");
        return new InvalidOperationException(read.Failure == ContractsReadFailure.UnsupportedVersion
            ? "The outfit's contracts were saved by another version of MercHavoc."
            : "The outfit's contracts record is damaged; see the log.");
    }

    private static string Describe()
    {
        if (ActiveOutfit.Company == null)
            return "none";

        try
        {
            var book = Book();
            var standings = book.Reputation.Standings;
            var standing = standings.Count == 0 ? "none" : string.Join(", ", standings.Select(s => $"{s.Key} {s.Value:+0;-0;0}"));
            return $"board {book.Board.Count}, accepted {book.Accepted?.Name ?? "none"}, settled {book.History.Count}, " +
                   $"notoriety {book.Reputation.Notoriety} (ceiling {book.Reputation.Ceiling}), standing {standing}" +
                   $"{(ContractRun.Active ? ", mission running" : "")}";
        }
        catch (InvalidOperationException e)
        {
            return e.Message;
        }
    }
}
