using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Gunnery;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Variants;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using UnityEngine;

namespace MercHavoc.Plugin.Commands;

/// <summary>Measures how AI vehicles shoot (<see cref="GunneryBench" />).</summary>
internal sealed class GunneryCommand : ICommand
{
    public string Name => "merc-gunnery";

    public string Usage => "lanes <shooter variant> <target variant> <x> <y> <distance> <sway> <seconds> <passes> <level> ... | [report] | stop";

    public string Description =>
        "Measures the damage AI vehicles deal in a mission, in lanes side by side from a point on open ground: each has a shooter with a level of " +
        "gunnery (0 for none, or <wander>:<reaction>:<lead>) and a target that stands (sway 0) or drives that far to either side, for a number of passes. The report has " +
        "each level's mean damage with its spread, and its share of the damage dealt without gunnery (with a loaded outfit).";

    public string Execute(IReadOnlyList<string> args)
    {
        if (!OutfitSession.IsActive)
            throw new CommandException($"{Name} needs a loaded outfit");

        switch (args.Count > 0 ? args[0].ToLowerInvariant() : "report")
        {
            case "report":
                return GunneryBench.Report();
            case "stop":
                GunneryBench.Stop();
                return "Gunnery bench stopped";
            case "lanes" when args.Count > 9:
                GunneryBench.Begin(new GunneryRun(Variant(args[1]), Variant(args[2]), new Vector2(Number(args[3]), Number(args[4])), Number(args[5]),
                    Number(args[6]), Number(args[7]), (int)Number(args[8]), args.Skip(9).Select(Lane).ToList()));
                return GunneryBench.Report();
            default:
                throw new CommandException($"Usage: {Name} {Usage}");
        }
    }

    private static Variant Variant(string id) => UnitVariants.Current.Find(id) ?? throw new CommandException($"No variant '{id}'");

    private static float Number(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : throw new CommandException($"'{text}' isn't a number");

    private static GunneryLane Lane(string text)
    {
        var values = text.Split(':');
        if (values.Length == 3)
            return new GunneryLane(text, new GunnerySkill(Number(values[0]), Number(values[1]), Number(values[2])));
        if (text == "0")
            return GunneryLane.None;
        if (!int.TryParse(text, out var level) || !PilotSkills.IsLevel(level))
            throw new CommandException($"No level of gunnery '{text}'");
        var rules = PilotContent.Book?.Rules ?? throw new CommandException("The pilot files have problems (see the log)");
        return new GunneryLane(text, rules.Gunnery(new PilotSkills(level, PilotSkills.MinLevel, PilotSkills.MinLevel)));
    }
}
