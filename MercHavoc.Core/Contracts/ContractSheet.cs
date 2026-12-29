using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Text;
using MercHavoc.Core.Worlds;

namespace MercHavoc.Core.Contracts;

/// <summary>What a section of a contract's sheet holds.</summary>
public enum SheetSectionKind
{
    /// <summary>The job at a glance: how hard, what, where and how long.</summary>
    Contract,

    /// <summary>Who pays.</summary>
    Employer,

    /// <summary>Who it is against, and what is known of its force.</summary>
    Target,

    /// <summary>What to do, in what time and with how many.</summary>
    Objectives,

    /// <summary>What completing it brings and costs.</summary>
    Completed,

    /// <summary>What failing it costs.</summary>
    Failed
}

/// <summary>A row of a contract's sheet.</summary>
/// <param name="Name">Its name, or empty where the section's title names it.</param>
/// <param name="Value">Its value.</param>
/// <param name="Tone">The tone of its value.</param>
public sealed record SheetRow(string Name, string Value, StatusTone Tone = StatusTone.Normal);

/// <summary>A section of a contract's sheet.</summary>
/// <param name="Kind">What it holds.</param>
/// <param name="Title">Its title for the player.</param>
/// <param name="Rows">Its rows, at least one.</param>
public sealed record SheetSection(SheetSectionKind Kind, string Title, IReadOnlyList<SheetRow> Rows);

/// <summary>
///     A contract's details for the player: the job under the contract's name, its employer and target with their standing
///     and what is known of its force, its objectives, and what completing and failing it change, within the range of the
///     scores (<see cref="Reputation.Preview" />). A term the contract doesn't have and a change of 0 have no row, and a
///     section without rows is left out.
/// </summary>
public static class ContractSheet
{
    /// <summary>
    ///     The sections of <paramref name="contract" />, whose objectives read as <paramref name="objectives" />, for an
    ///     outfit with <paramref name="reputation" /> that fields up to <paramref name="squadLimit" /> units and knows
    ///     <paramref name="intel" /> of its force (<see cref="ForceIntel" />). Completed, it moves the front of its sector by
    ///     <paramref name="front" /> segments for a side, or not when null. The outfit stands <paramref name="travelDays" /> away.
    /// </summary>
    public static IReadOnlyList<SheetSection> Of(Contract contract, IReadOnlyList<ObjectiveLine> objectives, Reputation reputation,
        int squadLimit, IReadOnlyList<SheetRow> intel, (Holder Side, int Segments)? front = null, int travelDays = 0) =>
        new[]
        {
            new SheetSection(SheetSectionKind.Contract, contract.Name, Job(contract, travelDays).ToList()),
            new SheetSection(SheetSectionKind.Employer, "Employer", Party(contract.EmployerName, FactionStanding.With(reputation, contract.EmployerId)).ToList()),
            new SheetSection(SheetSectionKind.Target, "Target", Party(contract.TargetName, FactionStanding.Opposing(reputation, contract.TargetId)).Concat(intel).ToList()),
            new SheetSection(SheetSectionKind.Objectives, "Objectives", Objectives(contract, objectives, squadLimit).ToList()),
            new SheetSection(SheetSectionKind.Completed, "If Completed", Completed(contract, objectives, reputation, front).ToList()),
            new SheetSection(SheetSectionKind.Failed, "If Failed", Failed(contract, reputation).ToList())
        }.Where(section => section.Rows.Count > 0).ToList();

    private static IEnumerable<SheetRow> Job(Contract contract, int travelDays)
    {
        yield return new SheetRow("Difficulty", Difficulties.Label(contract.Difficulty), Difficulties.Tone(contract.Difficulty));
        if (contract.Type != null)
            yield return new SheetRow("Type", ContractTemplate.TypeName(contract.Type));
        yield return new SheetRow("Location", contract.Map);
        yield return new SheetRow("Travel", Formats.Days(travelDays));
        yield return new SheetRow("Work", Formats.Days(contract.Days));
    }

    // The faction, and its band where it keeps a standing.
    private static IEnumerable<SheetRow> Party(string name, FactionStanding? standing)
    {
        yield return new SheetRow("", name);
        if (standing != null)
            yield return new SheetRow("", standing.Band, standing.Tone);
    }

    private static IEnumerable<SheetRow> Objectives(Contract contract, IReadOnlyList<ObjectiveLine> objectives, int squadLimit)
    {
        var staged = objectives.Any(o => o.Stage > 1);
        foreach (var objective in objectives)
            yield return new SheetRow(staged ? $"Stage {objective.Stage}{(objective.Required ? "" : " Bonus")}" : objective.Required ? "Objective" : "Bonus", objective.Text);
        if (contract.TimeLimitSeconds is { } seconds)
            yield return new SheetRow("Time Limit", $"{seconds / 60} min");
        if (contract.MaxSquadmates is { } cap)
        {
            var squadmates = Math.Min(cap, squadLimit - 1);
            yield return new SheetRow("Squad", squadmates == 0 ? "Main unit only" : $"Up to {squadmates} squadmate{(squadmates == 1 ? "" : "s")}",
                contract.DuelSize > squadLimit ? StatusTone.Alert : StatusTone.Normal);
        }

        if (contract.Allies is { } allies)
            yield return new SheetRow(ContractAllies.Label, allies.Size, StatusTone.Good);
    }

    private static IEnumerable<SheetRow> Completed(Contract contract, IReadOnlyList<ObjectiveLine> objectives, Reputation reputation,
        (Holder Side, int Segments)? front)
    {
        yield return new SheetRow("Pay", Formats.Scrip(contract.Pay));
        if (contract.Rest != null)
            yield return new SheetRow("Per Extra Piece", $"+{Formats.Scrip(contract.PayPerPiece)}");
        if (objectives.Count(o => !o.Required) > (contract.Rest == null ? 0 : 1))
            yield return new SheetRow("Per Bonus", $"+{Formats.Scrip(contract.BonusPerObjective)}");
        yield return new SheetRow("Salvage", $"{contract.SalvageSharePercent}%");
        foreach (var row in Changes(contract, reputation, true))
            yield return row;
        if (front is var (side, segments))
            yield return new SheetRow("Front", $"{Formats.Signed(segments)} {side.Label}");
    }

    private static IEnumerable<SheetRow> Failed(Contract contract, Reputation reputation) => Changes(contract, reputation, false);

    private static IEnumerable<SheetRow> Changes(Contract contract, Reputation reputation, bool completed)
    {
        var change = reputation.Preview(contract, completed);
        return new[]
            {
                (Name: "Reputation", Change: change.Notoriety),
                (Name: reputation.Rules.Faction(contract.EmployerId)?.Label ?? contract.EmployerName, Change: change.Standing),
                (Name: reputation.Rules.Faction(contract.TargetId)?.Label ?? contract.TargetName, Change: change.Opposition?.Change ?? 0)
            }
            .Where(row => row.Change != 0)
            .Select(row => new SheetRow(row.Name, Formats.Signed(row.Change), row.Change > 0 ? StatusTone.Good : StatusTone.Alert));
    }
}
