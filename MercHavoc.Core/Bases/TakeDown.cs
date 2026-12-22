namespace MercHavoc.Core.Bases;

/// <summary>Why taking a section of the base down was refused.</summary>
public enum TakeDownRefusal
{
    /// <summary>It wasn't: the section was or can be taken down.</summary>
    None,

    /// <summary>The section is damaged.</summary>
    SectionDamaged,

    /// <summary>The section is empty or at its start.</summary>
    AtStart,

    /// <summary>An entry is being installed in the section.</summary>
    SectionInWork
}

/// <summary>Taking a section of the base down a level, or its module out. A refused one changes nothing.</summary>
/// <param name="Section">The section.</param>
/// <param name="Taken">What is taken from it, or null for an empty section.</param>
/// <param name="Left">What it is left with, or null for nothing.</param>
/// <param name="SquadLimit">The most units the outfit fields in one squad after it.</param>
/// <param name="Refusal">Why it is refused, or <see cref="TakeDownRefusal.None" />.</param>
public sealed record TakeDown(BaseSection Section, BaseEntry? Taken, BaseEntry? Left, int SquadLimit, TakeDownRefusal Refusal)
{
    /// <summary>True if it was or can be carried out.</summary>
    public bool Succeeded => Refusal == TakeDownRefusal.None;

    /// <summary>What it changes about the monthly upkeep; below zero for Scrip saved.</summary>
    public int UpkeepChange => (Left?.Upkeep ?? 0) - (Taken?.Upkeep ?? 0);
}
