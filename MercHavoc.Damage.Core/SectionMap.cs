using System.Collections.Generic;

namespace MercHavoc.Damage.Core;

/// <summary>The section definitions per chassis, keyed by the game's vehicle identifier.</summary>
public sealed class SectionMap
{
    private readonly IReadOnlyDictionary<string, IReadOnlyList<SectionDefinition>> _byChassis;

    /// <summary>A map of <paramref name="byChassis" /> whose sections without their own pass-through use <paramref name="passThrough" />.</summary>
    public SectionMap(IReadOnlyDictionary<string, IReadOnlyList<SectionDefinition>> byChassis, double passThrough = SectionDefinition.DefaultPassThrough)
    {
        _byChassis = byChassis;
        PassThrough = passThrough;
    }

    /// <summary>A map without chassis.</summary>
    public static SectionMap Empty { get; } = new(new Dictionary<string, IReadOnlyList<SectionDefinition>>());

    /// <summary>The mapped chassis.</summary>
    public IEnumerable<string> Chassis => _byChassis.Keys;

    /// <summary>The pass-through share of sections that don't set their own, including the sections of unmapped chassis.</summary>
    public double PassThrough { get; }

    /// <summary>The sections of <paramref name="chassis" />, or null if it isn't mapped.</summary>
    public IReadOnlyList<SectionDefinition>? For(string chassis) => _byChassis.TryGetValue(chassis, out var sections) ? sections : null;
}
