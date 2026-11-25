using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>Units of one faction that a force spawns together.</summary>
/// <param name="Id">Content id.</param>
/// <param name="Faction">The faction's content id.</param>
/// <param name="Groups">Its units (<see cref="ForceUnit" />): the game's unit group asset names, <c>variant:&lt;id&gt;</c> or <c>import:&lt;id&gt;</c>.</param>
public sealed record ForceSquad(string Id, string Faction, IReadOnlyList<string> Groups)
{
    /// <summary>The ids of the variants it fields.</summary>
    public IEnumerable<string> Variants => Groups.Select(ForceUnit.Variant).Where(id => id != null).Select(id => id!).Distinct();
}

/// <summary>A spawn of a force definition.</summary>
/// <param name="Squad">The squad's id.</param>
/// <param name="Count">
///     How many copies of the squad: <see cref="IntRange.Min" /> at difficulty 1 up to <see cref="IntRange.Max" /> at 10.
/// </param>
/// <param name="At">Where they enter the map.</param>
/// <param name="Order">What they do.</param>
/// <param name="Respawn">Spawning them again once destroyed, or null for never.</param>
/// <param name="Target">True when its units are targets of the contract's elimination objectives (<see cref="ForceSpawn.Target" />).</param>
/// <param name="Entry">How they enter the map.</param>
/// <param name="Tag">The name destroy objectives count its units by (<see cref="ForceSpawn.Tag" />), or null.</param>
/// <param name="Speed">The factor on its units' speed (<see cref="ForceSpawn.Speed" />).</param>
/// <param name="OnContact">What its units do from contact on (<see cref="ForceSpawn.OnContact" />), or null.</param>
/// <param name="Column">The column its units are in (<see cref="ForceSpawn.Column" />), or null.</param>
public sealed record SpawnDefinition(
    string Squad,
    IntRange Count,
    ForcePlacement At,
    ForceOrder Order,
    ForceRespawn? Respawn,
    bool Target = false,
    ForceEntry Entry = ForceEntry.Ground,
    string? Tag = null,
    double Speed = 1,
    ContactReaction? OnContact = null,
    string? Column = null)
{
    /// <summary>Its copies at <paramref name="difficulty" />; a fraction is rounded up with that probability.</summary>
    internal double Copies(int difficulty) => Count.Min + (Count.Max - Count.Min) * (Math.Clamp(difficulty, 1, 10) - 1) / 9.0;
}

/// <summary>A reinforcement of a force definition.</summary>
/// <param name="Spawn">What spawns.</param>
/// <param name="When">What it waits for.</param>
/// <param name="Times">How many times it fires; null for without end.</param>
/// <param name="DelaySeconds">Seconds between firing and spawning.</param>
/// <param name="Notice">Text shown to the player when it spawns, or null.</param>
public sealed record ReinforcementDefinition(SpawnDefinition Spawn, ForceTrigger When, int? Times, double DelaySeconds, string? Notice);

/// <summary>An enemy force contracts can field.</summary>
/// <param name="Id">Content id.</param>
/// <param name="Faction">The faction its squads belong to.</param>
/// <param name="Ambient">True when the mission's own spawning keeps running alongside the force.</param>
/// <param name="Start">What spawns when the mission starts.</param>
/// <param name="Reinforcements">What spawns on mission events.</param>
public sealed record ForceDefinition(
    string Id,
    string Faction,
    bool Ambient,
    IReadOnlyList<SpawnDefinition> Start,
    IReadOnlyList<ReinforcementDefinition> Reinforcements)
{
    /// <summary>False when it is left out of contracts because a variant it fields can't be spawned (<see cref="ForceContent.Fielding" />).</summary>
    public bool Spawnable { get; init; } = true;

    /// <summary>Its start spawns, then its reinforcements' spawns.</summary>
    public IEnumerable<SpawnDefinition> Spawns => Start.Concat(Reinforcements.Select(r => r.Spawn));

    /// <summary>The objective ids its spawns refer to, by placement or trigger.</summary>
    public IEnumerable<string> ObjectiveIds() =>
        Start.Select(s => ObjectiveOf(s.At))
            .Concat(Reinforcements.SelectMany(r => new[] { ObjectiveOf(r.Spawn.At), r.When.ObjectiveId }))
            .Where(id => id != null)
            .Select(id => id!)
            .Distinct();

    /// <summary>True when a spawn has units a destroy objective of <paramref name="tag" /> counts: tagged so, or a target for null.</summary>
    public bool Fields(string? tag) => Spawns.Any(s => ForceSpawn.Counts(tag, s.Target, s.Tag));

    /// <summary>
    ///     At least how many units <paramref name="objective" /> counts in every contract of <paramref name="difficulty" />, a
    ///     group being one or more. One that needs a number of them doesn't count spawns that name an objective, which a
    ///     contract can lack, and reinforcements that may never come (<see cref="ForceTrigger.IsCertain" />).
    /// </summary>
    internal int Counted(ObjectiveOption objective, int difficulty, IReadOnlyList<ForceSquad> squads)
    {
        var (tag, number) = (objective.Spec!.Tag, objective.Spec.NeedsNumber);
        return Start.Concat(Reinforcements.Where(r => !number || r.When.IsCertain(objective.Stage)).Select(r => r.Spawn))
            .Where(s => ForceSpawn.Counts(tag, s.Target, s.Tag) && !(number && ObjectiveOf(s.At) != null))
            .Sum(s => (int)Math.Floor(s.Copies(difficulty)) * (squads.FirstOrDefault(l => l.Id == s.Squad)?.Groups.Count ?? 0));
    }

    /// <summary>True when contracts field a finite number of its enemies (<see cref="ContractForce.IsFinite" />).</summary>
    public bool IsFinite =>
        !Ambient && !Start.Any(s => s.Respawn is { Times: null }) && !Reinforcements.Any(r => r.Times == null || r.Spawn.Respawn is { Times: null });

    internal static string? ObjectiveOf(ForcePlacement at) => at.Kind == ForcePlacementKind.NearObjective ? at.Target : null;
}

/// <summary>The force content: squads and the forces built from them (<see cref="ForceFile" />).</summary>
public sealed class ForceContent(IReadOnlyList<ForceSquad> squads, IReadOnlyList<ForceDefinition> forces)
{
    /// <summary>All squads.</summary>
    public IReadOnlyList<ForceSquad> Squads { get; } = squads;

    /// <summary>All forces.</summary>
    public IReadOnlyList<ForceDefinition> Forces { get; } = forces;

    /// <summary>The squad with <paramref name="id" />, or null.</summary>
    public ForceSquad? Squad(string id) => Squads.FirstOrDefault(l => l.Id == id);

    /// <summary>The force with <paramref name="id" />, or null.</summary>
    public ForceDefinition? Force(string id) => Forces.FirstOrDefault(f => f.Id == id);

    /// <summary>
    ///     This content with the forces that field a variant that isn't <paramref name="spawnable" /> left out of contracts
    ///     (<see cref="ForceDefinition.Spawnable" />). <paramref name="notes" /> has one info line per force left out.
    /// </summary>
    public ForceContent Fielding(Func<string, bool> spawnable, out IReadOnlyList<string> notes)
    {
        var lines = new List<string>();
        notes = lines;
        return new ForceContent(Squads, Forces.Select(Checked).ToList());

        ForceDefinition Checked(ForceDefinition force)
        {
            var missing = force.Spawns.SelectMany(s => Squad(s.Squad)!.Variants).FirstOrDefault(id => !spawnable(id));
            if (missing != null)
                lines.Add($"Force '{force.Id}' is left out: its variant '{missing}' can't be spawned");
            return force with { Spawnable = missing == null };
        }
    }

    /// <summary>
    ///     <paramref name="force" /> as fielded by a contract of <paramref name="difficulty" /> with
    ///     <paramref name="objectiveIds" />: each count scaled from its minimum at difficulty 1 to its maximum at 10, a
    ///     fraction rounded up with that probability, drawn from <paramref name="random" />. Spawns that come to no copies, or
    ///     that refer to an objective the contract doesn't have, are left out. Null when nothing is left to spawn, so the
    ///     contract keeps the map's own spawning.
    /// </summary>
    public ContractForce? Resolve(ForceDefinition force, int difficulty, IReadOnlyCollection<string> objectiveIds, SeededRandom random)
    {
        var start = force.Start
            .Where(s => Fits(s, null, objectiveIds))
            .Select(s => ResolveSpawn(s, difficulty, random))
            .Where(s => s.Count > 0)
            .ToList();
        var reinforcements = force.Reinforcements
            .Where(r => Fits(r.Spawn, r.When, objectiveIds))
            .Select(r => new ForceReinforcement(ResolveSpawn(r.Spawn, difficulty, random), r.When, r.Times, r.DelaySeconds, r.Notice))
            .Where(r => r.Spawn.Count > 0)
            .ToList();
        return start.Count == 0 && reinforcements.Count == 0
            ? null
            : new ContractForce(force.Id, force.Faction, force.Ambient, start, reinforcements, null);
    }

    private static bool Fits(SpawnDefinition spawn, ForceTrigger? when, IReadOnlyCollection<string> objectiveIds) =>
        new[] { ForceDefinition.ObjectiveOf(spawn.At), when?.ObjectiveId }.All(id => id == null || objectiveIds.Contains(id));

    private ForceSpawn ResolveSpawn(SpawnDefinition spawn, int difficulty, SeededRandom random)
    {
        var scaled = spawn.Copies(difficulty);
        var whole = (int)Math.Floor(scaled);
        var count = whole + (random.Chance(scaled - whole) ? 1 : 0);
        return new ForceSpawn(spawn.Squad, Squad(spawn.Squad)!.Groups, count, spawn.At, spawn.Order, spawn.Respawn, spawn.Target, spawn.Entry, spawn.Tag,
            spawn.Speed)
        {
            OnContact = spawn.OnContact,
            Column = spawn.Column
        };
    }
}
