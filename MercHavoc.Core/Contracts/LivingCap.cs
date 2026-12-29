namespace MercHavoc.Core.Contracts;

/// <summary>The most units of a contract's force alive at once (<c>maxLiving</c> of the force recipes).</summary>
/// <param name="Max">The cap.</param>
public readonly record struct LivingCap(int Max)
{
    /// <summary>The cap when no recipe content sets one.</summary>
    public static LivingCap Default { get; } = new(30);

    /// <summary>
    ///     True when <paramref name="size" /> more units fit beside <paramref name="living" /> ones of the force and
    ///     <paramref name="allies" /> of the contract's allies. A spawn larger than the cap fits once none of the force is
    ///     alive, so it can't wait forever.
    /// </summary>
    public bool Admits(int living, int size, int allies = 0) => living + allies + size <= Max || living == 0;
}
