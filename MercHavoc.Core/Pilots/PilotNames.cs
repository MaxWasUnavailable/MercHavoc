using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Pilots;

/// <summary>The names pilots are drawn with, as <c>names.json</c> has them: any given name goes with any family name.</summary>
public sealed class PilotNames
{
    /// <summary>The <c>schemaVersion</c> <see cref="Parse" /> reads.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Names of these lists, each with at least one.</summary>
    public PilotNames(IReadOnlyList<string> given, IReadOnlyList<string> family)
    {
        Given = given;
        Family = family;
    }

    /// <summary>The given names.</summary>
    public IReadOnlyList<string> Given { get; }

    /// <summary>The family names, each a valid callsign (<see cref="UnitNickname" />).</summary>
    public IReadOnlyList<string> Family { get; }

    /// <summary>Draws a name whose family name isn't in <paramref name="taken" />, or any name once all are.</summary>
    public (string Given, string Family) Draw(SeededRandom random, ICollection<string> taken)
    {
        var free = Family.Where(name => !taken.Contains(name)).ToList();
        return (random.Pick(Given), random.Pick(free.Count > 0 ? free : Family));
    }

    /// <summary>Parses the names; problems are returned with their lines, never thrown.</summary>
    public static (PilotNames? Names, IReadOnlyList<string> Errors) Parse(string json) => ContentLines.Read<FileDto, PilotNames>(json, CurrentSchemaVersion,
        (file, lines) => new PilotNames(ToNames(file.Given, "given", lines), ToNames(file.Family, "family", lines)));

    private static List<string> ToNames(List<string?>? list, string path, ContentLines lines)
    {
        lines.Require(list is { Count: > 0 }, path, "needs at least one name");
        var names = new List<string>();
        foreach (var (name, i) in (list ?? []).Select((name, i) => (name ?? "", i)))
        {
            lines.Require(UnitNickname.Normalize(name, "") == name, $"{path}[{i}]",
                $"'{name}' isn't a name of 1 to {UnitNickname.MaxLength} characters without markup or extra spaces");
            lines.Require(!names.Contains(name, StringComparer.OrdinalIgnoreCase), $"{path}[{i}]", $"'{name}' is listed more than once");
            names.Add(name);
        }

        return names;
    }

    private sealed class FileDto : ContentDto
    {
        public List<string?>? Given { get; set; }
        public List<string?>? Family { get; set; }
    }
}
