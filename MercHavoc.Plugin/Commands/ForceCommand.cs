using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using Units.ComponentSystem;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The running contract's force (<see cref="ForceDirector" />): its status, which of the force content's unit groups the
///     loaded scene has, and fielding a lance. <c>attach</c> gives a board contract a force, from the force content or of a
///     single lance, for testing forces on any contract.
/// </summary>
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._essentialComponents))]
internal sealed class ForceCommand : ICommand
{
    private const string AttachUsage = "attach <n> <force> | attach <n> lance|group <lance or unit group> [count] [respawn <times|forever> [delay]]";

    public string Name => "force";

    public string Usage => $"[status] | check | spawn <lance> [count] [at] [order] | kill [units] | {AttachUsage} | detach <n>";

    public string Description =>
        "Shows the running contract's force, checks the force content's unit groups against the loaded scene, fields copies " +
        "of a lance through the force director, destroys the force's units (all, or a number) through their essential " +
        "components, or gives a board contract a force (merc mode only).";

    public string Execute(IReadOnlyList<string> args)
    {
        if (!MercMode.State.IsActive)
            throw new CommandException($"{Name} runs only in merc mode");

        try
        {
            switch (args.Count > 0 ? args[0].ToLowerInvariant() : "status")
            {
                case "status":
                    return ForceDirector.Status();
                case "check":
                    return Check();
                case "spawn":
                    return Spawn(args);
                case "kill":
                    return Kill(args.Count > 1 ? Number(args[1]) : int.MaxValue);
                case "attach":
                    return Attach(args);
                case "detach":
                    var detached = OutfitContracts.AttachForce(Index(args), null);
                    return $"Contract '{detached.Name}' fields the map's own spawning";
                default:
                    throw new CommandException($"Usage: {Name} {Usage}");
            }
        }
        catch (InvalidOperationException e)
        {
            throw new CommandException(e.Message);
        }
    }

    private static string Check()
    {
        var content = Content();
        var loaded = ForceDirector.LoadedGroups();
        var lines = content.Lances.Select(l => l.Groups.Where(g => !loaded.ContainsKey(g)).ToList() is { Count: > 0 } missing
            ? $"lance '{l.Id}': missing {string.Join(", ", missing)}"
            : $"lance '{l.Id}': loaded").ToList();
        lines.Insert(0, $"{loaded.Count} unit group(s) loaded");
        lines.Add(ForceDirector.Status());
        return string.Join("\n", lines);
    }

    private static string Spawn(IReadOnlyList<string> args)
    {
        if (args.Count < 2)
            throw new CommandException("Usage: force spawn <lance> [count] [at] [order]");
        var lance = Lance(args[1]);
        var count = args.Count > 2 ? Number(args[2]) : 1;
        var at = args.Count > 3 ? ForcePlacement.Parse(args[3]) ?? throw new CommandException($"Unknown at '{args[3]}'") : ForcePlacement.Sectors;
        var order = args.Count > 4
            ? Enum.TryParse<ForceOrder>(args[4], true, out var parsed) ? parsed : throw new CommandException($"Unknown order '{args[4]}'")
            : ForceOrder.Defend;

        var groups = ForceDirector.Spawn(new ForceSpawn(lance.Id, lance.Groups, count, at, order));
        return $"Fielded {count} cop{(count == 1 ? "y" : "ies")} of lance '{lance.Id}': {groups} group(s)";
    }

    // Destroys the essential components of up to count of the force's units, so they die through the game's own core flow.
    private static string Kill(int count)
    {
        var units = ForceDirector.Units().Take(count).ToList();
        foreach (var component in units.SelectMany(core => core._essentialComponents).Where(c => c != null && !c.IsDestroyed))
            component.DestroyComponent();
        return $"Destroyed {units.Count} unit(s) of the force";
    }

    private static string Attach(IReadOnlyList<string> args)
    {
        if (args.Count < 3)
            throw new CommandException($"Usage: force {AttachUsage}");
        var index = Index(args);
        var contract = OutfitContracts.Board().ElementAtOrDefault(index) ?? throw new CommandException("No such contract on the board");
        var force = args[2].ToLowerInvariant() is "lance" or "group" ? LanceForce(args) : ContentForce(args[2], contract);

        var attached = OutfitContracts.AttachForce(index, force);
        var start = string.Join(", ", force.Start.Select(s => $"{s.Count}x '{s.Lance}'{(s.Target ? " (target)" : "")}{(s.Respawn is { } r ? $" respawn {r.Times?.ToString() ?? "forever"} after {r.DelaySeconds:0.#}s" : "")}"));
        return $"Contract '{attached.Name}' ({attached.Map}) fields force '{force.Id}': start {(start == "" ? "none" : start)}, " +
               $"{force.Reinforcements.Count} reinforcement(s), finite {force.IsFinite}";
    }

    private static ContractForce ContentForce(string id, Contract contract)
    {
        var content = Content();
        var definition = content.Force(id) ?? throw new CommandException($"No force '{id}' in {ContractRules.ForcesFileName}");
        return content.Resolve(definition, contract.Difficulty, contract.Objectives.Select(o => o.Id).ToList(), SeededRandom.From($"{contract.Id}/force"))
               ?? throw new CommandException($"Force '{id}' has nothing to spawn on contract '{contract.Name}'");
    }

    // force attach <n> lance|group <lance or unit group> [count] [respawn <times|forever> [delay]]; a unit group by asset name
    // forms a lance of its own, also when no scene loads it.
    private static ContractForce LanceForce(IReadOnlyList<string> args)
    {
        if (args.Count < 4)
            throw new CommandException($"Usage: force {AttachUsage}");
        var lance = args[2].ToLowerInvariant() == "group" ? new Lance(args[3], "", [args[3]]) : Lance(args[3]);
        var count = args.Count > 4 ? Number(args[4]) : 1;
        ForceRespawn? respawn = null;
        if (args.Count > 5)
        {
            if (args[5].ToLowerInvariant() != "respawn" || args.Count < 7)
                throw new CommandException($"Usage: force {AttachUsage}");
            int? times = args[6].ToLowerInvariant() == "forever" ? null : Number(args[6]);
            var delay = args.Count > 7 ? Number(args[7]) : 0;
            respawn = new ForceRespawn(times, delay);
        }

        return new ContractForce($"lance-{lance.Id}", lance.Faction, false,
            [new ForceSpawn(lance.Id, lance.Groups, count, ForcePlacement.Sectors, ForceOrder.Defend, respawn, respawn == null)], []);
    }

    private static ForceContent Content() =>
        ContractRules.Forces ?? throw new CommandException($"The force content is unavailable; see the log for {ContractRules.ForcesFileName}");

    private static Lance Lance(string id) =>
        Content().Lance(id) ?? throw new CommandException($"No lance '{id}' in {ContractRules.ForcesFileName}");

    private static int Index(IReadOnlyList<string> args) =>
        args.Count > 1 && int.TryParse(args[1], out var index) ? index : throw new CommandException("Name the board's contract by its number");

    private static int Number(string text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= 0 ? n : throw new CommandException($"'{text}' is not a count");
}
