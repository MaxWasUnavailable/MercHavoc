using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Bases;

/// <summary>Work on a section of the outfit's base, which is fitted with the entry once it is done.</summary>
/// <param name="SectionId">The section in work.</param>
/// <param name="EntryId">The entry being installed.</param>
/// <param name="Start">The day the work started.</param>
/// <param name="Completes">The day the entry is fitted.</param>
public sealed record BaseInstallation(string SectionId, string EntryId, CalendarDate Start, CalendarDate Completes);

/// <summary>A module the outfit has bought and keeps while another is fitted.</summary>
/// <param name="SectionId">The section it belongs to.</param>
/// <param name="EntryId">Its id within the section.</param>
public sealed record BaseModule(string SectionId, string EntryId);

/// <summary>Why an installation was refused.</summary>
public enum InstallRefusal
{
    /// <summary>It wasn't: the installation was carried out.</summary>
    None,

    /// <summary>The entry is fitted already.</summary>
    AlreadyFitted,

    /// <summary>Another entry is being installed in the section.</summary>
    SectionInWork,

    /// <summary>Levels are installed one after the other, and the entry isn't the one after the level fitted.</summary>
    NotTheNextLevel,

    /// <summary>The funds don't cover the price.</summary>
    InsufficientFunds
}

/// <summary>The outcome of installing an entry in a section of the base. A refused installation changes nothing.</summary>
/// <param name="Section">The section.</param>
/// <param name="Entry">The entry.</param>
/// <param name="Refusal">Why the installation was refused, or <see cref="InstallRefusal.None" />.</param>
/// <param name="Cost">What it costs: the entry's price, or 0 for a module the outfit has.</param>
/// <param name="Installation">The work on the section, or null if it takes no time or was refused.</param>
public sealed record InstallOutcome(BaseSection Section, BaseEntry Entry, InstallRefusal Refusal, int Cost, BaseInstallation? Installation)
{
    /// <summary>True if the installation was carried out.</summary>
    public bool Succeeded => Refusal == InstallRefusal.None;
}
