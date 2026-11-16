using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     Generates contracts from templates, seeded: a template, then an employer that posts it and a target faction both
///     accept, difficulty, 2 to 3 of the template's objectives (fewer when it has fewer, more when it has more that the
///     game mode adds, which are always included) with at least one required, a time limit if the template
///     has one, a salvage share, and pay scaled by difficulty and employer. A template that lists forces fields one of
///     those of the target's faction, resolved for the contract's difficulty and objectives
///     (<see cref="ForceContent.Resolve" />) from a sequence seeded by the contract's id, so the rest of the board doesn't
///     depend on it; a force left with nothing to spawn gives none.
/// </summary>
public sealed class ContractGenerator
{
    private readonly ContractContent _content;
    private readonly ForceContent? _forces;
    private readonly IReadOnlyList<ContractTemplate> _templates;

    /// <summary>
    ///     Generates from <paramref name="templates" />, a subset of <paramref name="content" />'s templates, with the forces
    ///     of <paramref name="forces" />; without force content, contracts field none.
    /// </summary>
    public ContractGenerator(ContractContent content, IReadOnlyList<ContractTemplate> templates, ForceContent? forces = null)
    {
        if (templates.Count == 0)
            throw new ArgumentException("At least one template is needed", nameof(templates));
        _content = content;
        _templates = templates;
        _forces = forces;
    }

    /// <summary>Generates <paramref name="count" /> contracts; the same seed gives the same contracts.</summary>
    public IReadOnlyList<Contract> Generate(long seed, int count)
    {
        var random = new SeededRandom(seed);
        return Enumerable.Range(1, count).Select(n => Generate(random, $"{unchecked((uint)seed):x8}-{n}")).ToList();
    }

    private Contract Generate(SeededRandom random, string id)
    {
        var template = random.Pick(_templates);
        var employers = template.Employers
            .Select(_content.Employer)
            .Where(e => e != null && e.Targets.Any(template.Targets.Contains))
            .Select(e => e!)
            .ToList();
        var employer = random.Pick(employers);
        var target = _content.Faction(random.Pick(template.Targets.Where(employer.Targets.Contains).ToList()))!;
        var difficulty = random.Range(template.Difficulty.Min, template.Difficulty.Max);
        var objectives = PickObjectives(random, template.Objectives);
        int? timeLimit = template.TimeLimitMinutes is { } limit ? random.Range(limit.Min, limit.Max) * 60 : null;
        var salvage = random.Range(_content.Pay.SalvageSharePercent.Min, _content.Pay.SalvageSharePercent.Max);

        var pay = Round((template.BasePay + _content.Pay.PerDifficulty * difficulty) * employer.PayMultiplier);
        var bonus = Round(_content.Pay.BonusPerObjective * employer.PayMultiplier);
        var steps = difficulty - 1;
        var enemies = new EnemyMix(
            target.Id == template.Native ? null : target.EnemyType,
            Math.Round(1 + _content.Enemies.SpawnModifierPerDifficulty * steps, 2),
            Math.Round(1 + _content.Enemies.PointLimitModifierPerDifficulty * steps, 2));

        return new Contract(id, template.Id, template.Name, employer.Id, employer.Name, target.Id, target.Name,
            template.Mission, template.Region, template.Map, objectives, difficulty, enemies, timeLimit, template.Days,
            pay, bonus, salvage, employer.StandingGain, employer.StandingLoss, Force: PickForce(id, template, target, difficulty, objectives),
            MaxSquadmates: template.MaxSquadmates);
    }

    private ContractForce? PickForce(string id, ContractTemplate template, TargetFaction target, int difficulty, IReadOnlyList<ContractObjective> objectives)
    {
        if (_forces == null)
            return null;
        var candidates = template.Forces.Select(_forces.Force).Where(f => f != null && f.Faction == target.Id).Select(f => f!).ToList();
        if (candidates.Count == 0)
            return null;

        var random = SeededRandom.From($"{id}/force");
        return _forces.Resolve(random.Pick(candidates), difficulty, objectives.Select(o => o.Id).ToList(), random);
    }

    // Every objective the game mode adds, a required one of the mission's own unless one of those is required, then
    // others up to the count, kept in the template's order.
    private static IReadOnlyList<ContractObjective> PickObjectives(SeededRandom random, IReadOnlyList<ObjectiveOption> options)
    {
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

        return options.Where(chosen.Contains).Select(o => new ContractObjective(o.Id, o.Label, o.Required, o.Spec)).ToList();
    }

    private int Round(double amount)
    {
        var step = _content.Pay.RoundTo;
        return (int)Math.Round(amount / step, MidpointRounding.AwayFromZero) * step;
    }
}
