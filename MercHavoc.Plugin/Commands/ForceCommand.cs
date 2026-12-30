using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using Units.ComponentSystem;
using UnityEngine;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The running contract's force (<see cref="ForceDirector" />): its status, which of the force content's unit groups the
///     loaded scene has, and fielding a squad. <c>attach</c> gives a board contract a force, from the force content or of a
///     single squad, for testing forces on any contract.
/// </summary>
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._essentialComponents))]
internal sealed class ForceCommand : ICommand
{
    private const string AttachUsage = "attach <n> <force> | attach <n> squad|group <squad or unit group> [count] [pod <at>] [respawn <times|forever> [delay]]";

    private const string ReinforceUsage = "reinforce <n> <squad> <when>[:<value>] [times|forever] [delay] [at] [order] [notice...]";

    public string Name => "force";

    public string Usage => $"[status] | check | catalogue <faction> | contest | opening [watch] | ways [<x>,<y>...] | spawn <squad> [count] [at] [order] [ground|pod] | kill [units] [tag] | escape | contact | {AttachUsage} | {ReinforceUsage} | detach <n>";

    public string Description =>
        "Shows the running contract's force, checks the force content's and faction catalogues' unit groups against the loaded scene, lists a " +
        "faction's catalogue as boards are generated from it with each unit's threat, shows how " +
        "near the force's units are to each objective's place, measures how the next contract's fight opens (watch, before deploying) and " +
        "reports the distances, sight lines and first shots, tells by which ways assaulting squads come in to the protect sites, fields copies " +
        "of a squad through the force director, destroys the force's units (all, or a number, or those with a tag) through their essential " +
        "components or health, lets its convoy escape as if it reached its route's end, brings its columns into contact, gives a board contract a force or adds a " +
        "reinforcement to it (with a loaded outfit).";

    public string Execute(IReadOnlyList<string> args)
    {
        if (!OutfitSession.IsActive)
            throw new CommandException($"{Name} needs a loaded outfit");

        try
        {
            switch (args.Count > 0 ? args[0].ToLowerInvariant() : "status")
            {
                case "status":
                    return ForceDirector.Status();
                case "check":
                    return Check();
                case "catalogue":
                    return Catalogue(args);
                case "contest":
                    return ObjectiveSpots.Report();
                case "opening":
                    if (args.Count < 2 || args[1].ToLowerInvariant() != "watch")
                        return FightOpening.Report();
                    FightOpening.Watch();
                    return "Measuring the opening of the next contract's fight";
                case "ways":
                    return ForceDirector.Ways(args.Skip(1).Select(Place).ToList());
                case "spawn":
                    return Spawn(args);
                case "kill":
                    return Kill(args.Count > 1 ? Number(args[1]) : int.MaxValue, args.Count > 2 ? args[2] : null);
                case "escape":
                    return $"{ForceDirector.EscapeConvoy()} convoy unit(s) escaped";
                case "contact":
                    return $"{ForceDirector.MakeContact()} column(s) in contact";
                case "attach":
                    return Attach(args);
                case "reinforce":
                    return Reinforce(args);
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
        var variants = UnitVariants.Current;
        bool Missing(string unit) => ForceUnit.Variant(unit) is { } variant ? variants.Find(variant) == null
            : ForceUnit.Import(unit) is { } import ? !UnitImports.Available(import) : !loaded.ContainsKey(unit);
        var lines = content.Squads.Select(l => l.Groups.Where(Missing).ToList() is { Count: > 0 } missing
            ? $"squad '{l.Id}': missing {string.Join(", ", missing)}"
            : l.Groups.Where(g => ForceUnit.Import(g) != null && !loaded.ContainsKey(g)).ToList() is { Count: > 0 } imports
                ? $"squad '{l.Id}': not imported {string.Join(", ", imports)}"
                : $"squad '{l.Id}': loaded").ToList();
        lines.AddRange((ContractRules.Content?.Factions ?? []).Where(f => f.Units.Count > 0).Select(f =>
            f.Units.Where(u => Missing(u.Group)).Select(u => $"{u.Id} ({u.Group})").ToList() is { Count: > 0 } missing
                ? $"faction '{f.Id}' catalogue: missing {string.Join(", ", missing)}"
                : $"faction '{f.Id}' catalogue: {f.Units.Count} unit(s) available"));
        lines.Add(UnitCounts(loaded));
        lines.Insert(0, $"{loaded.Count} unit group(s) loaded, {variants.All.Count} variant(s) available");
        lines.Add(ForceDirector.Status());
        return string.Join("\n", lines);
    }

    // Compares the units the catalogues give their loaded unit groups with the cores in the groups' prefabs.
    private static string UnitCounts(IReadOnlyDictionary<string, UnitGroupData> loaded)
    {
        var counts = (ContractRules.Content?.Factions ?? []).SelectMany(f => f.Units, (f, u) => (Faction: f.Id, Unit: u))
            .Where(c => loaded.TryGetValue(c.Unit.Group, out var group) && group.Prefab != null)
            .Select(c => (c.Faction, c.Unit, Cores: loaded[c.Unit.Group].Prefab.GetComponentsInChildren<CoreComponent>(true).Length)).ToList();
        var wrong = counts.Where(c => c.Cores != c.Unit.Units).Select(c => $"{c.Faction} {c.Unit.Id} ({c.Unit.Group}) {c.Unit.Units}, prefab {c.Cores}").ToList();
        return wrong.Count == 0 ? $"unit counts: {counts.Count} group(s) as in their prefabs" : $"unit counts: wrong for {string.Join("; ", wrong)}";
    }

    // "  badger | variant:badger-g2 | tier 1 | line | threat 13 (38,000 Scrip) | from difficulty 1" per unit fielded.
    private static string Catalogue(IReadOnlyList<string> args)
    {
        if (args.Count < 2)
            throw new CommandException("Usage: force catalogue <faction>");
        var faction = OutfitContracts.Installed().Faction(args[1]) ?? throw new CommandException($"No faction '{args[1]}'");
        var listed = ContractRules.Content!.Faction(args[1])!;
        var market = OutfitMarket.Current(out _);

        string Source(CatalogueUnit unit) =>
            unit.Variant is not { } variant ? ""
            : listed.Unit(unit.Id) is { Threat: > 0 } ? " (set)"
            : market?.FindVariant(variant) is { } offer ? FormattableString.Invariant($" ({offer.Price:N0} Scrip)")
            : "";

        var lines = new List<string> { FormattableString.Invariant($"faction '{faction.Id}': {faction.Units.Count} unit(s), vehicle damage {faction.VehicleDamage}, fighting distance {faction.FightingDistance:0.#}, force size {faction.ForceSize}, unit health x{faction.UnitHealth:0.##}") };
        lines.AddRange(faction.Units.Select(unit =>
            $"  {unit.Id} | {unit.Group} | tier {unit.Tier} | {string.Join(", ", unit.Roles)} | threat {unit.Threat}{Source(unit)} | from difficulty {unit.MinDifficulty}{(unit.FightingDistance is { } distance ? FormattableString.Invariant($" | fighting distance {distance:0.#}") : "")}"));
        lines.AddRange(listed.Units.Where(unit => faction.Unit(unit.Id) == null).Select(unit => $"  {unit.Id} | {unit.Group} | left out"));
        return string.Join("\n", lines);
    }

    private static string Spawn(IReadOnlyList<string> args)
    {
        if (args.Count < 2)
            throw new CommandException("Usage: force spawn <squad> [count] [at] [order] [ground|pod]");
        var squad = Squad(args[1]);
        var count = args.Count > 2 ? Number(args[2]) : 1;
        var at = args.Count > 3 ? ForcePlacement.Parse(args[3]) ?? throw new CommandException($"Unknown at '{args[3]}'") : ForcePlacement.Sectors;
        var order = args.Count > 4
            ? Enum.TryParse<ForceOrder>(args[4], true, out var parsed) ? parsed : throw new CommandException($"Unknown order '{args[4]}'")
            : ForceOrder.Defend;
        var entry = args.Count > 5
            ? Enum.TryParse<ForceEntry>(args[5], true, out var parsedEntry) ? parsedEntry : throw new CommandException($"Unknown entry '{args[5]}'")
            : ForceEntry.Ground;

        var groups = ForceDirector.Spawn(new ForceSpawn(squad.Id, squad.Groups, count, at, order, null, false, entry, null, 1));
        return $"Fielded {count} cop{(count == 1 ? "y" : "ies")} of squad '{squad.Id}': {groups} group(s)";
    }

    // Destroys up to count of the force's units through their own death flow (EnemyUnit.Kill).
    private static string Kill(int count, string? tag)
    {
        var units = (tag == null ? ForceDirector.Units() : ForceDirector.Counted(tag)).Take(count).ToList();
        foreach (var unit in units)
            unit.Kill();
        return $"Destroyed {units.Count} unit(s) of the force";
    }

    private static string Attach(IReadOnlyList<string> args)
    {
        if (args.Count < 3)
            throw new CommandException($"Usage: force {AttachUsage}");
        var index = Index(args);
        var contract = OutfitContracts.Board().ElementAtOrDefault(index) ?? throw new CommandException("No such contract on the board");
        var force = args[2].ToLowerInvariant() is "squad" or "group" ? SquadForce(args) : ContentForce(args[2], contract);

        var attached = OutfitContracts.AttachForce(index, force);
        var start = string.Join(", ", force.Start.Select(s => $"{s.Count}x '{s.Squad}'{(s.Target ? " (target)" : "")}{(s.Respawn is { } r ? $" respawn {r.Times?.ToString() ?? "forever"} after {r.DelaySeconds:0.#}s" : "")}"));
        return $"Contract '{attached.Name}' ({attached.Map}) fields force '{force.Id}': start {(start == "" ? "none" : start)}, " +
               $"{force.Reinforcements.Count} reinforcement(s), finite {force.IsFinite}";
    }

    // force reinforce <n> <squad> <when>[:<value>] [times|forever] [delay] [at] [order] [notice...]: adds a reinforcement to
    // the board contract's force, or gives it a force of just that reinforcement.
    private static string Reinforce(IReadOnlyList<string> args)
    {
        if (args.Count < 4)
            throw new CommandException($"Usage: force {ReinforceUsage}");
        var index = Index(args);
        var contract = OutfitContracts.Board().ElementAtOrDefault(index) ?? throw new CommandException("No such contract on the board");
        var squad = Squad(args[2]);
        var when = Trigger(args[3]);
        int? times = args.Count > 4 ? args[4].ToLowerInvariant() == "forever" ? null : Number(args[4]) : 1;
        if (times != 1 && !when.Repeats)
            throw new CommandException($"{when.Kind} can happen only once, so times must be 1");
        var delay = args.Count > 5 ? Number(args[5]) : 0;
        var at = args.Count > 6 ? ForcePlacement.Parse(args[6]) ?? throw new CommandException($"Unknown at '{args[6]}'") : ForcePlacement.Sectors;
        var order = args.Count > 7
            ? Enum.TryParse<ForceOrder>(args[7], true, out var parsed) ? parsed : throw new CommandException($"Unknown order '{args[7]}'")
            : ForceOrder.Defend;
        var notice = args.Count > 8 ? string.Join(" ", args.Skip(8)) : null;

        var reinforcement = new ForceReinforcement(new ForceSpawn(squad.Id, squad.Groups, 1, at, order, null, false, ForceEntry.Ground, null, 1), when, times, delay, notice);
        var force = contract.Force is { } existing
            ? existing with { Reinforcements = existing.Reinforcements.Append(reinforcement).ToList() }
            : new ContractForce($"squad-{squad.Id}", squad.Faction, false, [], [reinforcement], null);
        var attached = OutfitContracts.AttachForce(index, force);
        return $"Contract '{attached.Name}' ({attached.Map}) fields force '{force.Id}' with {force.Reinforcements.Count} reinforcement(s): " +
               string.Join("; ", force.Reinforcements.Select(r => $"'{r.Spawn.Squad}' on {r.When.Kind} {r.When.Objective ?? r.When.Value.ToString(CultureInfo.InvariantCulture)} " +
                                                              $"x{r.Times?.ToString() ?? "forever"} at {r.Spawn.At.Kind} ({r.Spawn.Order})"));
    }

    // <kind>[:<value>]: an objective id, "required" or "any" for the objective kinds, a number for the others.
    private static ForceTrigger Trigger(string text)
    {
        var parts = text.Split([':'], 2);
        if (!Enum.TryParse<ForceTriggerKind>(parts[0], true, out var kind))
            throw new CommandException($"Unknown trigger '{parts[0]}'; one of {string.Join(", ", Enum.GetNames(typeof(ForceTriggerKind)))}");
        var value = parts.Length > 1 ? parts[1] : "";
        if (kind is ForceTriggerKind.ObjectiveCompleted or ForceTriggerKind.ObjectiveFailed or ForceTriggerKind.ObjectiveTaken)
            return value == "" ? throw new CommandException($"{kind} needs an objective id, required or any") : new ForceTrigger(kind, Objective: value);
        if (kind is ForceTriggerKind.ExtractionAvailable or ForceTriggerKind.SquadmateLost or ForceTriggerKind.Contact)
            return new ForceTrigger(kind);
        var minimum = kind == ForceTriggerKind.EnemiesAtMost ? 0 : double.Epsilon;
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && number >= minimum
            ? new ForceTrigger(kind, number)
            : throw new CommandException($"{kind} needs a number{(minimum > 0 ? " above 0" : "")}");
    }

    private static ContractForce ContentForce(string id, Contract contract)
    {
        var content = Content();
        var definition = content.Force(id) ?? throw new CommandException($"No force '{id}' in {ContractRules.ForcesFileName}");
        return content.Resolve(definition, contract.Difficulty, contract.Objectives.Select(o => o.Id).ToList(), SeededRandom.From($"{contract.Id}/force"))
               ?? throw new CommandException($"Force '{id}' has nothing to spawn on contract '{contract.Name}'");
    }

    // force attach <n> squad|group <squad or unit group> [count] [pod <at>] [respawn <times|forever> [delay]]; a unit group by
    // asset name forms a squad of its own, also when no scene loads it.
    private static ContractForce SquadForce(IReadOnlyList<string> args)
    {
        if (args.Count < 4)
            throw new CommandException($"Usage: force {AttachUsage}");
        var squad = args[2].ToLowerInvariant() == "group" ? new ForceSquad(args[3], "", [args[3]]) : Squad(args[3]);
        var count = args.Count > 4 ? Number(args[4]) : 1;
        var next = 5;
        var entry = ForceEntry.Ground;
        var at = ForcePlacement.Sectors;
        if (args.Count > next + 1 && args[next].ToLowerInvariant() == "pod")
        {
            entry = ForceEntry.Pod;
            at = ForcePlacement.Parse(args[next + 1]) ?? throw new CommandException($"Unknown at '{args[next + 1]}'");
            next += 2;
        }

        ForceRespawn? respawn = null;
        if (args.Count > next)
        {
            if (args[next].ToLowerInvariant() != "respawn" || args.Count < next + 2)
                throw new CommandException($"Usage: force {AttachUsage}");
            int? times = args[next + 1].ToLowerInvariant() == "forever" ? null : Number(args[next + 1]);
            var delay = args.Count > next + 2 ? Number(args[next + 2]) : 0;
            respawn = new ForceRespawn(times, delay);
        }

        return new ContractForce($"squad-{squad.Id}", squad.Faction, false,
            [new ForceSpawn(squad.Id, squad.Groups, count, at, ForceOrder.Defend, respawn, respawn == null, entry, null, 1)], [], null);
    }

    private static ForceContent Content() =>
        ContractRules.Forces ?? throw new CommandException($"The force content is unavailable; see the log for {ContractRules.ForcesFileName}");

    private static ForceSquad Squad(string id) =>
        Content().Squad(id) ?? throw new CommandException($"No squad '{id}' in {ContractRules.ForcesFileName}");

    private static int Index(IReadOnlyList<string> args) =>
        args.Count > 1 && int.TryParse(args[1], out var index) ? index : throw new CommandException("Name the board's contract by its number");

    private static int Number(string text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= 0 ? n : throw new CommandException($"'{text}' is not a count");

    private static Vector2 Place(string text)
    {
        var parts = text.Split(',');
        return parts.Length == 2 && float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) &&
               float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
            ? new Vector2(x, y)
            : throw new CommandException($"'{text}' is not a place; write it as x,y");
    }
}
