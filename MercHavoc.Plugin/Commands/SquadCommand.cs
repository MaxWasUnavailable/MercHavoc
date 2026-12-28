using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc squad</c> subcommand: the squad deployed on the running contract, or the one last deployed, with the
///     squadmates in the field; <c>order</c> gives the squadmates or the escorted units an order and <c>stance</c> the
///     squadmates a stance.
/// </summary>
internal static class SquadCommand
{
    public const string Usage = "squad [order <follow|engage|hold|next> [unit-id|escort] | stance <aggressive|defensive|evasive|none> [unit-id]]";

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
        if (action != "")
            throw new CommandException($"Usage: merc {Usage}");

        var deployed = ContractRun.Deployed;
        var squad = deployed ?? OutfitSquad.Last;
        string Name(int id) => company.Units.FirstOrDefault(u => u.Id == id)?.ToString() ?? $"#{id}";
        var lines = new List<string>
        {
            deployed != null ? "Deployed on the running contract:" : "Last deployed:",
            $"Main unit: {(squad.Main is { } main ? Name(main) : "none")}",
            squad.Squadmates.Count == 0 ? "No squadmates" : $"Squadmates: {string.Join(", ", squad.Squadmates.Select(Name))}",
            $"Active unit: {UnitBay.ActiveUnit?.ToString() ?? "none"}"
        };
        lines.AddRange(SquadDeployment.Deployed.Select(d => $"In the field: #{d.UnitId} {d.Ally.Describe()}"));
        if (SquadDeployment.LastReport is { } report)
            lines.Add($"Last report: {SquadDeployment.Describe(report)}");
        return string.Join("\n", lines);
    }
}
