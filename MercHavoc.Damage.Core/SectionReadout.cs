using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Damage.Core;

/// <summary>A line of a vehicle's damage readout: a part's player-facing name, its condition and its shade.</summary>
/// <param name="Label">"Hull", or the section's name as the player reads it ("Left arm").</param>
/// <param name="Value">The structure left as a whole percentage rounded down ("55%"), or "destroyed".</param>
/// <param name="Shade">The part's shade, which colours the value as the chassis picture colours the part.</param>
public sealed record ReadoutLine(string Label, string Value, DamageShade Shade);

/// <summary>The damage readout beside a chassis picture on the mission HUD: the hull's line, then one per section.</summary>
public static class SectionReadout
{
    /// <summary>The lines of a vehicle with <paramref name="hull" /> left (a fraction of full) and <paramref name="sections" />, in their order.</summary>
    public static IReadOnlyList<ReadoutLine> Of(double hull, IEnumerable<SectionState> sections) =>
        new[] { Line("Hull", hull) }
            .Concat(sections.Select(s => Line(Capitalised(SectionNames.Display(s.Section)), s.Structure)))
            .ToList();

    private static ReadoutLine Line(string label, double structure)
    {
        var shade = DamageShades.Of(structure);
        return new ReadoutLine(label, shade == DamageShade.Destroyed ? "destroyed" : Percentages.Whole(structure), shade);
    }

    private static string Capitalised(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
}
