using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Units;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Variants;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using UnityEngine;

namespace MercHavoc.Plugin.Commands;

/// <summary>Measures how a squad fights with each level of tactics (<see cref="TacticsBench" />).</summary>
internal sealed class TacticsCommand : ICommand
{
    // How many arguments come before the first level, the verb left out.
    private const int FirstLevel = 8;

    private const string OrderOption = "order:";
    private const string Hides = "hides";

    public string Name => "merc-tactics";

    public string Usage => "fight <variant>[,<variant>...] <foes>[,<foes>...] <count> <x> <y> <distance> <seconds> <passes> <level>[:<habit>] ... [order:<engage|follow|hold|guard>] [hides] | [report] | stop";

    public string Description =>
        "Measures how a squad fights with levels of tactics (0 for none) and habits that take turns, on Engage or another order, against as many as told of a variant or hive:<unit group>, " +
        "or of several in turn, from a point on open ground in a mission (with a loaded outfit). With hides, foe vehicles are out of sight 4 s of every 8. " +
        "The squad shoots with gunnery 3. Without a verb it reports each pilot's means.";

    public string Execute(IReadOnlyList<string> args)
    {
        switch (args.Count == 0 ? "report" : args[0])
        {
            case "report":
                return TacticsBench.Report();
            case "stop":
                TacticsBench.Stop();
                return "Stopped";
            case "fight" when args.Count > FirstLevel + 1:
                if (PlayerUnit.Body() == null)
                    throw new CommandException("No player unit in this scene");
                var rules = PilotContent.Book?.Rules ?? throw new CommandException("The pilot files have problems (see the log)");
                var squad = args[1].Split(',').Select(id => UnitVariants.Current.Find(id) ?? throw new CommandException($"No variant '{id}'")).ToList();
                var rest = args.Skip(FirstLevel + 1).ToList();
                var pilots = rest.Where(arg => arg != Hides && !arg.StartsWith(OrderOption)).Select(Pilot).ToList();
                if (pilots.Count == 0)
                    throw new CommandException($"Usage: {Name} {Usage}");
                TacticsBench.Begin(new TacticsRun(squad, args[2].Split(','), (int)Number(args[3]), new Vector2(Number(args[4]), Number(args[5])), Number(args[6]), Number(args[7]),
                    (int)Number(args[8]), pilots, rules.Gunnery(new PilotSkills(3, PilotSkills.MinLevel, PilotSkills.MinLevel)), Order(rest), rest.Contains(Hides)));
                return "Started";
            default:
                throw new CommandException($"Usage: {Name} {Usage}");
        }
    }

    private static OrderKind Order(IReadOnlyList<string> args) =>
        args.FirstOrDefault(arg => arg.StartsWith(OrderOption)) switch
        {
            null or OrderOption + "engage" => OrderKind.Engage,
            OrderOption + "follow" => OrderKind.Follow,
            OrderOption + "hold" => OrderKind.Hold,
            OrderOption + "guard" => OrderKind.Guard,
            var other => throw new CommandException($"The bench has no '{other}'")
        };

    private static BenchPilot Pilot(string text)
    {
        var parts = text.Split([':'], 2);
        var habit = parts.Length == 1 ? null : PilotContent.Book!.Habits.Find(parts[1]) ?? throw new CommandException($"No habit '{parts[1]}'");
        return new BenchPilot(text, Level(parts[0]), habit.Driving());
    }

    private static int Level(string text) =>
        int.TryParse(text, out var level) && (level == 0 || PilotSkills.IsLevel(level)) ? level : throw new CommandException($"No level of tactics '{text}'");

    private static float Number(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : throw new CommandException($"'{text}' isn't a number");
}
