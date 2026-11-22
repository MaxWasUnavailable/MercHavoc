using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.UI.Native.AfterAction;
using MercHavoc.Plugin.Units;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Debriefs;

/// <summary>
///     The active outfit's debriefs, by the rules in <see cref="FileName" /> (next to the plugin, read once at startup).
///     A settled contract's debrief is resolved into the company before its days pass (<see cref="Resolve" />): losses,
///     item rolls, the contract's reward and the salvage pool. It stays open, in the slot, until the player claims the
///     salvage picks on the after-action report (<see cref="Close" />), and no contract can be accepted meanwhile.
/// </summary>
/// <remarks>Actions throw <see cref="InvalidOperationException" /> with a player-facing message when not possible.</remarks>
internal static class OutfitDebrief
{
    /// <summary>The debrief content file's name.</summary>
    public const string FileName = "debrief.json";

    private static ILogger _logger = null!;

    /// <summary>The debrief rules, or null if the file couldn't be loaded.</summary>
    public static DebriefRules? Rules { get; private set; }

    internal static void Initialize(ILogger logger, string path)
    {
        _logger = logger;
        DebugState.Register("debrief", Describe);

        DebriefFile file;
        try
        {
            file = DebriefFile.Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the debrief rules from {path}: {e.Message}; contracts settle without a debrief");
            return;
        }

        foreach (var error in file.Errors)
            logger.Error($"{FileName}: {error}");
        Rules = file.Rules;
        if (Rules == null)
            logger.Error($"{FileName} has problems; contracts settle without a debrief");
        else
            logger.Info($"Loaded debrief rules: recovery chance {Rules.Losses.RecoveryChanceCompleted:0%} on completion, " +
                        $"{Rules.Losses.RecoveryChanceFailed:0%} on failure; {Rules.Loot.Tables.Count} loot table(s)");
    }

    /// <summary>
    ///     Why no contract can be accepted now because of the debrief, or null. While the after-action report can't be
    ///     shown, the refusal says so and the log says how to close the debrief.
    /// </summary>
    public static string? AcceptRefusal(Company company)
    {
        if (company.Debrief is not { Closed: false } open)
            return null;
        return AfterActionScreen.Unavailable(open) == null
            ? $"The after-action report of contract '{open.ContractName}' is still open: claim its salvage and continue first."
            : $"The after-action report of contract '{open.ContractName}' can't be shown; see the log.";
    }

    /// <summary>
    ///     Resolves the debrief of <paramref name="record" /> into <paramref name="company" />, logs it and swaps the active
    ///     unit, or another if it was lost, into the active loadout. Does nothing without debrief rules.
    /// </summary>
    public static void Resolve(Company company, ContractRecord record, MissionOutcome outcome)
    {
        if (Rules == null)
        {
            _logger.Error($"Contract '{record.Name}' settles without a debrief: the debrief rules are unavailable");
            return;
        }

        var debrief = Debriefing.Resolve(company, record, outcome, Rules.Available(GameContent.Catalog()).WithoutItems(GameContent.IsSupportGuid()),
            Builds());
        _logger.Info($"Debrief of contract '{record.Name}': {Describe(debrief)}");
        // Losses can take the active unit or change its loadout, which the active loadout must not keep as a pending refit.
        UnitBay.SwapInActive();
    }

    /// <summary>
    ///     Claims the salvage at <paramref name="picks" /> (indexes in the pool), closes the debrief and saves the company.
    ///     A unit assembled into an outfit without an active unit is swapped in. Without debrief rules, it still closes with picks
    ///     that aren't chassis pieces.
    /// </summary>
    public static Debrief Close(IReadOnlyCollection<int> picks)
    {
        var company = ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");
        var debrief = Debriefing.Close(company, picks, Rules?.Salvage, Builds());
        _logger.Info($"Closed the debrief of contract '{debrief.ContractName}': {Describe(debrief)}");
        ActiveOutfit.Save();
        UnitBay.FollowRoster();
        return debrief;
    }

    /// <summary>
    ///     What chassis pieces build, by the current variants (<see cref="UnitVariants.Current" />): a bare build of the
    ///     pieces' variant, else the plain chassis.
    /// </summary>
    public static ChassisBuilds Builds() => new(UnitVariants.Current, GameContent.Names());

    /// <summary>A debrief as one line for the log and the debug channel.</summary>
    public static string Describe(Debrief debrief)
    {
        var builds = Builds();
        var name = builds.ChassisName;
        var units = string.Join("; ", debrief.Units.Select(f =>
            $"{f.Name} (#{f.UnitId}) {f.Fate.ToString().ToLowerInvariant()}" +
            (f.ItemsLost.Count == 0 ? "" : $", lost {string.Join(", ", f.ItemsLost.Select(name))}") +
            (f.ItemsKept.Count == 0 ? "" : $", kept {string.Join(", ", f.ItemsKept.Select(name))}")));
        var pool = string.Join(", ", debrief.SalvagePool.Select((s, i) => $"{i}:{Describe(s, builds)}{(debrief.Claimed.Contains(i) ? "*" : "")}"));
        return $"{debrief.Ending}, {debrief.Pay} Scrip; units [{units}]; {debrief.Kills.Count} kill(s); " +
               $"rewards [{string.Join(", ", debrief.Rewards.Select(s => Describe(s, builds)))}]; " +
               $"salvage {debrief.Picks} pick(s) of [{pool}]; assembled [{string.Join(", ", debrief.Assembled)}]; " +
               (debrief.Closed ? "closed" : "open");
    }

    /// <summary>"MG7", "Badger chassis piece" or, for a piece of a variant, "Badger G-2 chassis piece".</summary>
    public static string Describe(Salvage salvage, ChassisBuilds builds) =>
        salvage.Kind == SalvageKind.ChassisPiece ? $"{builds.NameOf(salvage.Piece)} chassis piece" : builds.ChassisName(salvage.Id);

    private static string Describe() =>
        ActiveOutfit.Company?.Debrief is { } debrief ? $"'{debrief.ContractName}': {Describe(debrief)}" : "none";
}
