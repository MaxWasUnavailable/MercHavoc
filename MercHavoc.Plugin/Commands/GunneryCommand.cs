using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Gunnery;
using MercHavoc.Common.Piloting;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Variants;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using UnityEngine;

namespace MercHavoc.Plugin.Commands;

/// <summary>Measures how AI vehicles shoot (<see cref="GunneryBench" />).</summary>
internal sealed class GunneryCommand : ICommand
{
    private const string HiveOption = "hive:";
    private const string ArmsOption = "arms:";
    private const string EveryVariant = "all";

    public string Name => "merc-gunnery";

    public string Usage => "lanes <shooter> <target variant> <x> <y> <distance> <sway> <seconds> <passes> <level> ... | duels <shooter> <target variant> <x> <y> <distance> <gunnery> <seconds> <passes> <piloting> ... [arms:<left>:<right>] | mounts <target variant> <x> <y> <distance> <off> <seconds> [all | <variant> ...] | [report] | stop";

    public string Description =>
        "Measures the damage AI vehicles deal in a mission, in lanes side by side from a point on open ground: each has a shooter with a level of " +
        "gunnery (0 for none, or <wander>:<reaction>:<lead>) and a target that stands (sway 0) or drives that far to either side, for a number of passes. The report has " +
        "each level's mean damage with its spread, and its share of the damage dealt without gunnery (with a loaded outfit). In duels the target fires back from where it holds, both with " +
        "one level of gunnery, and the lanes have its levels of piloting, 0 for none; the report adds the damage it deals and how far it gets from its place. A shooter is a variant or hive:<unit group>, which shoots as the game has it. With arms:, a target has " +
        "weapon sections, its arms with those parts of their structure to start with, and the report adds what is left of them. " +
        "With mounts, it checks which weapons of the named variants, or of every shipped one, fire within some seconds at a standing target, with the hull starting that many degrees off it; " +
        "the report has how far each weapon was off its aim, second by second, and the turrets that carry it, for the weapons that didn't fire, or for every weapon of named variants and with all.";

    public string Execute(IReadOnlyList<string> args)
    {
        if (!OutfitSession.IsActive)
            throw new CommandException($"{Name} needs a loaded outfit");

        switch (args.Count > 0 ? args[0].ToLowerInvariant() : "report")
        {
            case "report":
                return MountBench.Report() ?? GunneryBench.Report();
            case "stop":
                GunneryBench.Stop();
                MountBench.Stop();
                return "Gunnery bench stopped";
            case "mounts" when args.Count > 6:
                var named = args.Skip(7).Where(arg => arg != EveryVariant).Select(Variant).ToList();
                MountBench.Begin(new MountRun(named.Count > 0 ? named : UnitVariants.Explicit.All, Variant(args[1]),
                    new Vector2(Number(args[2]), Number(args[3])), Number(args[4]), Number(args[5]), Number(args[6]), args.Count > 7));
                return MountBench.Report()!;
            case "lanes" when args.Count > 9:
                GunneryBench.Begin(new GunneryRun(Shooter(args[1]), Variant(args[2]), new Vector2(Number(args[3]), Number(args[4])), Number(args[5]),
                    Number(args[6]), Number(args[7]), (int)Number(args[8]), args.Skip(9).Select(Lane).ToList()));
                return GunneryBench.Report();
            case "duels" when args.Count > 9:
                var skill = Lane(args[6]).Skill;
                var arms = args.FirstOrDefault(arg => arg.StartsWith(ArmsOption, StringComparison.OrdinalIgnoreCase));
                GunneryBench.Begin(new GunneryRun(Shooter(args[1]), Variant(args[2]), new Vector2(Number(args[3]), Number(args[4])), Number(args[5]),
                    0f, Number(args[7]), (int)Number(args[8]), args.Skip(9).Where(arg => arg != arms).Select(level => Duel(level, skill)).ToList(), arms == null ? null : Arms(arms)));
                return GunneryBench.Report();
            default:
                throw new CommandException($"Usage: {Name} {Usage}");
        }
    }

    // hive:<unit group>, or a variant.
    private static IBenchShooterKind Shooter(string text) =>
        text.StartsWith(HiveOption, StringComparison.OrdinalIgnoreCase) ? new HiveShooters(text.Substring(HiveOption.Length)) : new VariantShooters(Variant(text));

    private static (float Left, float Right) Arms(string text)
    {
        var values = text.Substring(ArmsOption.Length).Split(':');
        return values.Length == 2 ? (Number(values[0]), Number(values[1])) : throw new CommandException($"'{text}' isn't {ArmsOption}<left>:<right>");
    }

    private static Variant Variant(string id) => UnitVariants.Current.Find(id) ?? throw new CommandException($"No variant '{id}'");

    private static float Number(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : throw new CommandException($"'{text}' isn't a number");

    private static GunneryLane Duel(string text, GunnerySkill? skill)
    {
        if (!int.TryParse(text, out var level) || level != 0 && !PilotSkills.IsLevel(level))
            throw new CommandException($"No level of piloting '{text}'");
        return new GunneryLane($"piloting {level}", skill, true, level == 0 ? null : (PilotingLevel)level);
    }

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
