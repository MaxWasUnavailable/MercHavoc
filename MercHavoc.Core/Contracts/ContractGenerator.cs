using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Forces;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Worlds;

namespace MercHavoc.Core.Contracts;

/// <summary>A target faction a template isn't offered against, because it can't field the template's forces or recipes.</summary>
/// <param name="TemplateId">The template.</param>
/// <param name="FactionId">The faction.</param>
public sealed record WithheldTarget(string TemplateId, string FactionId);

/// <summary>
///     Generates contracts from templates, seeded. A board (<see cref="GenerateBoard" />) follows the outfit's reputation:
///     an employer, a difficulty its standing band offers below the ceiling, then a template of the employer that covers
///     it. <see cref="Generate(long, int, Reputation)" /> draws evenly instead: a template, an employer that posts it and a
///     difficulty of the template's range. An employer posts a template when it is hostile to one of its targets. The rest
///     is the same: a target the employer is hostile to, 2 to 3 of the template's objectives (fewer when it has fewer,
///     more when it has more that the game mode adds, which are always included, and all of a staged template's) with at
///     least one required, a time limit
///     if the template has one, a salvage share, pay scaled by difficulty, employer, standing band and force recipe, the
///     stakes, and what a hostile target sends on top of its force. Each of the template's vars gets a word from a sequence
///     of its own seeded by the contract's id, and objective labels and notices are filled (<see cref="BriefingText.Filled" />).
///     <para>
///         The force comes from a sequence seeded by the contract's id, so the rest of the board doesn't depend on it: a
///         hand-written force of the target's faction among the template's whose variants can be spawned
///         (<see cref="ForceContent.Resolve" />); else one generated from the template's recipe, or a recipe of its mission
///         type picked by weight and the target's factor on it (<see cref="Faction.RecipeFactors" />), and the target's
///         catalogue (<see cref="ForceGenerator" />), another of the type's recipes
///         when that draw fields nothing; else none, and the map's own spawning. An ambient recipe keeps the map's own
///         spawning, so it is used only against a target the map fields: its native faction, or one with an enemy type. A
///         template isn't offered against a target none of whose listed hand-written forces can be spawned; with none
///         listed, against one whose catalogue can't field its recipes at every difficulty of its range, nor, without
///         recipes, against one the map doesn't field, such as a faction of variants (<see cref="Withheld" />).
///     </para>
///     <para>
///         Half the contracts turn their map (<see cref="Contract.Turned" />), from a sequence of their own, unless the
///         template keeps it as made (<see cref="ContractTemplate.AsMade" />).
///     </para>
///     <para>
///         Some contracts have a twist (<see cref="TwistContent" />), from a sequence of their own: at most one, of those whose
///         conditions the contract meets and whose change it can take (<see cref="TwistChange" />), with the twist's factor on
///         the pay. Duels and the easy contract of a board have none.
///     </para>
///     <para>
///         The outfit's squad limit leaves out the templates of duels with more units, and the twists that wouldn't make its
///         squad smaller.
///     </para>
///     <para>
///         A target that keeps standing adds the spawns of its hostility (<see cref="Reputation.HostilityOf" />,
///         <see cref="ForceGenerator.HostilitySpawns" />) to the reinforcements of the force, from a sequence of their own,
///         so the force is the same without them. Duels (the mission type, or a recipe with
///         <see cref="ForceRecipe.StartUnits" />) and contracts without a force take none. They are kept with the contract,
///         so a later change of standing doesn't move them.
///     </para>
/// </summary>
public sealed class ContractGenerator
{
    /// <summary>The contracts of one mission type a board holds while templates of others are left.</summary>
    private const int MaxOfAType = 2;

    private readonly ContractContent _content;
    private readonly ForceContent? _forces;
    private readonly ForceGenerator? _generator;
    // The templates a board draws for its places apart from the frontline ones.
    private readonly List<ContractTemplate> _ordinary;
    private readonly int _squadLimit;
    private readonly Dictionary<string, IReadOnlyList<string>> _targets = new();
    private readonly IReadOnlyList<ContractTemplate> _templates;
    private readonly TwistContent? _twists;

    /// <summary>
    ///     Generates from <paramref name="templates" />, a subset of <paramref name="content" />'s templates, with the
    ///     hand-written forces of <paramref name="forces" />, the recipes of <paramref name="recipes" /> and the twists of
    ///     <paramref name="twists" />; without one of them, contracts have none of that kind. The outfit fields at most
    ///     <paramref name="squadLimit" /> units in one squad; left out, there is no limit.
    /// </summary>
    /// <exception cref="ArgumentException">No template can be offered.</exception>
    public ContractGenerator(ContractContent content, IReadOnlyList<ContractTemplate> templates, ForceContent? forces = null, ForceRecipes? recipes = null,
        TwistContent? twists = null, int squadLimit = int.MaxValue)
    {
        _content = content;
        _forces = forces;
        _twists = twists;
        _squadLimit = squadLimit;
        _generator = recipes == null ? null : new ForceGenerator(recipes);

        var fitting = templates.Where(t => !IsOversizedDuel(t)).ToList();
        var withheld = new List<WithheldTarget>();
        foreach (var template in fitting)
        {
            var targets = template.Targets.Where(t => Offerable(template, t)).ToList();
            withheld.AddRange(template.Targets.Except(targets).Select(t => new WithheldTarget(template.Id, t)));
            _targets[template.Id] = targets;
        }

        Withheld = withheld;
        _templates = fitting.Where(t => Employers(t).Count > 0).ToList();
        if (_templates.Count == 0)
            throw new ArgumentException("No template can be offered", nameof(templates));
        _ordinary = WhileLeft(_templates.ToList(), t => t.Type != ContractTemplate.FrontlineType);
    }

    /// <summary>The template targets left out by the faction-offer rule.</summary>
    public IReadOnlyList<WithheldTarget> Withheld { get; }

    /// <summary>
    ///     Generates <paramref name="count" /> contracts of any template and difficulty, with the pay and stakes of
    ///     <paramref name="reputation" />; without one, with full pay and no stakes. The same seed and reputation give the
    ///     same contracts.
    /// </summary>
    public IReadOnlyList<Contract> Generate(long seed, int count, Reputation? reputation = null)
    {
        var random = new SeededRandom(seed);
        return Enumerable.Range(1, count).Select(n =>
        {
            var template = random.Pick(_templates);
            return Generate(random, Id(seed, n), template, random.Pick(Employers(template)), null, reputation);
        }).ToList();
    }

    /// <summary>
    ///     Generates a board of <paramref name="rules" /> by <paramref name="reputation" /> and the <paramref name="days" />
    ///     from the outfit to a template; the same seed, reputation and distances give the same board. No contract is above
    ///     the ceiling, unless every template is: then the easiest are posted. A template is on the board once, its map once
    ///     and its type at most <see cref="MaxOfAType" /> times, each while templates that keep to it are left. Where none of
    ///     those lies in an offer's ring it is of the next ring that has one, or of the nearest ring before when none has. From
    ///     the easy slot's ceiling the last contract of the first ring is the easy one, drawn first, so it has every template
    ///     to pick from. With the <paramref name="sectors" /> templates lie in, employers and targets count by the board's
    ///     weights (<see cref="BoardWeights" />) and a contested one pays its factor (<see cref="PayScale.ContestedFactor" />).
    ///     Contested ones also get the board's frontline contracts (<see cref="BoardRules.Frontline" />), drawn before the rest,
    ///     between the two sides; a frontline template is posted nowhere else.
    /// </summary>
    public IReadOnlyList<Contract> GenerateBoard(long seed, BoardRules rules, Reputation reputation, Func<ContractTemplate, int> days,
        Func<ContractTemplate, SectorState>? sectors = null)
    {
        var random = new SeededRandom(seed);
        var posted = new List<ContractTemplate>();
        var ground = new Ground(rules.Weights, sectors == null ? [] : _templates.ToDictionary(t => t.Id, sectors));
        var rings = _templates.ToDictionary(t => t.Id, t => rules.RingOf(days(t)));
        var easy = reputation.Ceiling >= reputation.Rules.EasySlot.FromCeiling ? rules.Rings[0].Offers : 0;
        var places = rules.Rings.SelectMany((ring, i) => Enumerable.Repeat(i, ring.Offers)).Select((ring, i) => (Ring: ring, Number: i + 1)).ToList();
        var drawn = new Dictionary<int, Contract>();
        foreach (var (template, state) in Fronts(rules.Frontline, reputation, days, ground))
        {
            var (_, number) = places.FirstOrDefault(p => p.Ring == rings[template.Id] && p.Number != easy && !drawn.ContainsKey(p.Number));
            if (number > 0 && drawn.Count < rules.Frontline.Offers)
                drawn[number] = DrawFrontline(random, Id(seed, number), posted, state, reputation, ground);
        }

        foreach (var (ring, number) in places.Where(p => !drawn.ContainsKey(p.Number)).OrderBy(p => p.Number == easy ? 0 : p.Number).ToList())
            drawn[number] = Draw(random, Id(seed, number), posted, rings, ring, ground, reputation, number == easy);
        return drawn.OrderBy(d => d.Key).Select(d => d.Value).ToList();
    }

    // A frontline template for each contested sector that has one within the rule's days and the ceiling, the nearest first.
    private IEnumerable<(ContractTemplate Template, SectorState State)> Fronts(BoardFrontline rule, Reputation reputation, Func<ContractTemplate, int> days, Ground ground) =>
        from template in _templates
        where template.Type == ContractTemplate.FrontlineType && template.Difficulty.Min <= reputation.Ceiling
        let state = ground.SectorOf(template)
        where state?.Contest != null && days(template) <= rule.Days && Sides(template, state).Count > 0
        group (Template: template, State: state) by state.Sector.Id into sector
        orderby days(sector.First().Template), sector.Key
        select sector.First();

    // The employers a frontline template is posted by in a sector and whom against: one side of its front and the other.
    private IReadOnlyList<(Faction Employer, Faction Target)> Sides(ContractTemplate template, SectorState state) =>
        (from employer in Employers(template)
            from target in _targets[template.Id].Where(employer.IsHostileTo)
            where (state.IsHeldBy(employer.Id) && state.IsAttackedBy(target)) || (state.IsAttackedBy(employer.Id) && state.IsHeldBy(target))
            select (employer, _content.Faction(target)!)).ToList();

    // A frontline contract in the sector, one of whose templates is picked evenly.
    private Contract DrawFrontline(SeededRandom random, string id, ICollection<ContractTemplate> posted, SectorState state, Reputation reputation, Ground ground)
    {
        var template = random.Pick(_templates.Where(t => t.Type == ContractTemplate.FrontlineType && t.Difficulty.Min <= reputation.Ceiling &&
                                                         ground.SectorOf(t)?.Sector.Id == state.Sector.Id && Sides(t, state).Count > 0).ToList());
        var (employer, target) = random.Pick(Sides(template, state));
        var offers = reputation.BandWith(employer.Id).Offers;
        var wanted = reputation.Ceiling - random.PickWeighted(Enumerable.Range(0, offers.Count).ToList(), below => offers[below]);
        var difficulty = Math.Clamp(wanted, template.Difficulty.Min, Math.Min(template.Difficulty.Max, reputation.Ceiling));
        posted.Add(template);
        return Generate(random, id, template, employer, difficulty, reputation, false, ground, target);
    }

    /// <summary>
    ///     One more offer for the <paramref name="board" /> that <see cref="GenerateBoard" /> posted from <paramref name="seed" />,
    ///     in the first ring of <paramref name="rules" />, from <paramref name="employerId" /> where it can post one, or anybody
    ///     for null.
    /// </summary>
    public Contract GenerateOffer(long seed, IReadOnlyList<Contract> board, BoardRules rules, Reputation reputation, Func<ContractTemplate, int> days,
        Func<ContractTemplate, SectorState>? sectors = null, string? employerId = null)
    {
        var id = Enumerable.Range(rules.Size + 1, board.Count + 1).Select(number => Id(seed, number)).First(id => board.All(c => c.Id != id));
        var posted = _templates.Where(t => board.Any(c => c.TemplateId == t.Id)).ToList();
        var ground = new Ground(rules.Weights, sectors == null ? [] : _templates.ToDictionary(t => t.Id, sectors));
        return Draw(SeededRandom.From(id), id, posted, _templates.ToDictionary(t => t.Id, t => rules.RingOf(days(t))), 0, ground, reputation, false, employerId);
    }

    // A contract of a board, an employer first: each template counts evenly, shared by its employers, and an employer times
    // its mean weight over the templates it could post here. With an employer given, it is that one where it has a template.
    private Contract Draw(SeededRandom random, string id, ICollection<ContractTemplate> posted, IReadOnlyDictionary<string, int> rings, int ring,
        Ground ground, Reputation reputation, bool easy, string? employerId = null)
    {
        var highest = Math.Max(reputation.Ceiling - (easy ? reputation.Rules.EasySlot.BelowCeiling : 0), _ordinary.Min(t => t.Difficulty.Min));
        var inReach = _ordinary.Where(t => t.Difficulty.Min <= highest).ToList();
        inReach = WhileLeft(inReach, t => employerId == null || Employers(t).Any(e => e.Id == employerId));
        var open = WhileLeft(inReach, t => !posted.Contains(t));
        open = WhileLeft(open, t => posted.All(p => p.Map != t.Map));
        open = WhileLeft(open, t => posted.Count(p => p.Type == t.Type) < MaxOfAType);
        var nearest = open.Select(t => rings[t.Id]).OrderBy(r => r < ring).ThenBy(r => Math.Abs(r - ring)).First();
        open = open.Where(t => rings[t.Id] == nearest).ToList();

        var hiring = open.SelectMany(t => Employers(t).Select(e => (Employer: e, Weight: ground.OfEmployer(e, t))))
            .GroupBy(offer => offer.Employer).ToDictionary(offers => offers.Key, offers => offers.Average(offer => offer.Weight));
        if (hiring.Keys.FirstOrDefault(e => e.Id == employerId) is { } asked)
            hiring = new Dictionary<Faction, double> { [asked] = hiring[asked] };
        var highestWeight = hiring.Values.Max();
        Faction employer;
        do
            employer = random.Pick(Employers(random.Pick(_ordinary)));
        while (!hiring.TryGetValue(employer, out var weight) || (weight < highestWeight && !random.Chance(weight / highestWeight)));

        var own = open.Where(t => Employers(t).Contains(employer)).ToList();
        var offers = reputation.BandWith(employer.Id).Offers;
        var wanted = easy
            ? random.Range(1, highest)
            : reputation.Ceiling - random.PickWeighted(Enumerable.Range(0, offers.Count).ToList(), below => offers[below]);
        var difficulty = Enumerable.Range(1, highest).Where(d => own.Any(t => t.Difficulty.Min <= d && d <= t.Difficulty.Max))
            .OrderBy(d => Math.Abs(d - wanted)).ThenBy(d => d).First();
        var template = random.PickWeighted(own.Where(t => t.Difficulty.Min <= difficulty && difficulty <= t.Difficulty.Max).ToList(),
            t => ground.OfEmployer(employer, t));

        posted.Add(template);
        return Generate(random, id, template, employer, difficulty, reputation, easy, ground);
    }

    // The templates that keep to a rule of the board, or all of them when none does.
    private static List<ContractTemplate> WhileLeft(List<ContractTemplate> templates, Func<ContractTemplate, bool> rule)
    {
        var left = templates.Where(rule).ToList();
        return left.Count > 0 ? left : templates;
    }

    private static string Id(long seed, int number) => $"{unchecked((uint)seed):x8}-{number}";

    // Without a difficulty, one of the template's range; without a ground, its sector counts for nothing; without a target
    // given, one of the template's.
    private Contract Generate(SeededRandom random, string id, ContractTemplate template, Faction employer, int? offered, Reputation? reputation, bool easy = false,
        Ground? ground = null, Faction? against = null)
    {
        var target = against ??
                     _content.Faction(random.PickWeighted(_targets[template.Id].Where(employer.IsHostileTo).ToList(), t => ground?.OfTarget(t, template) ?? 1))!;
        var difficulty = offered ?? random.Range(template.Difficulty.Min, template.Difficulty.Max);
        var objectives = PickObjectives(random, template);
        int? timeLimit = template.TimeLimitMinutes is { } limit ? random.Range(limit.Min, limit.Max) * 60 : null;
        var salvage = random.Range(_content.Pay.SalvageSharePercent.Min, _content.Pay.SalvageSharePercent.Max);

        var allies = template.Allies is { } terms && _generator?.Allies(terms, employer, difficulty, SeededRandom.From($"{id}/allies")) is { } variants
            ? new ContractAllies(variants, terms.Way)
            : null;
        if (allies != null)
            objectives = objectives.Select(o => o.Spec?.Kind == ObjectiveKind.Allies ? o with { Spec = ObjectiveSpec.BringAllies(allies.LossesBelowHalf) } : o).ToList();

        var (force, payFactor) = PickForce(id, template, target, difficulty, objectives);
        var multiplier = employer.Employment!.PayMultiplier * (reputation?.BandWith(employer.Id).Pay ?? 1)
                                                                 * (template.Type == ContractTemplate.FrontlineType ? _content.Pay.FrontlineFactor
                                                                     : ground?.IsContested(template) == true ? _content.Pay.ContestedFactor : 1);
        var fullPay = (template.BasePay + _content.Pay.PerDifficulty * difficulty) * multiplier * payFactor;
        var extra = objectives.FirstOrDefault(o => o.Spec?.Rest != null)?.Spec!.Rest!.Pieces ?? 0;
        var pay = extra == 0 ? fullPay : fullPay * _content.Pay.ShareFactor;
        var perPiece = extra == 0 ? 0 : fullPay * _content.Pay.RestFactor / extra;
        var bonus = Round(_content.Pay.BonusPerObjective * multiplier);
        var steps = difficulty - 1;
        var enemies = new EnemyMix(
            target.Id == template.Native ? null : target.EnemyType,
            Math.Round(1 + _content.Enemies.SpawnModifierPerDifficulty * steps, 2),
            Math.Round(1 + _content.Enemies.PointLimitModifierPerDifficulty * steps, 2));

        var contract = new Contract(id, template.Id, template.Name, employer.Id, employer.Name, target.Id, target.Name,
            template.Mission, template.Region, template.Map, objectives, difficulty, enemies, timeLimit, template.Days,
            Round(pay), bonus, salvage, ContractStakes.None, null, force, template.MaxSquadmates, template.Type,
            template.AsMade == null && SeededRandom.From($"{id}/map").Chance(0.5))
        {
            Vars = template.Vars.ToDictionary(v => v.Key, v => SeededRandom.From($"{id}/vars/{v.Key}").Pick(v.Value)),
            Site = template.Site,
            Points = SeededRandom.From($"{id}/points").Shuffled(template.Points),
            Layout = template.Layout,
            Allies = allies,
            PayPerPiece = Round(perPiece)
        };
        if (reputation != null)
            contract = contract with { Stakes = reputation.StakesOf(contract, easy), Force = Reinforced(force, id, template, target, difficulty, reputation) };
        if (!easy && !IsDuel(force, template))
            contract = Twisted(contract, template, target, pay, perPiece);
        return BriefingText.Filled(contract, _content);
    }

    // The contract with a twist, or as it is when it gets none. pay and perPiece are its unrounded pay and pay per piece.
    private Contract Twisted(Contract contract, ContractTemplate template, Faction target, double pay, double perPiece)
    {
        var random = SeededRandom.From($"{contract.Id}/twist");
        if (_twists == null || !random.Chance(_twists.Chance))
            return contract;

        var draw = new TwistDraw(random, template, r => _generator?.Reinforcement(r, target, contract.Difficulty, random), _squadLimit);
        var facts = BriefingCondition.Facts(contract, _content);
        var open = _twists.Twists.Where(t => t.When.Matches(facts, contract.Difficulty) && !t.Except.Contains(template.Id)).ToList();
        while (open.Count > 0)
        {
            var twist = random.PickWeighted(open, t => t.Weight);
            if (twist.Change.Of(contract, draw) is { } changed)
                return changed with { Pay = Round(pay * twist.Pay), PayPerPiece = Round(perPiece * twist.Pay), Twist = new ContractTwist(twist.Id, twist.Label) };
            open.Remove(twist);
        }

        return contract;
    }

    // The force with the spawns of the target's hostility.
    private ContractForce? Reinforced(ContractForce? force, string id, ContractTemplate template, Faction target, int difficulty, Reputation reputation)
    {
        var hostility = reputation.HostilityOf(target.Id);
        if (force == null || _generator == null || hostility == Hostility.None || IsDuel(force, template))
            return force;

        var spawns = _generator.HostilitySpawns(hostility, target, difficulty, SeededRandom.From($"{id}/hostility"));
        return spawns.Count == 0 ? force : force with { Reinforcements = force.Reinforcements.Concat(spawns).ToList(), Hostility = hostility };
    }

    private bool IsDuel(ContractForce? force, ContractTemplate template) =>
        template.Type == ContractTemplate.DuelType || (force?.Origin is { } origin && _generator?.Recipes.Recipe(origin.Recipe)?.StartUnits != null);

    // A duel's size is its squadmates and the main unit.
    private bool IsOversizedDuel(ContractTemplate template) =>
        template.MaxSquadmates >= _squadLimit &&
        (template.Type == ContractTemplate.DuelType || _generator?.Recipes.For(template).Any(r => r.StartUnits != null) == true);

    // The template's employers hostile to one of its offered targets.
    private IReadOnlyList<Faction> Employers(ContractTemplate template) =>
        template.Employers
            .Select(_content.Employer)
            .Where(e => e != null && _targets[template.Id].Any(e.IsHostileTo) && SendsAllies(template, e))
            .Select(e => e!)
            .ToList();

    // True when the employer's catalogue fields the template's allies at every difficulty of its range, or it has none.
    private bool SendsAllies(ContractTemplate template, Faction employer) =>
        template.Allies is not { } terms || Enumerable.Range(template.Difficulty.Min, template.Difficulty.Max - template.Difficulty.Min + 1)
            .All(d => _generator?.CanSend(terms, employer, d) == true);

    // The hand-written forces of the faction the template lists.
    private IReadOnlyList<ForceDefinition> HandWritten(ContractTemplate template, string faction) =>
        _forces == null ? [] : template.Forces.Select(_forces.Force).Where(f => f != null && f.Faction == faction).Select(f => f!).ToList();

    // The template's recipes the target is fought with: an ambient recipe keeps the map's own spawning, so only a target
    // the map fields takes one.
    private IReadOnlyList<ForceRecipe> Recipes(ContractTemplate template, Faction target) =>
        (_generator?.Recipes.For(template) ?? []).Where(r => !r.Ambient || MapFields(template, target)).ToList();

    // True when the map's own spawning fields the target: it is the map's native faction, or has an enemy type.
    private static bool MapFields(ContractTemplate template, Faction target) => target.Id == template.Native || target.EnemyType != null;

    // With hand-written forces of the faction listed, offered when one of them can be spawned; else, with recipes, when
    // the faction can field one at every difficulty; without recipes, when the map's own spawning fields it.
    private bool Offerable(ContractTemplate template, string factionId)
    {
        var faction = _content.Faction(factionId)!;
        var recipes = Recipes(template, faction);
        if (HandWritten(template, factionId) is { Count: > 0 } handWritten)
            return handWritten.Any(f => f.Spawnable);
        if (recipes.Count == 0)
            return MapFields(template, faction);
        return Enumerable.Range(template.Difficulty.Min, template.Difficulty.Max - template.Difficulty.Min + 1)
            .All(d => recipes.Any(r => _generator!.CanField(r, faction, d, r.Id == template.Recipe)));
    }

    private (ContractForce? Force, double PayFactor) PickForce(string id, ContractTemplate template, Faction target, int difficulty,
        IReadOnlyList<ContractObjective> objectives)
    {
        var random = SeededRandom.From($"{id}/force");
        var handWritten = HandWritten(template, target.Id).Where(f => f.Spawnable).ToList();
        if (handWritten.Count > 0)
            return (_forces!.Resolve(random.Pick(handWritten), difficulty, objectives.Select(o => o.Id).ToList(), random), 1);

        var recipes = Recipes(template, target).Where(r => _generator!.CanField(r, target, difficulty, r.Id == template.Recipe)).ToList();
        while (recipes.Count > 0)
        {
            var recipe = PickRecipe(recipes, target, random);
            if (_generator!.Generate(recipe, target, difficulty, random, recipe.Id == template.Recipe) is { } force)
                return (force, recipe.PayMultiplier);
            recipes.Remove(recipe);
        }

        return (null, 1);
    }

    // A recipe by weight and the target's factor on it; a factor of 0 leaves one out while another is left.
    private static ForceRecipe PickRecipe(IReadOnlyList<ForceRecipe> recipes, Faction target, SeededRandom random)
    {
        int Weight(ForceRecipe recipe) => (int)Math.Ceiling(recipe.Weight * target.RecipeFactor(recipe.Id) * 100);
        return recipes.Any(r => Weight(r) > 0) ? random.PickWeighted(recipes, Weight) : random.PickWeighted(recipes, r => r.Weight);
    }

    // All of a staged template's, by stage; else every objective the game mode adds, a required one of the mission's own
    // unless one of those is required, then others up to the count, kept in the template's order. A rest objective comes with
    // the one it goes on with and isn't counted.
    private static IReadOnlyList<ContractObjective> PickObjectives(SeededRandom random, ContractTemplate template)
    {
        if (template.IsStaged)
            return template.Objectives.OrderBy(o => o.Stage).Select(ToObjective).ToList();

        var options = template.Objectives.Where(o => o.Spec?.Rest == null).ToList();
        var count = random.Range(Math.Min(ContractFile.MinObjectives, options.Count), Math.Min(ContractFile.MaxObjectives, options.Count));
        var chosen = options.Where(o => o.Spec != null).ToList();
        if (!chosen.Any(o => o.Required))
            chosen.Add(random.Pick(options.Where(o => o.Required).ToList()));
        var rest = options.Where(o => !chosen.Contains(o)).ToList();
        while (chosen.Count < count)
        {
            var next = random.Pick(rest);
            chosen.Add(next);
            rest.Remove(next);
        }

        chosen.AddRange(template.Objectives.Where(o => o.Spec?.Rest is { } rest && chosen.Any(c => c.Id == rest.Of)).ToList());
        return template.Objectives.Where(chosen.Contains).Select(ToObjective).ToList();
    }

    internal static ContractObjective ToObjective(ObjectiveOption o) => new(o.Id, o.Label, o.Required, o.Spec) { Stage = o.Stage, Notice = o.Notice, ToSite = o.ToSite, Share = o.Share };

    private int Round(double amount)
    {
        var step = _content.Pay.RoundTo;
        return (int)Math.Round(amount / step, MidpointRounding.AwayFromZero) * step;
    }

    // Who has the sector of each template, by template id, and what that counts for; empty when it isn't known.
    private sealed record Ground(BoardWeights Weights, IReadOnlyDictionary<string, SectorState> Sectors)
    {
        public int OfEmployer(Faction employer, ContractTemplate template) => Weights.OfEmployer(employer.Id, SectorOf(template));
        public int OfTarget(string target, ContractTemplate template) => Weights.OfTarget(target, SectorOf(template));
        public bool IsContested(ContractTemplate template) => SectorOf(template)?.Contest != null;
        public SectorState? SectorOf(ContractTemplate template) => Sectors.TryGetValue(template.Id, out var sector) ? sector : null;
    }
}
