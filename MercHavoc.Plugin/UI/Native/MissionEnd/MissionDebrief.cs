using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Damage.Core;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI.Native.Hub;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Native.MissionEnd;

/// <summary>
///     The contract's debrief on its mission end screen, in two panes that scroll when full. Left: the contract and its
///     employer, why it failed or the escape menu's Exit abandoned it, each objective as the mission HUD names it (by stage, required ones first, bonus ones marked) with its result
///     and the pieces of a share (<see cref="ObjectiveLabels.WithPieces" />) and beyond it, the pay with the part earned by bonus objectives, the changes in standing and notoriety, and the enemies destroyed. Right: each deployed
///     unit's fate, then the hull left of a unit that came back, its damaged sections by their player-facing names, and
///     the items it lost, with the chassis picture of a unit that came back tinted by its damage beside them, and under them
///     its pilot with what became of them and the skill point earned.
/// </summary>
internal static class MissionDebrief
{
    private const float NameWidth = 300f;

    /// <summary>Builds the debrief into <paramref name="row" />, a row filling the screen's list area.</summary>
    public static void Build(Transform row, ConcludedRun run, ContractRecord record, IReadOnlyList<UnitFate> fates, IReadOnlyList<PilotFate> pilots, Company company)
    {
        BuildContract(HubRows.Pane(row, 1f, true), run, record);
        BuildUnits(HubRows.Pane(row, 1f, true), run.Outcome, fates, pilots, company, GameItems.Load());
    }

    private static void BuildContract(Transform pane, ConcludedRun run, ContractRecord record)
    {
        NativeWidgets.Header(pane, $"{record.Name} for {record.EmployerName}");
        var list = NativeWidgets.ScrollList(pane);
        if (EndingText.Reason(record.Ending, run.ExitReason) is { } reason)
            NativeWidgets.Label(list, Formats.Capitalised(reason), NativeWidgets.RefusalColor);

        NativeWidgets.SubHeader(list, "Objectives");
        var met = MissionTemplates.HudObjectives(run.Contract).Where(o => !o.Hidden || State(o) != MissionObjective.ObjectiveState.inactive).ToList();
        foreach (var objective in ObjectiveLabels.Numbered(met.OrderBy(o => o.Stage).ThenBy(o => o.Required ? 0 : 1).ToList()))
        {
            var state = State(objective);
            if (objective.Spec?.Rest is { } rest)
            {
                var pieces = Math.Min(run.Report.RestPieces, rest.Pieces);
                Line(list, $"{objective.Label} (bonus)", Formats.Share(pieces, rest.Pieces), pieces > 0 ? HubRows.IncomeColor : NativeWidgets.MutedColor);
                continue;
            }

            var label = objective.Share == null ? objective.Label : ObjectiveLabels.WithPieces(objective);
            Line(list, objective.Required ? label : $"{label} (bonus)", Result(state), state switch
            {
                MissionObjective.ObjectiveState.completed => HubRows.IncomeColor,
                MissionObjective.ObjectiveState.failed => NativeWidgets.RefusalColor,
                _ => NativeWidgets.MutedColor
            });
        }

        NativeWidgets.SubHeader(list, "Pay");
        var bonuses = met.Any(o => !o.Required);
        if (bonuses)
        {
            Amount("Pay", record.Pay - record.Bonus);
            Amount("Bonus", record.Bonus);
        }

        Amount(bonuses ? "Total" : "Pay", record.Pay);
        Line(list, record.EmployerName, MercText.Signed(record.StandingChange), HubRows.AmountColor(record.StandingChange));
        Line(list, "Reputation", MercText.Signed(record.NotorietyChange), HubRows.AmountColor(record.NotorietyChange));
        if (record.Opposition is { } opposition)
            Line(list, opposition.Name, MercText.Signed(opposition.Change), HubRows.AmountColor(opposition.Change));

        var kills = run.Outcome.Kills;
        NativeWidgets.SubHeader(list, "Enemies Destroyed");
        NativeWidgets.Label(list, kills.Count == 0 ? "None" : Counted(kills.Select(kill => kill.Name), name => name), kills.Count == 0 ? NativeWidgets.MutedColor : null);
        return;

        MissionObjective.ObjectiveState State(ContractObjective objective) =>
            run.Objectives.TryGetValue(objective.Id, out var found) ? found : MissionObjective.ObjectiveState.inactive;

        void Amount(string name, int scrip) => Line(list, name, MercText.Scrip(scrip), HubRows.AmountColor(scrip));
    }

    private static void BuildUnits(Transform pane, MissionOutcome outcome, IReadOnlyList<UnitFate> fates, IReadOnlyList<PilotFate> pilots, Company company,
        GameItems items)
    {
        NativeWidgets.Header(pane, "Units");
        var list = NativeWidgets.ScrollList(pane);
        if (fates.Count == 0)
            NativeWidgets.Label(list, "None", NativeWidgets.MutedColor);

        foreach (var fate in fates)
        {
            // A unit that came back shows its chassis picture beside its lines.
            var unit = fate.Fate == UnitFateKind.Lost ? null : company.Units.FirstOrDefault(u => u.Id == fate.UnitId);
            var entry = NativeWidgets.Row(list, 12f, false);
            var lines = NativeWidgets.Column(entry);
            NativeWidgets.Layout(lines).flexibleWidth = 1f;
            var hull = fate.Fate == UnitFateKind.Returned ? Hull(outcome, fate.UnitId) : null;
            if (unit != null)
                SectionPicture.Small(entry, items.Find(unit.Chassis), UnitDamage.Of(unit, hull));

            Line(lines, $"#{fate.UnitId} {fate.Name}", Formats.Capitalised(MercText.Fate(fate.Fate)),
                fate.Fate == UnitFateKind.Returned ? null : NativeWidgets.RefusalColor);

            var damage = new List<string>();
            if (hull is { } returnedHull)
                damage.Add($"hull {Percentages.Whole(returnedHull)}");
            if (unit != null)
                damage.AddRange(unit.Sections.Where(s => s.Structure < 1).Select(Section));
            if (damage.Count > 0)
                NativeWidgets.Label(lines, Phrases(damage.Select((phrase, i) => i == 0 ? Formats.Capitalised(phrase) : phrase)), NativeWidgets.MutedColor);
            if (fate.ItemsLost.Count > 0)
                NativeWidgets.Label(lines, $"Lost: {Counted(fate.ItemsLost, items.Name)}", NativeWidgets.RefusalColor);
            if (fate.Fate == UnitFateKind.Lost && fate.ItemsKept.Count > 0)
                NativeWidgets.Label(lines, $"Kept: {Counted(fate.ItemsKept, items.Name)}", NativeWidgets.MutedColor);
            var pilotId = outcome.Squadmates.FirstOrDefault(squadmate => squadmate.UnitId == fate.UnitId)?.Pilot;
            if (pilots.FirstOrDefault(flown => flown.PilotId == pilotId) is { } flown && company.Pilots.Find(flown.PilotId) is { } pilot)
            {
                var status = MercText.Fate(flown.Fate);
                Line(lines, pilot.Nickname ?? pilot.Name,
                    HubRows.Toned(status.Text, status.Tone) + (flown.SkillPoint ? $"  {HubRows.Toned("+1 skill point", StatusTone.Warning)}" : ""), null);
            }

            NativeWidgets.Spacer(list, 8f);
        }
    }

    private static void Line(Transform list, string name, string value, Color? color) =>
        HubRows.Line(list, value, color, new HubRows.Cell(name, NameWidth));

    private static string Result(MissionObjective.ObjectiveState state) => state switch
    {
        MissionObjective.ObjectiveState.completed => "Done",
        MissionObjective.ObjectiveState.failed => "Failed",
        _ => "Not done"
    };

    // The hull left of the main unit or a squadmate, as a fraction of full, if known.
    private static double? Hull(MissionOutcome outcome, int unitId) =>
        unitId == outcome.MainUnitId ? outcome.MainUnitHull : outcome.Squadmates.FirstOrDefault(l => l.UnitId == unitId)?.Health;

    private static string Section(SectionCondition section) =>
        $"{SectionNames.Display(section.Section)} {(section.Destroyed ? "destroyed" : Percentages.Whole(section.Structure))}";

    private static string Counted(IEnumerable<string> ids, Func<string, string> name) =>
        Phrases(ids.GroupBy(id => id, StringComparer.OrdinalIgnoreCase).Select(g => Formats.Counted(name(g.Key), g.Count())));

    // A comma-separated list that wraps only between its phrases.
    private static string Phrases(IEnumerable<string> phrases) => string.Join(", ", phrases.Select(MercText.NoBreak));
}
