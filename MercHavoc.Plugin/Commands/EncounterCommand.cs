using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Encounters;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Worlds;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc encounter</c> subcommand: the encounter that waits with its choices, and every encounter with whether its
///     conditions hold today and when it was last met. <c>answer</c> makes a choice. For testing, <c>force</c> brings one up
///     whatever its conditions, and <c>rolls</c> switches whether they come up as days pass, until the game closes. The days
///     other commands let pass never bring one.
/// </summary>
internal static class EncounterCommand
{
    public const string Usage = "encounter [force <id> | answer <n> | rolls on|off]";

    public static string Execute(IReadOnlyList<string> args)
    {
        ActiveOutfit.RunningCompany();
        switch (args.Count > 1 ? args[1].ToLowerInvariant() : "")
        {
            case "" when args.Count == 1:
                return List();
            case "force" when args.Count == 3:
                OutfitEncounters.Force(args[2].ToLowerInvariant());
                return Waiting();
            case "answer" when args.Count == 3 && int.TryParse(args[2], out var choice):
                var answered = OutfitEncounters.Answer(choice);
                return string.Join("\n", answered.Changes.Select(change => $"  {OutfitEncounters.Describe(change)}").Prepend(answered.Text));
            case "rolls" when args.Count == 3 && args[2].ToLowerInvariant() is "on" or "off":
                OutfitEncounters.RollsInPlay = args[2].ToLowerInvariant() == "on";
                return $"Rolls {args[2].ToLowerInvariant()}";
            default:
                throw new CommandException($"Usage: merc {Usage}");
        }
    }

    private static string List()
    {
        var content = OutfitEncounters.Content ?? throw new CommandException("The encounters are unavailable; see the log");
        var situation = OutfitEncounters.Situation();
        var facts = situation.Facts(content.Flags);
        return string.Join("\n", content.Encounters.Select(e =>
                $"  {e.Id} | {string.Join(", ", e.At)} | weight {e.Weight} | {(e.When.Matches(facts) ? "fits" : "doesn't fit")} today | " +
                (situation.Encounters.Met.TryGetValue(e.Id, out var day) ? $"met on day {day}" : "never met"))
            .Prepend($"Rolls {(OutfitEncounters.RollsInPlay ? "on" : "off")}, flags {string.Join(", ", facts.Flags.DefaultIfEmpty("none"))}")
            .Prepend(Waiting()));
    }

    private static string Waiting()
    {
        if (OutfitEncounters.View is not { } view)
            return "No encounter waits";
        return string.Join("\n", view.Choices.Select(choice => $"  {choice.Index}: {choice.Text}")
            .Prepend($"{view.Title} ({view.With ?? "nobody"}, {view.Sector.Name}, {view.Moment}): {view.Text}"));
    }
}
