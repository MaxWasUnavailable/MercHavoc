using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Text;

namespace MercHavoc.Core.Contracts;

/// <summary>What a section of a contract's sheet holds.</summary>
public enum SheetSectionKind
{
    /// <summary>The job: who, where and how hard.</summary>
    Contract,

    /// <summary>What to do, and in what time.</summary>
    Objectives,

    /// <summary>What completing it brings and costs.</summary>
    Completed,

    /// <summary>What failing it costs.</summary>
    Failed
}

/// <summary>What a row of a contract's sheet shows, for its look.</summary>
public enum SheetRowKind
{
    /// <summary>A row without a look of its own.</summary>
    Plain,

    /// <summary>The map.</summary>
    Location,

    /// <summary>The difficulty.</summary>
    Difficulty
}

/// <summary>A row of a contract's sheet.</summary>
/// <param name="Name">Its name, or empty for a row that continues the one above it.</param>
/// <param name="Value">Its value.</param>
/// <param name="Tone">The tone of its value.</param>
/// <param name="Kind">What it shows.</param>
public sealed record SheetRow(string Name, string Value, StatusTone Tone = StatusTone.Normal, SheetRowKind Kind = SheetRowKind.Plain);

/// <summary>A section of a contract's sheet.</summary>
/// <param name="Kind">What it holds.</param>
/// <param name="Title">Its title for the player.</param>
/// <param name="Rows">Its rows, at least one.</param>
public sealed record SheetSection(SheetSectionKind Kind, string Title, IReadOnlyList<SheetRow> Rows);

/// <summary>
///     A contract's details for the player: the job with the standing of its factions, its objectives, and what completing
///     and failing it change. A term the contract doesn't have and a change of 0 have no row, and a section without rows is
///     left out.
/// </summary>
public static class ContractSheet
{
    /// <summary>
    ///     The sections of <paramref name="contract" />, whose objectives read as <paramref name="objectives" />, for an
    ///     outfit with <paramref name="reputation" />.
    /// </summary>
    public static IReadOnlyList<SheetSection> Of(Contract contract, IReadOnlyList<ObjectiveLine> objectives, Reputation reputation) =>
        new[]
        {
            new SheetSection(SheetSectionKind.Contract, "Contract", Job(contract, reputation).ToList()),
            new SheetSection(SheetSectionKind.Objectives, "Objectives", Objectives(contract, objectives).ToList()),
            new SheetSection(SheetSectionKind.Completed, "If Completed", Completed(contract, objectives, reputation).ToList()),
            new SheetSection(SheetSectionKind.Failed, "If Failed", Failed(contract, reputation).ToList())
        }.Where(section => section.Rows.Count > 0).ToList();

    private static IEnumerable<SheetRow> Job(Contract contract, Reputation reputation)
    {
        if (contract.Type != null)
            yield return new SheetRow("Type", ContractTemplate.TypeName(contract.Type));
        yield return new SheetRow("Employer", contract.EmployerName);
        yield return Band(FactionStanding.With(reputation, contract.EmployerId));
        yield return new SheetRow("Target", contract.TargetName);
        if (FactionStanding.Opposing(reputation, contract.TargetId) is { } opposing)
            yield return Band(opposing);
        yield return new SheetRow("Location", contract.Map, Kind: SheetRowKind.Location);
        yield return new SheetRow("Difficulty", Difficulties.Label(contract.Difficulty), Difficulties.Tone(contract.Difficulty), SheetRowKind.Difficulty);
        yield return new SheetRow("Days", contract.Days.ToString());
        if (contract.MaxSquadmates is { } squadmates)
            yield return new SheetRow("Squad", squadmates == 0 ? "Main unit only" : $"Up to {squadmates} squadmate{(squadmates == 1 ? "" : "s")}");
    }

    private static IEnumerable<SheetRow> Objectives(Contract contract, IReadOnlyList<ObjectiveLine> objectives)
    {
        var staged = objectives.Any(o => o.Stage > 1);
        foreach (var objective in objectives)
            yield return new SheetRow(staged ? $"Stage {objective.Stage}{(objective.Required ? "" : " Bonus")}" : objective.Required ? "Objective" : "Bonus", objective.Text);
        if (contract.TimeLimitSeconds is { } seconds)
            yield return new SheetRow("Time Limit", $"{seconds / 60} min");
    }

    private static IEnumerable<SheetRow> Completed(Contract contract, IReadOnlyList<ObjectiveLine> objectives, Reputation reputation)
    {
        yield return new SheetRow("Pay", Formats.Scrip(contract.Pay));
        if (objectives.Any(o => !o.Required))
            yield return new SheetRow("Per Bonus", $"+{Formats.Scrip(contract.BonusPerObjective)}");
        yield return new SheetRow("Salvage", $"{contract.SalvageSharePercent}%");
        var stakes = contract.Stakes;
        foreach (var row in Changes(contract, reputation, stakes.NotorietyGain, stakes.StandingGain, -stakes.OppositionLoss))
            yield return row;
    }

    private static IEnumerable<SheetRow> Failed(Contract contract, Reputation reputation)
    {
        var stakes = contract.Stakes;
        return Changes(contract, reputation, -stakes.NotorietyLoss, -stakes.StandingLoss, -stakes.FailedOppositionLoss);
    }

    private static IEnumerable<SheetRow> Changes(Contract contract, Reputation reputation, int notoriety, int employer, int target) =>
        new[]
        {
            (Name: "Reputation", Change: notoriety),
            (Name: reputation.Rules.Faction(contract.EmployerId)?.Label ?? contract.EmployerName, Change: employer),
            (Name: reputation.Rules.Faction(contract.TargetId)?.Label ?? contract.TargetName, Change: target)
        }
        .Where(row => row.Change != 0)
        .Select(row => new SheetRow(row.Name, Formats.Signed(row.Change), row.Change > 0 ? StatusTone.Good : StatusTone.Alert));

    private static SheetRow Band(FactionStanding standing) => new("", standing.Band, standing.Tone);
}
