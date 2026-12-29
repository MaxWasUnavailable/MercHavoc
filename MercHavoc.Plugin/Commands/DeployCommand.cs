using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI.Native;
using MercHavoc.Plugin.UI.Native.Deployment;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc deploy</c> subcommand: the squad selection under way (opened by <c>merc contract</c>), driven the way
///     the screen is. Slots are numbered from 1, the main unit's first. Without arguments it lists the slots and the
///     roster as filtered and ordered, each unit with why it can't deploy. <c>escape</c> raises the game's Escape input
///     (<c>PlayerInputController.OnEscape</c>), which the screen handles as Cancel.
/// </summary>
internal static class DeployCommand
{
    public const string Usage =
        "deploy [<main-id> [<squadmate-id>...] | click <unit-id> | empty <slot> | drag <unit-id|s<slot>|p<pilot-id>|crew> <slot|none> | " +
        "pilot <pilot-id> [<slot>] | unseat <slot> | " +
        "filter <all|walker|wheeled|tracked|hover> | sort <number|name|hull|threat> | hover <unit-id> | leave | escape | confirm | cancel]";

    public static string Execute(IReadOnlyList<string> args)
    {
        var selection = SquadSelection.Current ?? throw new CommandException("No squad selection is open; use 'merc contract accept <n>' or 'merc contract squad' first");
        var action = args.Count > 1 ? args[1].ToLowerInvariant() : "";
        switch (action)
        {
            case "":
                break;
            case "click" when args.Count == 3:
                selection.Fill(UnitId(args[2]));
                break;
            case "empty" when args.Count == 3:
                selection.Empty(Slot(args[2]));
                break;
            case "pilot" when args.Count == 3:
                selection.FillSeat(PilotId(args[2]));
                break;
            case "pilot" when args.Count == 4:
                selection.Seat(PilotId(args[2]), Slot(args[3]));
                break;
            case "unseat" when args.Count == 3:
                selection.EmptySeat(Slot(args[2]));
                break;
            case "drag" when args.Count == 4:
                var dragged = args[2].ToLowerInvariant();
                var source = dragged == "crew" ? DragSource.BaseCrew
                    : dragged.StartsWith("s") ? DragSource.FromSlot(Slot(dragged.Substring(1)))
                    : dragged.StartsWith("p") ? DragSource.Pilot(PilotId(dragged.Substring(1)))
                    : DragSource.Roster(UnitId(dragged));
                var target = args[3].ToLowerInvariant() == "none" ? (int?)null : Slot(args[3]);
                if (SquadSelectionScreen.Current is { } screen)
                    screen.Drop(source, target);
                else
                    selection.Drop(source, target);
                break;
            case "filter" when args.Count == 3 && Enum.TryParse<RosterFilter>(args[2], true, out var filter):
                selection.Show(filter);
                break;
            case "sort" when args.Count == 3 && Enum.TryParse<RosterSort>(args[2], true, out var sort):
                selection.Order(sort);
                break;
            case "hover" when args.Count == 3:
                var unitId = UnitId(args[2]);
                if (SquadSelectionScreen.Current is not { } shown || !shown.Hover(unitId))
                    throw new CommandException($"Unit #{unitId} has no card on the squad selection screen");
                return $"Showing the card of unit #{unitId}";
            case "leave":
                HoverCard.Hide();
                return "Hid the unit card";
            case "escape":
                var escape = (Delegate?)AccessTools.Field(typeof(PlayerInputController), nameof(PlayerInputController.OnEscape)).GetValue(null);
                escape?.DynamicInvoke();
                return SquadSelection.Current == null ? "Raised Escape; the squad selection closed" : $"Raised Escape\n{Report(selection)}";
            case "confirm":
                var contract = selection.Contract;
                selection.Deploy();
                return $"Launched contract '{contract.Name}'; loading {contract.Map}";
            case "cancel":
                selection.Cancel();
                return $"Cancelled; contract '{selection.Contract.Name}' waits";
            default:
                if (args.Skip(1).All(a => int.TryParse(a.TrimStart('#'), out _)))
                {
                    selection.Set(args.Skip(1).Select(UnitId).ToList());
                    break;
                }

                throw new CommandException($"Usage: merc {Usage}");
        }

        if (SquadSelectionScreen.Current is { } open)
            open.Refresh();
        return Report(selection);
    }

    /// <summary>The selection's slots and roster as lines.</summary>
    public static string Report(SquadSelection selection)
    {
        var company = ActiveOutfit.Company ?? throw new CommandException("No outfit is being played");
        var items = GameItems.Load();
        var lines = new List<string>
        {
            $"Contract '{selection.Contract.Name}' | {selection.Slots.Count} slot(s) | filter {selection.Filter} | sort {selection.Sort} | " +
            (SquadSelectionScreen.Current == null ? "no screen" : "screen open") +
            (SquadSelectionScreen.Current is { CardUnit: { } card } ? $" | card of #{card}" : "")
        };
        lines.AddRange(selection.Slots.Units.Select((id, slot) =>
            $"Slot {slot + 1}{(slot == 0 ? " (main)" : "")}: {(id is { } unitId ? company.Units.FirstOrDefault(u => u.Id == unitId)?.ToString() ?? $"#{unitId}" : "empty")}" +
            (selection.Slots.PilotAt(slot) is { } pilot ? $" with {pilot}" : "")));
        lines.Add(selection.Slots.CanDeploy ? "Can deploy" : "Can't deploy: the main slot is empty");
        lines.Add("Roster:");
        lines.AddRange(selection.Roster(items).Select(entry =>
            $"  {entry.Unit} | {items.Name(entry.Unit.Chassis)} | {entry.Movement} | {entry.Unit.ConditionPercent}% | " +
            $"threat {entry.Threat?.ToString() ?? "-"} | " +
            (entry.Refusal != DeployRefusal.None ? $"can't deploy: {SquadSelection.Reason(company, entry.Unit)}"
                : entry.Slot is { } slot ? $"in slot {slot + 1}" : "available")));
        return string.Join("\n", lines);
    }

    private static int UnitId(string arg) =>
        int.TryParse(arg.TrimStart('#'), out var id) ? id : throw new CommandException($"'{arg}' isn't a unit id");

    private static int PilotId(string arg) =>
        int.TryParse(arg.TrimStart('#'), out var id) ? id : throw new CommandException($"'{arg}' isn't a pilot id");

    private static int Slot(string arg) =>
        int.TryParse(arg, out var slot) && slot >= 1 ? slot - 1 : throw new CommandException($"'{arg}' isn't a slot number from 1");
}
