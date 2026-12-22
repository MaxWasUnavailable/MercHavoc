using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Forces;
using MercHavoc.Core.Squads;

namespace MercHavoc.Core.Contracts;

/// <summary>What a twist's change draws from.</summary>
/// <param name="Random">The contract's sequence for its twist.</param>
/// <param name="Template">The contract's template.</param>
/// <param name="Field">Fields a reinforcement of the contract's target, or gives null when it can't.</param>
/// <param name="SquadLimit">The most units the outfit fields in one squad.</param>
public sealed record TwistDraw(SeededRandom Random, ContractTemplate Template, Func<RecipeReinforcement, ForceReinforcement?> Field, int SquadLimit);

/// <summary>
///     The one change a twist makes to a contract. A term (<see cref="IsTerm" />) is shown on the board; an event is met in
///     play.
/// </summary>
public abstract record TwistChange
{
    /// <summary>True for a term, false for an event.</summary>
    public abstract bool IsTerm { get; }

    /// <summary><paramref name="contract" /> with the change, drawn from <paramref name="draw" />; null when it can't take it.</summary>
    public abstract Contract? Of(Contract contract, TwistDraw draw);
}

/// <summary>
///     A time limit shorter than the contract's own. A contract that asks to hold out (survive or protect objectives) takes
///     none, nor does one of a template with <see cref="TooManyRequired" /> required objectives or more.
/// </summary>
/// <param name="Minutes">The range it is drawn from.</param>
public sealed record TimeLimitTwist(IntRange Minutes) : TwistChange
{
    /// <summary>The required objectives of a template from which its contracts take none.</summary>
    public const int TooManyRequired = 3;

    /// <inheritdoc />
    public override bool IsTerm => true;

    /// <inheritdoc />
    public override Contract? Of(Contract contract, TwistDraw draw)
    {
        var limit = draw.Random.Range(Minutes.Min, Minutes.Max) * 60;
        if (draw.Template.Objectives.Count(o => o.Required) >= TooManyRequired)
            return null;
        return contract.Objectives.Any(o => o.Spec is { Kind: ObjectiveKind.Survive or ObjectiveKind.Protect }) || contract.TimeLimitSeconds <= limit
            ? null
            : contract with { TimeLimitSeconds = limit };
    }
}

/// <summary>A cap on the squadmates that deploy, below the contract's own and what the outfit's squad limit leaves.</summary>
/// <param name="MaxSquadmates">The most squadmates.</param>
public sealed record SquadTwist(int MaxSquadmates) : TwistChange
{
    /// <inheritdoc />
    public override bool IsTerm => true;

    /// <inheritdoc />
    public override Contract? Of(Contract contract, TwistDraw draw) =>
        SquadSlots.CountFor(MaxSquadmates, draw.SquadLimit) < SquadSlots.CountFor(contract.MaxSquadmates, draw.SquadLimit)
            ? contract with { MaxSquadmates = MaxSquadmates }
            : null;
}

/// <summary>A bonus objective more, in the contract's first stage.</summary>
/// <param name="Objective">The objective, one the game mode adds.</param>
public sealed record ObjectiveTwist(ObjectiveOption Objective) : TwistChange
{
    /// <inheritdoc />
    public override bool IsTerm => true;

    /// <inheritdoc />
    public override Contract? Of(Contract contract, TwistDraw draw) =>
        contract.Objectives.Any(o => o.Id == Objective.Id)
            ? null
            : contract with { Objectives = contract.Objectives.Append(ContractGenerator.ToObjective(Objective)).OrderBy(o => o.Stage).ToList() };
}

/// <summary>
///     A bonus objective offered once the job is done: a last stage of its own, hidden until it starts
///     (<see cref="ContractObjective.Hidden" />). Only a contract without stages and with one required objective takes it, as
///     stages stand in for the mission's own objective groups, which can put several in order. Templates whose bonus objectives
///     the mission orders are left out by <see cref="Twist.Except" />.
/// </summary>
/// <param name="Objective">The objective, one the game mode adds, in <see cref="Stage" />.</param>
public sealed record LastOrderTwist(ObjectiveOption Objective) : TwistChange
{
    /// <summary>The stage of the objective.</summary>
    public const int Stage = 2;

    /// <inheritdoc />
    public override bool IsTerm => false;

    /// <inheritdoc />
    public override Contract? Of(Contract contract, TwistDraw draw) =>
        contract.IsStaged || contract.Objectives.Count(o => o.Required) != 1 || contract.Objectives.Any(o => o.Id == Objective.Id)
            ? null
            : contract with { Objectives = contract.Objectives.Append(ContractGenerator.ToObjective(Objective) with { Hidden = true }).ToList() };
}

/// <summary>
///     A reinforcement more. A contract without a force takes none, nor does one with a protect objective until cleared, whose
///     area it could keep from being cleared; one that waits for the force's units needs some in its start.
/// </summary>
/// <param name="Reinforcement">What is sent, from the target's catalogue.</param>
public sealed record ReinforcementTwist(RecipeReinforcement Reinforcement) : TwistChange
{
    /// <inheritdoc />
    public override bool IsTerm => false;

    /// <inheritdoc />
    public override Contract? Of(Contract contract, TwistDraw draw)
    {
        if (contract.Force is not { } force || contract.Objectives.Any(o => o.Spec?.Protect is { UntilCleared: true }))
            return null;
        if (force.Start.Count == 0 && Reinforcement.When.Kind is ForceTriggerKind.Contact or ForceTriggerKind.ForceDestroyedPercent)
            return null;
        return draw.Field(Reinforcement) is { } fielded
            ? contract with { Force = force with { Reinforcements = force.Reinforcements.Append(fielded).ToList() } }
            : null;
    }
}

/// <summary>A change some contracts have.</summary>
/// <param name="Id">Content id.</param>
/// <param name="Label">A term's name for the player; null for an event.</param>
/// <param name="Weight">Its weight among the twists a contract can have.</param>
/// <param name="Pay">The factor on the contract's pay.</param>
/// <param name="When">The contracts that can have it.</param>
/// <param name="Except">Ids of the templates whose contracts don't have it.</param>
/// <param name="Change">What it changes.</param>
public sealed record Twist(string Id, string? Label, int Weight, double Pay, BriefingCondition When, IReadOnlyList<string> Except, TwistChange Change);

/// <summary>The twist content (<see cref="TwistFile" />).</summary>
/// <param name="Chance">The probability that a contract has one, where one fits.</param>
/// <param name="Twists">All twists.</param>
public sealed record TwistContent(double Chance, IReadOnlyList<Twist> Twists)
{
    /// <summary>The twist with <paramref name="id" />, or null.</summary>
    public Twist? Twist(string id) => Twists.FirstOrDefault(t => t.Id == id);
}
