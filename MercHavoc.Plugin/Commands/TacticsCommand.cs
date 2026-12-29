using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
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

    public string Name => "merc-tactics";

    public string Usage => "fight <variant>[,<variant>...] <foes> <count> <x> <y> <distance> <seconds> <passes> <level> ... | [report] | stop";

    public string Description =>
        "Measures how a squad on Engage fights with levels of tactics (0 for none) that take turns, against a variant or hive:<unit group> as often as told, " +
        "from a point on open ground in a mission (with a loaded outfit). The squad shoots with gunnery 3. Without a verb it reports each level's means.";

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
                TacticsBench.Begin(new TacticsRun(squad, args[2], (int)Number(args[3]), new Vector2(Number(args[4]), Number(args[5])), Number(args[6]), Number(args[7]),
                    (int)Number(args[8]), args.Skip(FirstLevel + 1).Select(Level).ToList(), rules.Gunnery(new PilotSkills(3, PilotSkills.MinLevel, PilotSkills.MinLevel))));
                return "Started";
            default:
                throw new CommandException($"Usage: {Name} {Usage}");
        }
    }

    private static int Level(string text) =>
        int.TryParse(text, out var level) && (level == 0 || PilotSkills.IsLevel(level)) ? level : throw new CommandException($"No level of tactics '{text}'");

    private static float Number(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : throw new CommandException($"'{text}' isn't a number");
}
