using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Scenarios;

/// <summary>One option of a <see cref="ScenarioPick{T}" />, drawn with a probability in proportion to its weight.</summary>
/// <param name="Value">What the option gives.</param>
/// <param name="Weight">Its weight among the pick's options, at least 1.</param>
public sealed record PickOption<T>(T Value, int Weight = 1);

/// <summary>
///     An entry of a starting scenario's units, stock or damaged sections: <paramref name="Count" /> of its <paramref name="Options" />,
///     drawn when an outfit is founded, each option at most once unless <paramref name="Repeats" />. A fixed entry is one
///     option drawn once, and draws nothing from the random sequence.
/// </summary>
/// <param name="Count">How many options are drawn, at least 1.</param>
/// <param name="Options">What can be drawn; without repeats at least <paramref name="Count" />.</param>
/// <param name="Repeats">True if an option can be drawn more than once.</param>
public sealed record ScenarioPick<T>(int Count, IReadOnlyList<PickOption<T>> Options, bool Repeats = false)
{
    /// <summary>True for a fixed entry: one option, drawn once.</summary>
    public bool IsFixed => Count == 1 && Options.Count == 1;

    /// <summary>A fixed entry of <paramref name="value" />.</summary>
    public static ScenarioPick<T> Fixed(T value) => new(1, [new PickOption<T>(value)]);

    /// <summary>A fixed entry of <paramref name="value" />.</summary>
    public static implicit operator ScenarioPick<T>(T value) => Fixed(value);

    /// <summary>True if <paramref name="options" /> options are enough to draw <see cref="Count" />.</summary>
    public bool CanDrawFrom(int options) => options >= (Repeats ? 1 : Count);

    /// <summary>The options drawn from <paramref name="random" />, in draw order.</summary>
    /// <exception cref="InvalidOperationException">There aren't enough options (<see cref="CanDrawFrom" />).</exception>
    public IReadOnlyList<T> Draw(SeededRandom random)
    {
        if (!CanDrawFrom(Options.Count))
            throw new InvalidOperationException($"Drawing {Count} needs more than {Options.Count} option(s)");
        if (IsFixed)
            return [Options[0].Value];

        var left = Options.ToList();
        var drawn = new List<T>();
        for (var i = 0; i < Count; i++)
        {
            var option = random.PickWeighted(left, o => o.Weight);
            drawn.Add(option.Value);
            if (!Repeats)
                left.Remove(option);
        }

        return drawn;
    }
}
