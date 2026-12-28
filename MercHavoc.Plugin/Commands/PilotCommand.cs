using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Text;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc pilots</c> subcommand: the active outfit's pilots, the candidates for hire and the lost. <c>hire</c> (by the
///     number in the list), <c>dismiss</c>, <c>improve</c> and <c>rename</c> do what the player does; <c>add</c>, <c>points</c>,
///     <c>lose</c> and <c>seat</c> are development aids.
/// </summary>
internal static class PilotCommand
{
    public const string Usage = "pilots [hire <number> | dismiss <id> | improve <id> <gunnery|piloting|tactics> | rename <id> [<callsign>] | " +
                                "add [<gunnery> <piloting> <tactics>] | points <id> [<count>] | lose <id> | seat <id> <unit-id>]";

    /// <summary>Lists the pilots, after changing them if asked.</summary>
    public static string Execute(IReadOnlyList<string> args)
    {
        var company = ActiveOutfit.Company ?? throw new CommandException("No outfit is being played");
        switch (args.Count > 1 ? args[1].ToLowerInvariant() : "")
        {
            case "" when args.Count == 1:
                return Describe(company);
            case "hire" when args.Count == 3:
                OutfitPilots.Hire(Number(args[2]) - 1);
                break;
            case "dismiss" when args.Count == 3:
                OutfitPilots.Dismiss(Number(args[2]));
                break;
            case "improve" when args.Count == 4 && Enum.TryParse<PilotSkill>(args[3], true, out var skill) && Enum.IsDefined(typeof(PilotSkill), skill):
                OutfitPilots.Improve(Number(args[2]), skill);
                break;
            case "rename" when args.Count >= 3:
                OutfitPilots.Rename(Number(args[2]), string.Join(" ", args.Skip(3)));
                break;
            case "add" when args.Count is 2 or 5:
                OutfitPilots.Add(args.Count == 2 ? PilotSkills.Lowest : new PilotSkills(Level(args[2]), Level(args[3]), Level(args[4])));
                break;
            case "points" when args.Count is 3 or 4:
                OutfitPilots.Grant(Number(args[2]), args.Count == 4 ? Number(args[3]) : 1);
                break;
            case "lose" when args.Count == 3:
                OutfitPilots.Lose(Number(args[2]));
                break;
            case "seat" when args.Count == 4:
                OutfitPilots.Seat(Number(args[2]), Number(args[3]));
                break;
            default:
                throw UsageError();
        }

        MenuTabs.Refresh();
        return Describe(company);
    }

    private static string Describe(Company company)
    {
        var roster = company.Pilots;
        var lines = roster.Pilots.Select(pilot =>
                $"{pilot} | {pilot.Callsign} | {Describe(pilot.Profile)} | {Formats.Count(pilot.Contracts, "contract")} | {Formats.Count(pilot.SkillPoints, "skill point")} | " +
                $"{OutfitPilots.UnitOf(pilot.Id)?.ToString() ?? "no unit"}")
            .Prepend($"{roster.Pilots.Count} pilots")
            .Append($"{roster.Hiring.Candidates.Count} for hire (restock {roster.Hiring.RestockNumber})")
            .Concat(roster.Hiring.Candidates.Select((candidate, index) =>
                $"{index + 1}: {candidate.Name} | {Describe(candidate)} | fee {PilotContent.Book?.Rules.FeeOf(candidate.Skills)}"))
            .Append($"{roster.Lost.Count} lost")
            .Concat(roster.Lost.Select(lost => $"{lost.Pilot} | {lost.Date} | {lost.Unit}"));
        return string.Join("\n", lines);
    }

    private static string Describe(PilotProfile profile) =>
        $"{profile.Skills.Gunnery}/{profile.Skills.Piloting}/{profile.Skills.Tactics} | {profile.Habit} | face {profile.Face}";

    private static int Number(string text) => int.TryParse(text, out var number) && number > 0 ? number : throw UsageError();

    private static int Level(string text) => PilotSkills.IsLevel(Number(text)) ? Number(text) : throw UsageError();

    private static CommandException UsageError() => new($"Usage: merc {Usage}");
}
