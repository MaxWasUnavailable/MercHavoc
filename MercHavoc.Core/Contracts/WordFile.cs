using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     The parsed word lists contract templates share: JSON with a <c>schemaVersion</c> and <c>lists</c> of words by name,
///     which a template's <c>vars</c> take as <c>"@name"</c>. Comments are allowed and unknown fields are errors.
/// </summary>
public sealed class WordFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>What a word can't be, for error messages.</summary>
    internal const string WordRule = "a word can't be empty, start with @ or hold braces";

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private WordFile(IReadOnlyDictionary<string, IReadOnlyList<string>> lists, IReadOnlyList<string> errors)
    {
        Lists = lists;
        Errors = errors;
    }

    /// <summary>The words by list name; empty if the file has problems.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Lists { get; }

    /// <summary>Problems found in the file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses a word file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static WordFile Parse(string json)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid word file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid word file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported word file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");

        var lists = (file.Lists ?? []).ToDictionary(l => l.Key, l => (IReadOnlyList<string>)(l.Value ?? []));
        var errors = lists.Where(l => l.Value.Count == 0).Select(l => $"list '{l.Key}' has no words")
            .Concat(lists.Where(l => !l.Value.All(IsWord)).Select(l => $"list '{l.Key}': {WordRule}")).ToArray();
        return errors.Length > 0 ? Failed(errors) : new WordFile(lists, []);
    }

    /// <summary>True if <paramref name="word" /> can fill a placeholder (<see cref="WordRule" />).</summary>
    internal static bool IsWord(string? word) => !string.IsNullOrWhiteSpace(word) && word![0] != '@' && word.IndexOfAny(['{', '}']) < 0;

    private static WordFile Failed(params string[] errors) => new(new Dictionary<string, IReadOnlyList<string>>(), errors);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public Dictionary<string, List<string>?>? Lists { get; set; }
    }
}
