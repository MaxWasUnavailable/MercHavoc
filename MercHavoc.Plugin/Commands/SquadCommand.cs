using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Units;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.UI;
using MercHavoc.Plugin.Units;
using UnityEngine;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc squad</c> subcommand: the squad deployed on the running contract, or else the remembered one, with the
///     squadmates in the field; <c>order</c> gives the squadmates or the escorted units an order and <c>stance</c> the
///     squadmates a stance. <c>wheel</c> works the order wheel (<see cref="OrderWheel" />) without a mouse.
/// </summary>
internal static class SquadCommand
{
    public const string Usage = "squad [order <follow|engage|hold|next> [unit-id|escort] | stance <aggressive|defensive|evasive|none> [unit-id] | " + WheelUsage + "]";

    private const string WheelUsage = "wheel [hold <<dx> <dy>|enemy|ward|screen <x> <y>> | point <order|shape|stance|hub> | turn <degrees> | release | every <on|off>]";

    public static string Execute(IReadOnlyList<string> args)
    {
        if (!SquadDeployment.IsAvailable)
            throw new CommandException($"Feature '{SquadDeployment.FeatureName}' is disabled");
        var company = ActiveOutfit.Company ?? throw new CommandException("No outfit is being played");

        var action = args.Count > 1 ? args[1].ToLowerInvariant() : "";
        if (action == "order" && args.Count >= 3)
            return SquadOrders.Give(args[2], args.Count > 3 ? args[3] : null);
        if (action == "stance" && args.Count >= 3)
            return SquadOrders.GiveStance(args[2], args.Count > 3 ? args[3] : null);
        if (action == "wheel")
            return Wheel(args);
        if (action != "")
            throw new CommandException($"Usage: merc {Usage}");

        var deployed = ContractRun.Deployed;
        var squad = deployed ?? OutfitSquad.Remembered;
        string Name(int id) => company.Units.FirstOrDefault(u => u.Id == id)?.ToString() ?? $"#{id}";
        var lines = new List<string>
        {
            deployed != null ? "Deployed on the running contract:" : "Remembered:",
            $"Main unit: {(squad.Main is { } main ? Name(main) : "none")}{(squad.StandIn is { } standIn ? $", stand-in {Name(standIn)}" : "")}",
            squad.Squadmates.Count == 0 ? "No squadmates" : $"Squadmates: {string.Join(", ", squad.Squadmates.Select(Name))}",
            $"Active unit: {UnitBay.ActiveUnit?.ToString() ?? "none"}"
        };
        lines.AddRange(SquadDeployment.Deployed.Select(d => $"In the field: #{d.UnitId} with {SquadDeployment.Describe(SquadDeployment.CrewOf(d.UnitId))} {d.Ally.Describe()}"));
        if (SquadDeployment.LastReport is { } report)
            lines.Add($"Last report: {SquadDeployment.Describe(report)}");
        return string.Join("\n", lines);
    }

    // The wheel opened as by its key, on the tac map while that is open, at a spot (from the main unit, on the nearest enemy,
    // escorted unit or site, or at a part of the screen's width and height), the pointer put on an item, a position turned, the key let go, or orders units don't carry out yet allowed.
    private static string Wheel(IReadOnlyList<string> args)
    {
        switch (args.Count > 2 ? args[2].ToLowerInvariant() : "")
        {
            case "":
                return $"{OrderWheel.Describe()}{(SquadOrders.GivesEvery ? "; every order is given" : "")}";
            case "hold" when args.Count > 3:
                var at = Spot(args);
                OrderWheel.Hold(at);
                return $"Holding the wheel key with the pointer at {at.x:0},{at.y:0} of the reference screen";
            case "point" when args.Count > 3:
                var name = string.Join(" ", args.Skip(3));
                var hub = name.Equals("hub", StringComparison.OrdinalIgnoreCase);
                var slice = OrderWheelLayout.Slices.Concat(OrderWheelLayout.Shapes).FirstOrDefault(s => s.Item.ToString().Equals(name, StringComparison.OrdinalIgnoreCase));
                if (!hub && slice == null)
                    throw new CommandException($"No '{name}' on the wheel; it has {string.Join(", ", OrderWheelLayout.Slices.Concat(OrderWheelLayout.Shapes).Select(s => s.Item))} and the hub");
                OrderWheel.Point(slice?.Item);
                return $"Pointing at {slice?.Item.ToString() ?? "the hub"}";
            case "turn" when args.Count > 3:
                OrderWheel.Turn(Number(args[3]));
                return $"Turning the position to {args[3]} degrees";
            case "release":
                OrderWheel.Release();
                return "Let go of the wheel key";
            case "every" when args.Count > 3:
                SquadOrders.GivesEvery = args[3].Equals("on", StringComparison.OrdinalIgnoreCase);
                return SquadOrders.GivesEvery ? "Every order can be given" : "Only orders units carry out can be given";
            default:
                throw new CommandException($"Usage: merc squad {WheelUsage}");
        }
    }

    // A spot as a point of the reference screen: where the open tac map shows it, else where it is on the ground.
    private static Vector2 Spot(IReadOnlyList<string> args)
    {
        var camera = Camera.main;
        if (camera == null || PlayerUnit.Position() is not { } player)
            throw new CommandException("No main unit in the field");
        var map = TacMapWindow.View();
        IOrderView view = map != null ? map : new HudView(camera);
        switch (args[3].ToLowerInvariant())
        {
            case "enemy" when map != null:
                return view.Of(Nearest(player, TacMapEnemies.Read().Select(shown => new Vector2(shown.Enemy.KnownAt.X, shown.Enemy.KnownAt.Y)), "enemy on the map"));
            case "enemy":
                return view.Of(Nearest(player, EnemyUnits.Living().Select(e => e.Position), "enemy"));
            case "ward":
                return view.Of(Nearest(player, OrderSpot.Wards().Select(w => new Vector2(w.Position.X, w.Position.Y)), "escorted unit or site"));
            case "screen" when args.Count > 5:
                return new Vector2(Number(args[4]) * Screen.width / Screen.height, Number(args[5])) * MenuStyle.ReferenceHeight;
            default:
                return args.Count > 4 ? view.Of(player + new Vector2(Number(args[3]), Number(args[4]))) : throw new CommandException($"Usage: merc squad {WheelUsage}");
        }
    }

    private static Vector2 Nearest(Vector2 from, IEnumerable<Vector2> positions, string what)
    {
        var found = positions.OrderBy(p => (p - from).sqrMagnitude).ToList();
        return found.Count > 0 ? found[0] : throw new CommandException($"No {what} in the mission");
    }

    private static float Number(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : throw new CommandException($"'{text}' is not a number");
}
