using System.Collections.Generic;

namespace MercHavoc.Damage.Core;

/// <summary>The section definitions per chassis, keyed by the game's vehicle identifier.</summary>
public sealed class SectionMap
{
    private readonly IReadOnlyDictionary<string, IReadOnlyList<SectionDefinition>> _byChassis;

    /// <summary>A map of <paramref name="byChassis" />.</summary>
    public SectionMap(IReadOnlyDictionary<string, IReadOnlyList<SectionDefinition>> byChassis) => _byChassis = byChassis;

    /// <summary>A map without chassis.</summary>
    public static SectionMap Empty { get; } = new(new Dictionary<string, IReadOnlyList<SectionDefinition>>());

    /// <summary>The mapped chassis.</summary>
    public IEnumerable<string> Chassis => _byChassis.Keys;

    /// <summary>The sections of <paramref name="chassis" />, or null if it isn't mapped.</summary>
    public IReadOnlyList<SectionDefinition>? For(string chassis) => _byChassis.TryGetValue(chassis, out var sections) ? sections : null;
}
