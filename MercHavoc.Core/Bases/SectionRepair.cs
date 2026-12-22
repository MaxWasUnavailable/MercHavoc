namespace MercHavoc.Core.Bases;

/// <summary>Why repairing a damaged section of the base was refused.</summary>
public enum SectionRepairRefusal
{
    /// <summary>It wasn't: the repair was or can be carried out.</summary>
    None,

    /// <summary>The section isn't damaged.</summary>
    NotDamaged,

    /// <summary>The section is being repaired.</summary>
    SectionInWork,

    /// <summary>The funds don't cover the price.</summary>
    InsufficientFunds
}

/// <summary>The outcome of repairing a damaged section of the base. A refused repair changes nothing.</summary>
/// <param name="Section">The section.</param>
/// <param name="Refusal">Why the repair was refused, or <see cref="SectionRepairRefusal.None" />.</param>
/// <param name="Cost">What it costs.</param>
/// <param name="Work">The work on the section, or null if it takes no time or was refused.</param>
public sealed record SectionRepairOutcome(BaseSection Section, SectionRepairRefusal Refusal, int Cost, BaseInstallation? Work)
{
    /// <summary>True if the repair was carried out.</summary>
    public bool Succeeded => Refusal == SectionRepairRefusal.None;
}
