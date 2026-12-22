using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Reputations;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace MercHavoc.Core.Contracts;

/// <summary>Where spawned groups enter the map.</summary>
[JsonConverter(typeof(StringEnumConverter))]
public enum ForcePlacementKind
{
    /// <summary>The mission's spawn sectors.</summary>
    Sectors,

    /// <summary>A wave spawn area, with the area's incoming markers.</summary>
    WaveArea,

    /// <summary>Near the objective <see cref="ForcePlacement.Target" />.</summary>
    NearObjective,

    /// <summary>Near the extraction.</summary>
    NearExtraction,

    /// <summary>Near the player's unit, at the game's minimum spawn distance.</summary>
    NearPlayer,

    /// <summary>
    ///     Between the player's unit and the delivery point of the cargo it carries (<see cref="WayOut" />); without cargo as
    ///     <see cref="Sectors" />, or as <see cref="NearPlayer" /> by drop pod.
    /// </summary>
    Ahead,

    /// <summary>The spawn sector named <see cref="ForcePlacement.Target" />.</summary>
    Sector,

    /// <summary>
    ///     Near the contract's objectives that have a place, each copy near the one with the fewest copies so far, in the
    ///     band of <see cref="GuardPosts" />.
    /// </summary>
    Objectives,

    /// <summary>Near the contract's site (<see cref="Contract.Site" />).</summary>
    Site,

    /// <summary>At the point drawn for the contract (<see cref="Contract.Points" />).</summary>
    Points,

    /// <summary>At the contract's point named <see cref="ForcePlacement.Target" />.</summary>
    Point,

    /// <summary>
    ///     Round the standing sites of the contract's protect objectives: a drop pod just beyond their turrets
    ///     (<see cref="SitePods" />), guns at firing distance (<see cref="GunLine" />).
    /// </summary>
    AroundSites
}

/// <summary>Where spawned groups enter the map.</summary>
/// <param name="Kind">The kind of place.</param>
/// <param name="Target">The objective id, sector or point name for the kinds that name one; null otherwise.</param>
public sealed record ForcePlacement(ForcePlacementKind Kind, string? Target = null)
{
    /// <summary>The mission's spawn sectors, the default.</summary>
    public static readonly ForcePlacement Sectors = new(ForcePlacementKind.Sectors);

    /// <summary>True when an objective can be placed there: at a place of the map, not one that follows from the mission's play.</summary>
    [JsonIgnore]
    public bool TakesObjectives => Kind is not (ForcePlacementKind.NearPlayer or ForcePlacementKind.Ahead or ForcePlacementKind.Objectives or ForcePlacementKind.AroundSites);

    /// <summary>
    ///     The placement written as <paramref name="at" /> in the force content (<c>sectors</c>, <c>waveArea</c>,
    ///     <c>nearObjective:&lt;id&gt;</c>, <c>nearExtraction</c>, <c>nearPlayer</c>, <c>ahead</c>,
    ///     <c>sector:&lt;name&gt;</c>, <c>objectives</c>, <c>site</c>, <c>points</c>,
    ///     <c>point:&lt;name&gt;</c>, <c>aroundSites</c>), or null if it is none of them.
    /// </summary>
    public static ForcePlacement? Parse(string at)
    {
        var parts = at.Split([':'], 2);
        var target = parts.Length == 2 ? parts[1] : null;
        ForcePlacementKind? kind = parts[0] switch
        {
            "sectors" => ForcePlacementKind.Sectors,
            "waveArea" => ForcePlacementKind.WaveArea,
            "nearObjective" => ForcePlacementKind.NearObjective,
            "nearExtraction" => ForcePlacementKind.NearExtraction,
            "nearPlayer" => ForcePlacementKind.NearPlayer,
            "ahead" => ForcePlacementKind.Ahead,
            "sector" => ForcePlacementKind.Sector,
            "objectives" => ForcePlacementKind.Objectives,
            "site" => ForcePlacementKind.Site,
            "points" => ForcePlacementKind.Points,
            "point" => ForcePlacementKind.Point,
            "aroundSites" => ForcePlacementKind.AroundSites,
            _ => null
        };
        var named = kind is ForcePlacementKind.NearObjective or ForcePlacementKind.Sector or ForcePlacementKind.Point;
        return kind == null || named != !string.IsNullOrEmpty(target) ? null : new ForcePlacement(kind.Value, target);
    }
}

/// <summary>What spawned groups do.</summary>
[JsonConverter(typeof(StringEnumConverter))]
public enum ForceOrder
{
    /// <summary>Hold their sector, as the game's own groups do.</summary>
    Defend,

    /// <summary>Join the sectors under attack.</summary>
    Reinforce,

    /// <summary>Close on the player's unit.</summary>
    Hunt,

    /// <summary>
    ///     Drive the force's convoy route (<see cref="ConvoyRoute" />) from its start, firing on what they see on the way;
    ///     a unit that reaches the route's end escapes (<see cref="ForceTargets.Escape" />).
    /// </summary>
    Convoy,

    /// <summary>
    ///     Keep station around the lead of their column's convoy (<see cref="ForceSpawn.Column" />, <see cref="EscortFormation" />),
    ///     firing on what they see; close on the player's unit once no convoy unit of it is left in the field.
    /// </summary>
    Escort,

    /// <summary>Attack the sites of the contract's active protect objectives; close on the player's unit when none stands.</summary>
    Assault,

    /// <summary>
    ///     Hold a post near one of the contract's objectives (<see cref="GuardPosts" />): the one the copy entered near, else
    ///     the one nearest where it entered; hold their sector as <see cref="Defend" /> when no objective has a place.
    /// </summary>
    Guard,

    /// <summary>
    ///     Walk a route through posts near the contract's objectives (<see cref="PatrolRoute" />), engaging what they meet; through
    ///     the sectors' defend points when no objective has a place.
    /// </summary>
    Patrol,

    /// <summary>
    ///     Guard a post, at the site for a copy placed there, without being called away: alerts about what is farther than
    ///     <see cref="GuardPosts.Outer" /> from the post aren't answered.
    /// </summary>
    Hold,

    /// <summary>
    ///     Hold the ground they entered on as <see cref="Hold" /> does, while the units tagged <see cref="ForceSpawn.GunTag" />
    ///     shell the contract's standing protect sites (<see cref="GunFire" />).
    /// </summary>
    Shell
}

/// <summary>How spawned groups enter the map.</summary>
[JsonConverter(typeof(StringEnumConverter))]
public enum ForceEntry
{
    /// <summary>At a spawn point of the placement, out of the player's sight, as the game's own groups do.</summary>
    Ground,

    /// <summary>
    ///     In one of the game's support drop pods, seen coming down: near the placement's objective, extraction or player's
    ///     unit (<see cref="PodLanding" />), else at its spawn point; the groups come out as the pod opens.
    /// </summary>
    Pod
}

/// <summary>Spawning a group again once all its units are destroyed.</summary>
/// <param name="Times">How many times; null for without end.</param>
/// <param name="DelaySeconds">Seconds between the last unit's destruction and the respawn.</param>
public sealed record ForceRespawn(int? Times, double DelaySeconds);

/// <summary>Groups a contract's force spawns together.</summary>
/// <param name="Squad">The squad's content id.</param>
/// <param name="Groups">
///     The units of one copy of the squad (<see cref="ForceUnit" />): the game's unit group asset names, variants as
///     <c>variant:&lt;id&gt;</c> and imported units as <c>import:&lt;id&gt;</c>.
/// </param>
/// <param name="Count">How many copies of the squad to spawn.</param>
/// <param name="At">Where they enter the map.</param>
/// <param name="Order">What they do.</param>
/// <param name="Respawn">Spawning them again once destroyed, or null for never.</param>
/// <param name="Target">
///     True when its units are targets: the contract's elimination objectives count them (<see cref="ForceTargets" />). A
///     spawn that respawns is never a target.
/// </param>
/// <param name="Entry">How they enter the map.</param>
/// <param name="Tag">
///     A name the contract's destroy objectives (<see cref="ObjectiveKind.Destroy" />) count its units by, or null. A spawn
///     that respawns has none.
/// </param>
/// <param name="Speed">
///     The factor on its units' speed, for <see cref="ForceOrder.Convoy" /> and <see cref="ForceOrder.Escort" />; a
///     variant's vehicle drives no faster than it can.
/// </param>
public sealed record ForceSpawn(
    string Squad,
    IReadOnlyList<string> Groups,
    int Count,
    ForcePlacement At,
    ForceOrder Order,
    ForceRespawn? Respawn,
    bool Target,
    ForceEntry Entry,
    string? Tag,
    double Speed)
{
    /// <summary>
    ///     For each of its groups, a name objectives count one of the group's units by, the largest, or null for none; null
    ///     when no group has one. A spawn that respawns has none.
    /// </summary>
    public IReadOnlyList<string?>? GroupTags { get; init; }

    /// <summary>What its units do from their column's contact on, for <see cref="ForceOrder.Convoy" /> and <see cref="ForceOrder.Escort" />; null for nothing new.</summary>
    public ContactReaction? OnContact { get; init; }

    /// <summary>
    ///     The column its units are in, for <see cref="ForceOrder.Convoy" /> and <see cref="ForceOrder.Escort" />: escorts keep to
    ///     the convoy units of theirs. Null for the force's unnamed one.
    /// </summary>
    public string? Column { get; init; }

    /// <summary>The tag of the units that shell the sites in a spawn that is to <see cref="ForceOrder.Shell" /> them.</summary>
    public const string GunTag = "gun";

    /// <summary>The tags some of its units are counted by, each once.</summary>
    [JsonIgnore]
    public IEnumerable<string> Tags => (GroupTags ?? []).Append(Tag).OfType<string>().Distinct();

    /// <summary>True when it respawns without end.</summary>
    [JsonIgnore]
    public bool RespawnsEndlessly => Respawn is { Times: null };

    /// <summary>True when an objective of <paramref name="tag" /> counts units of it: tagged so, or targets for null.</summary>
    public bool Counts(string? tag) => tag == null ? Target : Tags.Contains(tag);

    /// <summary>
    ///     How many units of it an objective of <paramref name="tag" /> counts, a group being as many as
    ///     <paramref name="units" /> says, one without it.
    /// </summary>
    public int Counted(string? tag, Func<string, int>? units = null) =>
        Count * (Counts(tag, Target, Tag) ? Groups.Sum(g => units?.Invoke(g) ?? 1) : tag == null ? 0 : (GroupTags ?? []).Count(t => t == tag));

    /// <summary>
    ///     True when a destroy objective of <paramref name="tag" /> counts all the units of a spawn that is a
    ///     <paramref name="target" /> or not and has <paramref name="spawnTag" />.
    /// </summary>
    internal static bool Counts(string? tag, bool target, string? spawnTag) => tag == null ? target : spawnTag == tag;
}

/// <summary>A spawn of a contract's force that waits for a mission event.</summary>
/// <param name="Spawn">What spawns, where, and what it does.</param>
/// <param name="When">What it waits for.</param>
/// <param name="Times">How many times it fires; null for without end.</param>
/// <param name="DelaySeconds">Seconds between firing and spawning.</param>
/// <param name="Notice">Text shown to the player when it spawns, or null.</param>
public sealed record ForceReinforcement(ForceSpawn Spawn, ForceTrigger When, int? Times, double DelaySeconds, string? Notice)
{
    /// <summary>True when it brings in enemies without end.</summary>
    [JsonIgnore]
    public bool IsEndless => Times == null || Spawn.RespawnsEndlessly;
}

/// <summary>The recipe a generated force came from and its size at the start, kept for logs, debugging and intel.</summary>
/// <param name="Recipe">The recipe's content id.</param>
/// <param name="Kind">The recipe's label, the force kind.</param>
/// <param name="StartSquads">Squad copies the start fields.</param>
/// <param name="StartUnits">Units the start fields.</param>
/// <param name="StartThreat">Threat the start spends.</param>
public sealed record ForceOrigin(string Recipe, string Kind, int StartSquads, int StartUnits, int StartThreat);

/// <summary>
///     The enemy force of a contract, resolved when the contract was generated: from a hand-written force in the force
///     content (<see cref="ForceContent" />), squads by group names and counts by difficulty, or generated from a force
///     recipe and the target's catalogue (<see cref="Forces.ForceGenerator" />). It is kept with the contract, so content
///     edits don't change it.
/// </summary>
/// <param name="Id">The hand-written force's or the recipe's content id.</param>
/// <param name="Faction">The faction its squads belong to.</param>
/// <param name="Ambient">True when the mission's own spawning keeps running alongside the force.</param>
/// <param name="Start">What spawns when the mission starts.</param>
/// <param name="Reinforcements">What spawns on mission events.</param>
/// <param name="Origin">What a generated force came from; null for a hand-written force.</param>
/// <param name="Hostility">The hostility whose spawns (<see cref="Forces.HostilitySpawn" />) are among its reinforcements.</param>
public sealed record ContractForce(
    string Id,
    string Faction,
    bool Ambient,
    IReadOnlyList<ForceSpawn> Start,
    IReadOnlyList<ForceReinforcement> Reinforcements,
    ForceOrigin? Origin,
    Hostility Hostility = Hostility.None)
{
    /// <summary>
    ///     True when the force fields a finite number of enemies: it isn't ambient, nothing respawns without end and every
    ///     reinforcement fires a bounded number of times. It is conservative: a <c>"forever"</c> trigger counts as endless
    ///     even where the mission bounds it, as with <see cref="ForceTriggerKind.ObjectiveCompleted" /> on any or required
    ///     objectives, or <see cref="ForceTriggerKind.SquadmateLost" />; such content states a <c>times</c> to stay finite.
    /// </summary>
    [JsonIgnore]
    public bool IsFinite => !Ambient && !Start.Any(s => s.RespawnsEndlessly) && !Reinforcements.Any(r => r.IsEndless);

    /// <summary>The game's unit group asset names it spawns, each once.</summary>
    [JsonIgnore]
    public IReadOnlyList<string> GroupNames => Units().Where(u => ForceUnit.Variant(u) == null && ForceUnit.Import(u) == null).ToList();

    /// <summary>The ids of the variants it spawns (<see cref="ForceUnit" />), each once.</summary>
    [JsonIgnore]
    public IReadOnlyList<string> Variants => Units().Select(ForceUnit.Variant).Where(v => v != null).Select(v => v!).ToList();

    /// <summary>The ids of the imported units it spawns (<see cref="ForceUnit" />), each once.</summary>
    [JsonIgnore]
    public IReadOnlyList<string> Imports => Units().Select(ForceUnit.Import).Where(i => i != null).Select(i => i!).ToList();

    private IEnumerable<string> Units() => Start.Concat(Reinforcements.Select(r => r.Spawn)).SelectMany(s => s.Groups).Distinct();

    /// <summary>True when a start spawn or reinforcement is a target (<see cref="ForceSpawn.Target" />).</summary>
    [JsonIgnore]
    public bool HasTargets => Fields(null);

    /// <summary>
    ///     True when a start spawn or reinforcement has units a destroy objective of <paramref name="tag" /> counts
    ///     (<see cref="ForceSpawn.Counts(string)" />).
    /// </summary>
    public bool Fields(string? tag) => Start.Concat(Reinforcements.Select(r => r.Spawn)).Any(s => s.Counts(tag));

    /// <summary>
    ///     At least how many units an objective of <paramref name="tag" /> counts once the start and each reinforcement were
    ///     fielded once; with <paramref name="stage" /> only the reinforcements that come whatever happens, for an objective of
    ///     that stage (<see cref="ForceTrigger.IsCertain" />).
    /// </summary>
    public int Counted(string? tag, int? stage = null) =>
        Start.Sum(s => s.Counted(tag)) + Reinforcements.Where(r => stage == null || r.When.IsCertain(stage.Value)).Sum(r => r.Spawn.Counted(tag));

    /// <summary>
    ///     At most how many units an objective of <paramref name="tag" /> counts in all firings, a group being as many as
    ///     <paramref name="units" /> says, up to <paramref name="cap" />.
    /// </summary>
    public int MostCounted(string? tag, Func<string, int> units, int cap)
    {
        long fielded = Start.Sum(s => s.Counted(tag, units));
        foreach (var wave in Reinforcements)
            fielded += (long)wave.Spawn.Counted(tag, units) * (wave.Times ?? cap);
        return (int)Math.Min(fielded, cap);
    }
}
