using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Squads;

namespace MercHavoc.Plugin.Commands;

/// <summary>The <c>merc squad</c> subcommand: the active outfit's squadmates, after adding or removing one if asked.</summary>
internal static class SquadCommand
{
    public const string Usage = "squad [add <unit-id> | remove <unit-id> | clear | order <follow|engage|hold|next> [unit-id]]";

    public static string Execute(IReadOnlyList<string> args)
    {
        if (!SquadDeployment.IsAvailable)
            throw new CommandException($"Feature '{SquadDeployment.FeatureName}' is disabled");
        var company = ActiveOutfit.Company ?? throw new CommandException("No outfit is being played");

        var action = args.Count > 1 ? args[1].ToLowerInvariant() : "";
        if (action == "add" && args.Count == 3 && int.TryParse(args[2], out var added))
            OutfitSquad.Add(added);
        else if (action == "remove" && args.Count == 3 && int.TryParse(args[2], out var removed))
        {
            if (!OutfitSquad.Remove(removed))
                throw new CommandException($"Unit #{removed} isn't in the squad");
        }
        else if (action == "clear")
        {
            foreach (var unitId in OutfitSquad.Squad.Squadmates.ToList())
                OutfitSquad.Remove(unitId);
        }
        else if (action == "order" && args.Count >= 3)
            return SquadOrders.Give(args[2], args.Count > 3 ? args[3] : null);
        else if (action != "")
            throw new CommandException($"Usage: merc {Usage}");

        return Report(company, OutfitSquad.Squad);
    }

    private static string Report(Company company, Squad squad)
    {
        var name = GameContent.Names();
        var lines = new List<string> { $"Main unit: {company.SelectedUnit?.ToString() ?? "none"}" };
        lines.AddRange(squad.Squadmates.Select(unitId =>
        {
            var refusal = Squad.Refusal(company, unitId);
            var unit = company.Units.FirstOrDefault(u => u.Id == unitId);
            var chassis = unit == null ? "" : $" {unit.Name} | {name(unit.Chassis)} |";
            return $"Squadmate #{unitId}:{chassis} {(refusal == SquadmateRefusal.None ? "deploys" : $"stays behind: {OutfitSquad.Describe(refusal)}")}";
        }));
        if (squad.Squadmates.Count == 0)
            lines.Add("No squadmates");
        lines.AddRange(SquadDeployment.Deployed.Select(d => $"Deployed: #{d.UnitId} {d.Ally.Describe()}"));
        if (SquadDeployment.LastReport is { } report)
            lines.Add($"Last report: {SquadDeployment.Describe(report)}");
        return string.Join("\n", lines);
    }
}
