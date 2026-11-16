using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;

namespace MercHavoc.Core.ReleaseNotes;

/// <summary>
///     A parsed release notes content file: JSON with a <c>schemaVersion</c> and the <c>releases</c>, newest first. A
///     release has a <c>version</c>, a <c>date</c> (<c>yyyy-MM-dd</c> or <c>unreleased</c>) and at least one line in
///     <c>highlights</c> or <c>general</c>. Comments are allowed and unknown fields are errors.
/// </summary>
public sealed class ReleaseNotesFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private ReleaseNotesFile(ReleaseHistory? history, IReadOnlyList<string> errors)
    {
        History = history;
        Errors = errors;
    }

    /// <summary>The release notes, or null if the file has problems.</summary>
    public ReleaseHistory? History { get; }

    /// <summary>Problems found in the file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses a release notes file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static ReleaseNotesFile Parse(string json)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid release notes file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid release notes file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported release notes file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");
        if (file.Releases is not { Count: > 0 } entries)
            return Failed("The release notes file has no releases");

        var errors = new List<string>();
        var releases = new List<Release>();
        foreach (var (entry, index) in entries.Select((entry, index) => (entry, index)))
        {
            var where = $"releases entry {index}";
            var highlights = entry.Highlights ?? [];
            var general = entry.General ?? [];
            if (string.IsNullOrWhiteSpace(entry.Version))
                errors.Add($"{where} has no version");
            else if (releases.Any(r => r.Version == entry.Version))
                errors.Add($"{where}: version {entry.Version} is listed more than once");
            else if (!ValidDate(entry.Date))
                errors.Add($"{where}: date must be yyyy-MM-dd or {Release.UnreleasedDate}");
            else if (highlights.Count + general.Count == 0)
                errors.Add($"{where} has no notes");
            else if (highlights.Concat(general).Any(string.IsNullOrWhiteSpace))
                errors.Add($"{where} has a blank line");
            else
                releases.Add(new Release(entry.Version!, entry.Date!, highlights, general));
        }

        return errors.Count > 0 ? new ReleaseNotesFile(null, errors) : new ReleaseNotesFile(new ReleaseHistory(releases), []);
    }

    private static bool ValidDate(string? date) =>
        date == Release.UnreleasedDate ||
        DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private static ReleaseNotesFile Failed(string error) => new(null, [error]);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public List<ReleaseDto>? Releases { get; set; }
    }

    private sealed class ReleaseDto
    {
        public string? Version { get; set; }
        public string? Date { get; set; }
        public List<string>? Highlights { get; set; }
        public List<string>? General { get; set; }
    }
}
