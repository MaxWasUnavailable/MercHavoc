using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Squads;

namespace MercHavoc.Plugin.Commands;

/// <summary>The <c>merc squad</c> subcommand: the active outfit's lancemates, after adding or removing one if asked.</summary>
internal static class SquadCommand
{
    public const string Usage = "squad [add <unit-id> | remove <unit-id> | clear]";

    public static string Execute(IReadOnlyList<string> args)
    {
        if (!SquadDeployment.IsAvailable)
            throw new CommandException($"Feature '{SquadDeployment.FeatureName}' is disabled");
        var company = ActiveOutfit.Company ?? throw new CommandException("No outfit is being played");
        var squad = SquadDeployment.Squad;

        var action = args.Count > 1 ? args[1].ToLowerInvariant() : "";
        if (action == "add" && args.Count == 3 && int.TryParse(args[2], out var added))
        {
            if (squad.Add(company, added) is var refusal and not LancemateRefusal.None)
                throw new CommandException($"Unit #{added} can't join the squad: {Describe(refusal)}");
        }
        else if (action == "remove" && args.Count == 3 && int.TryParse(args[2], out var removed))
        {
            if (!squad.Remove(removed))
                throw new CommandException($"Unit #{removed} isn't in the squad");
        }
        else if (action == "clear")
        {
            foreach (var unitId in squad.Lancemates.ToList())
                squad.Remove(unitId);
        }
        else if (action != "")
        {
            throw new CommandException($"Usage: merc {Usage}");
        }

        return Report(company, squad);
    }

    private static string Report(Company company, Squad squad)
    {
        var name = GameContent.Names();
        var lines = new List<string> { $"Main unit: {company.SelectedUnit?.ToString() ?? "none"}" };
        lines.AddRange(squad.Lancemates.Select(unitId =>
        {
            var refusal = Squad.Refusal(company, unitId);
            var unit = company.Units.FirstOrDefault(u => u.Id == unitId);
            var chassis = unit == null ? "" : $" {unit.Name} | {name(unit.Chassis)} |";
            return $"Lancemate #{unitId}:{chassis} {(refusal == LancemateRefusal.None ? "deploys" : $"stays behind: {Describe(refusal)}")}";
        }));
        if (squad.Lancemates.Count == 0)
            lines.Add("No lancemates");
        lines.AddRange(SquadDeployment.Deployed.Select(d => $"Deployed: #{d.UnitId} {d.Ally.Describe()}"));
        if (SquadDeployment.LastReport is { } report)
            lines.Add($"Last report: {SquadDeployment.Describe(report)}");
        return string.Join("\n", lines);
    }

    private static string Describe(LancemateRefusal refusal) => refusal switch
    {
        LancemateRefusal.NoSuchUnit => "the outfit has no such unit",
        LancemateRefusal.SelectedUnit => "it is the main unit",
        LancemateRefusal.InWork => "it is in work",
        LancemateRefusal.AlreadyInSquad => "it is already in the squad",
        LancemateRefusal.SquadFull => $"the squad has {Squad.MaxLancemates} lancemates",
        _ => refusal.ToString()
    };
}
