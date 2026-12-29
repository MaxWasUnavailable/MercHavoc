using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Pilots;

namespace MercHavoc.Core.Worlds;

/// <summary>
///     The parsed news file: JSON with a <c>schemaVersion</c> and the lines for each kind of event (<c>opened</c>,
///     <c>taken</c>, <c>held</c>, <c>contract</c>, <c>encounter</c> and <c>quiet</c>), each a <c>text</c> with optional <c>when</c>
///     conditions, or a text alone. Each kind needs two lines that fit any event of it: without conditions and without
///     <c>{outfit}</c>, which can make a line too long. Comments are allowed and unknown fields are errors.
/// </summary>
public sealed class NewsFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private const int MinPlainLines = 2;

    private NewsFile(NewsContent? content, IReadOnlyList<string> errors)
    {
        Content = content;
        Errors = errors;
    }

    /// <summary>The content, or null if the file has problems.</summary>
    public NewsContent? Content { get; }

    /// <summary>Problems found in the file, each with its line.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>
    ///     Parses the <paramref name="json" /> of a news file whose conditions refer to <paramref name="world" />. Problems are
    ///     reported in <see cref="Errors" />, never thrown.
    /// </summary>
    public static NewsFile Parse(string json, World world)
    {
        var (content, errors) = ContentLines.Read<FileDto, NewsContent>(json, CurrentSchemaVersion, (file, lines) => new NewsContent(
            new Dictionary<WarEventKind, IReadOnlyList<BriefingLine>>
            {
                [WarEventKind.Opened] = ToLines(file.Opened, WarEventKind.Opened, "opened", world, lines),
                [WarEventKind.Taken] = ToLines(file.Taken, WarEventKind.Taken, "taken", world, lines),
                [WarEventKind.Held] = ToLines(file.Held, WarEventKind.Held, "held", world, lines),
                [WarEventKind.Contract] = ToLines(file.Contract, WarEventKind.Contract, "contract", world, lines),
                [WarEventKind.Encounter] = ToLines(file.Encounter, WarEventKind.Encounter, "encounter", world, lines),
                [WarEventKind.Quiet] =ToLines(file.Quiet, WarEventKind.Quiet, "quiet", world, lines)
            }));
        return new NewsFile(content, errors);
    }

    private static IReadOnlyList<BriefingLine> ToLines(List<BriefingLineDto?>? dtos, WarEventKind kind, string path, World world, ContentLines lines)
    {
        var known = NewsContent.Known(kind, world);
        var read = new List<BriefingLine>();
        for (var i = 0; i < (dtos?.Count ?? 0); i++)
        {
            var problems = new List<string>();
            var line = (dtos![i] ?? new BriefingLineDto()).ToLine(known, NewsContent.Placeholders(kind), problems, NewsContent.Agreeing);
            if (line?.When.Difficulty != null)
                problems.Add($"unknown condition '{BriefingCondition.DifficultyKey}'");
            foreach (var problem in problems)
                lines.Report($"{path}[{i}]", problem);
            if (line != null)
                read.Add(line);
        }

        foreach (var twice in read.GroupBy(l => l.Text).Where(g => g.Count() > 1))
            lines.Report(path, $"has a line twice: '{twice.Key}'");
        lines.Require(read.Count(l => l.When.Count == 0 && BriefingText.Names(l.Text)?.Contains("outfit") == false) >= MinPlainLines, path,
            $"needs {MinPlainLines} lines without conditions and without {{outfit}}");
        return read;
    }

    private sealed class FileDto : ContentDto
    {
        public List<BriefingLineDto?>? Opened { get; set; }
        public List<BriefingLineDto?>? Taken { get; set; }
        public List<BriefingLineDto?>? Held { get; set; }
        public List<BriefingLineDto?>? Contract { get; set; }
        public List<BriefingLineDto?>? Encounter { get; set; }
        public List<BriefingLineDto?>? Quiet { get; set; }
    }
}
