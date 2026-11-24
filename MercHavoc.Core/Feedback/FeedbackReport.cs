using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Damage.Core;

namespace MercHavoc.Core.Feedback;

/// <summary>
///     A player's feedback as the text file they hand over: what they wrote, the mod and game, the installed mods, the running outfit for
///     reading, and the same once more as a JSON block (<see cref="FeedbackData" />). Nothing in it but the player's own
///     words (their text, the outfit's and the units' names) can name a person or a machine (<see cref="ReportText" />).
/// </summary>
public sealed class FeedbackReport
{
    private const string JsonFence = "```";

    private readonly FeedbackInput _input;
    private readonly ReportText _text;

    private FeedbackReport(FeedbackInput input)
    {
        _input = input;
        _text = new ReportText(input.Identities);
    }

    /// <summary>The report of <paramref name="input" />.</summary>
    public static string Write(FeedbackInput input) => new FeedbackReport(input).Write();

    /// <summary>The report's file name: its date and time, and the outfit's <paramref name="slug" /> if there is one.</summary>
    public static string FileName(DateTime written, string? slug) =>
        $"feedback-{written.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}{(string.IsNullOrEmpty(slug) ? "" : $"-{slug}")}.txt";

    private string Write()
    {
        var report = new StringBuilder("MercHavoc feedback\n");
        report.Append($"{_input.Category}, {_input.Written.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}\n");
        if (ReportText.Own(_input.Text) is { Length: > 0 } own)
            report.Append($"\n{own}\n");

        Section(report, "Version", Version(_input.Build));
        Section(report, "Mods", Mods(_input.Build.Plugins));
        if (_input.Outfit is { } outfit)
        {
            Section(report, "Outfit", Outfit(outfit));
            Section(report, "Units", outfit.Company.Units.SelectMany(unit => Unit(outfit.Company, unit)));
            Section(report, "Stock", Stock(outfit.Company));
            if (outfit.Contracts?.History.LastOrDefault() is { } last)
                Section(report, "Last contract", LastContract(outfit.Company, last));
            if ((outfit.Mission?.Contract ?? outfit.Contracts?.Accepted) is { } contract)
                Section(report, "Current contract", CurrentContract(contract));
            if (outfit.Mission is { } mission)
                Section(report, "Mission", Mission(mission, outfit.Company));
        }

        report.Append($"\n{JsonFence}json\n{FeedbackData.Write(_input, _text)}\n{JsonFence}\n");
        return report.ToString();
    }

    private static void Section(StringBuilder report, string title, IEnumerable<string> lines)
    {
        report.Append($"\n{title}\n");
        foreach (var line in lines)
            report.Append($"  {line}\n");
    }

    private IEnumerable<string> Version(FeedbackBuild build)
    {
        yield return $"MercHavoc {_text.Clean(build.Mod)}, MechHavoc {_text.Clean(build.Game)}, build {_text.Clean(build.GameBuild)}";
        yield return $"Features: {build.Features} checked, {build.Disabled.Count} disabled";
        foreach (var feature in build.Disabled)
            yield return $"Disabled: {_text.Clean(feature.Name)}, missing {string.Join(", ", feature.Missing.Select(_text.Clean))}";
    }

    private IEnumerable<string> Mods(IReadOnlyList<ReportedPlugin>? plugins)
    {
        if (plugins == null)
        {
            yield return "not readable";
            yield break;
        }

        foreach (var plugin in plugins)
        {
            yield return $"{_text.Clean(plugin.Name)} {_text.Clean(plugin.Version)}".TrimEnd() +
                         (plugin.Id == null ? "" : $" ({_text.Clean(plugin.Id)})") + (plugin.Loaded ? "" : ", not loaded");
            foreach (var problem in plugin.Problems)
                yield return $"  {_text.Clean(FeedbackData.Problem(plugin, problem))}";
        }
    }

    private IEnumerable<string> Outfit(FeedbackOutfit outfit)
    {
        var company = outfit.Company;
        yield return $"{ReportText.Name(outfit.Name)}, scenario {_text.Clean(company.ScenarioId)}";
        yield return $"{Formats.Date(company.Date)}, {Formats.Scrip(company.Funds)}" +
                     (company.End is { } end ? $", {end.Reason.ToString().ToLowerInvariant()} on {Formats.Date(end.Date)}" : "");
        var units = UnitCount.Of(company);
        yield return $"Units: {units.Owned} owned, {units.Lost} lost, {units.Sold} sold";
        foreach (var total in LedgerTotals.Of(company.Ledger))
            yield return $"{total.Kind}: {total.Count}x, {Formats.Signed(total.Amount)}";
        if (outfit.Contracts is not { } book)
        {
            yield return "Contracts: not readable";
            yield break;
        }

        var contracts = ContractCount.Of(book);
        yield return $"Contracts: {contracts.Settled} settled, {contracts.Completed} completed, {contracts.Failed} failed, {contracts.Abandoned} abandoned";
        yield return $"Notoriety {book.Reputation.Notoriety}, up to {Difficulties.Label(book.Reputation.Ceiling)}";
        foreach (var standing in FactionStanding.Of(book.Reputation))
            yield return $"{_text.Clean(standing.Name)}: {Formats.Signed(standing.Standing)}, {_text.Clean(standing.Band)}";
    }

    private IEnumerable<string> Unit(Company company, UnitInstance unit)
    {
        var state = company.StateOf(unit);
        yield return $"{UnitName(unit)}: {ItemName(unit.Chassis)}{(unit.Variant == null ? "" : $" ({_text.Clean(unit.Variant)})")}, hull {unit.ConditionPercent}%, " +
                     state.Readiness switch
                     {
                         UnitReadiness.InWork => $"in work until {Formats.Date(state.Job!.Completes)}",
                         UnitReadiness.Wreck => "wreck",
                         _ => "ready"
                     };
        if (unit.Sections.Count > 0)
            yield return $"  {string.Join(", ", unit.Sections.Select(Section))}";
        yield return $"  {Items(unit.Loadout.Items)}";
    }

    private string Section(SectionCondition section) =>
        $"{_text.Clean(SectionNames.Display(section.Section))} " +
        (section.Destroyed ? "destroyed" : $"{Percentages.Whole(section.Structure)} (armor {Percentages.Whole(section.Armor)})");

    private IEnumerable<string> Stock(Company company)
    {
        foreach (var item in company.Stock.Items)
            yield return $"{item.Count}x {ItemName(item.Item)}";
        foreach (var pieces in company.ChassisPieces.Items)
            yield return $"{pieces.Count}x piece of {ItemName(pieces.Piece.Chassis)}{(pieces.Piece.Variant == null ? "" : $" ({_text.Clean(pieces.Piece.Variant)})")}";
        if (company.Stock.Items.Count + company.ChassisPieces.Items.Count == 0)
            yield return "empty";
    }

    private IEnumerable<string> LastContract(Company company, ContractRecord record)
    {
        yield return $"{_text.Clean(record.Name)} for {_text.Clean(record.EmployerName)} ({_text.Clean(record.ContractId)}): {EndingText.Outcome(record.Ending)}, {Formats.Date(record.Date)}";
        yield return $"{Formats.Scrip(record.Pay)} (bonus {Formats.Amount(record.Bonus)}), standing {Formats.Signed(record.StandingChange)}, notoriety {Formats.Signed(record.NotorietyChange)}" +
                     (record.Opposition is { } opposition ? $", {_text.Clean(opposition.Name)} {Formats.Signed(opposition.Change)}" : "");
        if (company.Debrief is not { } debrief || debrief.ContractId != record.ContractId)
            yield break;
        foreach (var fate in debrief.Units)
            yield return $"#{fate.UnitId} {ReportText.Name(fate.Name)}: {fate.Fate.ToString().ToLowerInvariant()}" +
                         (fate.ItemsLost.Count == 0 ? "" : $", items lost: {Items(fate.ItemsLost)}");
        yield return $"Destroyed: {Counted(debrief.Kills.Select(_text.Clean))}";
        yield return $"Salvage: {debrief.Claimed.Count} of {debrief.Picks} picked from {debrief.SalvagePool.Count}{(debrief.Closed ? "" : ", still open")}";
    }

    private IEnumerable<string> CurrentContract(Contract contract)
    {
        yield return $"{_text.Clean(contract.Name)} for {_text.Clean(contract.EmployerName)} against {_text.Clean(contract.TargetName)} ({_text.Clean(contract.Id)}, template {_text.Clean(contract.TemplateId)})";
        yield return $"{Difficulties.Label(contract.Difficulty)} on {_text.Clean(contract.Map)} ({_text.Clean(contract.Mission)}{(contract.Turned ? ", turned" : "")}), " +
                     $"{(contract.TimeLimitSeconds is { } limit ? $"{Formats.Clock(limit)} limit" : "no time limit")}, force {_text.Clean(contract.Force?.Id ?? "none")}" +
                     (contract.Hostility == Hostility.None ? "" : $", hostility {contract.Hostility}");
    }

    private IEnumerable<string> Mission(FeedbackMission mission, Company company)
    {
        var squad = mission.Squadmates.Prepend(mission.MainUnitId ?? -1)
            .Select(id => company.Units.FirstOrDefault(unit => unit.Id == id)).Where(unit => unit != null).Select(unit => UnitName(unit!));
        yield return $"Deployed: {string.Join(", ", squad)}";
        if (mission.Ending is { } ending)
            yield return Formats.Capitalised(EndingText.Outcome(ending));
        if (mission.Snapshot is { } snapshot)
        {
            yield return $"{Formats.Clock((int)snapshot.Time)} played" + (mission.SecondsLeft is { } left ? $", {Formats.Clock((int)left)} left" : "") +
                         $", objective group {snapshot.Group}{(snapshot.ExtractionAvailable ? ", extraction open" : "")}";
            foreach (var objective in mission.Contract.Objectives.Where(o => !o.Hidden || FeedbackData.Progress(snapshot, o) is not (null or ObjectiveProgress.Inactive)))
                yield return $"{_text.Clean(objective.Label)} ({_text.Clean(objective.Id)}{(objective.Required ? "" : ", bonus")}): " +
                             (FeedbackData.Progress(snapshot, objective)?.ToString().ToLowerInvariant() ?? "not found");
            yield return $"Force: {snapshot.ForceFielded} fielded, {snapshot.ForceDestroyed} destroyed, {snapshot.ForceLiving} alive";
            yield return $"Enemies alive: {snapshot.Enemies}, kills: {mission.Kills}";
            yield return $"Squadmates: {snapshot.SquadmatesAlive} alive, {snapshot.SquadmatesLost} lost, unit health {Math.Floor(snapshot.HealthPercent ?? 0).ToString(CultureInfo.InvariantCulture)}%";
        }

        if (mission.Arriving is { } arriving)
            yield return $"Arriving: {(arriving.Count == 0 ? "none" : Counted(arriving.Select(_text.Clean)))}";
    }

    private static string UnitName(UnitInstance unit) => $"#{unit.Id} {ReportText.Name(unit.Name)}";

    private string ItemName(string item) => _text.Clean(_input.Names(item));

    private string Items(IEnumerable<string> items) => Counted(items.Select(ItemName));

    // "2x MG7, Scrap Plating", in first-appearance order.
    private static string Counted(IEnumerable<string> names)
    {
        var counted = names.GroupBy(name => name).Select(group => group.Count() > 1 ? $"{group.Count()}x {group.Key}" : group.Key).ToList();
        return counted.Count == 0 ? "nothing" : string.Join(", ", counted);
    }
}
