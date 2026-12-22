using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Bases;

/// <summary>How a section's entries relate.</summary>
public enum BaseSectionKind
{
    /// <summary>Installed one after the other.</summary>
    Levels,

    /// <summary>Alternatives, of which one is fitted.</summary>
    Modules
}

/// <summary>Something a section of the base can be fitted with: a level or a module.</summary>
/// <param name="Id">Its id within the section, kept in saves.</param>
/// <param name="Label">Its name for the player.</param>
/// <param name="Price">Scrip to install it.</param>
/// <param name="InstallDays">Days it takes to install.</param>
/// <param name="Upkeep">Scrip it adds to the monthly upkeep while fitted.</param>
/// <param name="Effects">All it does while fitted; a level's include what the levels below it did.</param>
/// <param name="Picture">The state of the section's drawing that shows it.</param>
public sealed record BaseEntry(string Id, string Label, int Price, int InstallDays, int Upkeep, IReadOnlyList<BaseEffect> Effects, string Picture);

/// <summary>A section of the base.</summary>
/// <param name="Id">Its id, one of <see cref="BaseCatalog.SectionIds" />.</param>
/// <param name="Label">Its name for the player.</param>
/// <param name="Kind">How its entries relate.</param>
/// <param name="Start">The entry a new outfit has, or null for an empty section.</param>
/// <param name="Entries">Its levels, lowest first, or its modules.</param>
/// <param name="RepairPrice">Scrip to repair it while it is damaged.</param>
/// <param name="RepairDays">Days the repair takes.</param>
public sealed record BaseSection(string Id, string Label, BaseSectionKind Kind, BaseEntry? Start, IReadOnlyList<BaseEntry> Entries,
    int RepairPrice = 0, int RepairDays = 0)
{
    /// <summary>The entry <paramref name="id" />, or null.</summary>
    public BaseEntry? Entry(string id) => Entries.FirstOrDefault(entry => entry.Id == id);

    /// <summary>The level after <paramref name="level" />, the first one after null, or null after the last.</summary>
    public BaseEntry? LevelAfter(BaseEntry? level) =>
        level == null ? Entries.FirstOrDefault() : Entries.SkipWhile(entry => entry != level).Skip(1).FirstOrDefault();

    /// <summary>
    ///     What the section has once <paramref name="entry" /> is taken from it, null for nothing: the level before it, or the
    ///     start in place of a module.
    /// </summary>
    public BaseEntry? Below(BaseEntry entry) =>
        Kind == BaseSectionKind.Modules ? Start : Entries.TakeWhile(level => level != entry).LastOrDefault();

    /// <summary>True for a module other than the start, or a level above it.</summary>
    public bool IsAboveStart(BaseEntry entry) =>
        entry != Start && (Kind == BaseSectionKind.Modules || Start == null || Entries.TakeWhile(level => level != entry).Contains(Start));
}

/// <summary>The sections of the base and what they can be fitted with (<see cref="BaseFile" />).</summary>
/// <param name="Sections">The sections, in their file's order.</param>
public sealed record BaseCatalog(IReadOnlyList<BaseSection> Sections)
{
    /// <summary>The sections of the base's drawing, the only ones content can define.</summary>
    public static readonly IReadOnlyList<string> SectionIds = ["catapults", "engineering", "artillery", "sensors", "comms"];

    /// <summary>A catalog without sections.</summary>
    public static BaseCatalog Empty { get; } = new([]);

    /// <summary>The section <paramref name="id" />, or null.</summary>
    public BaseSection? Section(string id) => Sections.FirstOrDefault(section => section.Id == id);
}
