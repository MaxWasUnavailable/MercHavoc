using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using Newtonsoft.Json;

namespace MercHavoc.Core.Items;

/// <summary>A keyword's texts for a card, its placeholders filled: the row's name and value, the tooltip's text and number rows.</summary>
/// <param name="Name">The row's name, and the tooltip's title.</param>
/// <param name="Value">The row's value; empty for a keyword without one.</param>
/// <param name="Tooltip">The tooltip's text.</param>
/// <param name="Rows">The tooltip's number rows, each a name and a value.</param>
public sealed record KeywordText(string Name, string Value, string Tooltip, IReadOnlyList<(string Name, string Value)> Rows);

/// <summary>
///     The parsed keyword file: JSON with a <c>schemaVersion</c> and <c>keywords</c>, each an <c>id</c> of
///     <see cref="CardKeywords.Placeholders" />, the <c>name</c> of the card's row, its optional <c>value</c>, the
///     <c>tooltip</c> and its number <c>rows</c>, each a <c>name</c> and a <c>value</c>. The texts take the
///     placeholders of their id in braces (<see cref="BriefingText" />). Comments are allowed and unknown fields are errors.
///     A keyword with problems is left out; every id needs a keyword.
/// </summary>
public sealed class CardKeywordBook
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private readonly IReadOnlyDictionary<string, KeywordDto> _keywords;

    private CardKeywordBook(IReadOnlyDictionary<string, KeywordDto> keywords, IReadOnlyList<string> errors)
    {
        _keywords = keywords;
        Errors = errors;
    }

    /// <summary>A book without keywords.</summary>
    public static CardKeywordBook Empty { get; } = new(new Dictionary<string, KeywordDto>(), []);

    /// <summary>Problems found in the file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses a keyword file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static CardKeywordBook Parse(string json)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid keyword file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid keyword file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported keyword file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");

        var errors = new List<string>();
        var keywords = new Dictionary<string, KeywordDto>();
        foreach (var keyword in (file.Keywords ?? []).Where(k => k != null).Select(k => k!))
        {
            var id = keyword.Id ?? "";
            if (keywords.ContainsKey(id))
                errors.Add($"keyword '{id}' is defined twice");
            else if (Problems(keyword).ToList() is { Count: > 0 } problems)
                errors.AddRange(problems);
            else
                keywords[id] = keyword;
        }

        errors.AddRange(CardKeywords.Placeholders.Keys.Where(id => !keywords.ContainsKey(id)).Select(id => $"no keyword '{id}'"));
        return new CardKeywordBook(keywords, errors);
    }

    /// <summary>The texts of <paramref name="keyword" /> filled with its values, or null if it has no entry or its name, value or tooltip lacks a value.</summary>
    public KeywordText? Resolve(CardKeyword keyword)
    {
        if (!_keywords.TryGetValue(keyword.Id, out var entry))
            return null;
        var values = keyword.Values.ToDictionary(v => v.Key, v => (string?)v.Value);
        var name = BriefingText.Fill(entry.Name!, values);
        var value = entry.Value == null ? "" : BriefingText.Fill(entry.Value, values);
        var tooltip = BriefingText.Fill(entry.Tooltip!, values);
        if (name == null || value == null || tooltip == null)
            return null;
        var rows = (entry.Rows ?? []).Select(row => (Name: BriefingText.Fill(row!.Name!, values), Value: BriefingText.Fill(row.Value!, values)))
            .Where(row => row.Name != null && row.Value != null).Select(row => (row.Name!, row.Value!)).ToList();
        return new KeywordText(name, value, tooltip, rows);
    }

    private static IEnumerable<string> Problems(KeywordDto keyword)
    {
        var where = $"keyword '{keyword.Id}'";
        if (keyword.Id == null || !CardKeywords.Placeholders.TryGetValue(keyword.Id, out var placeholders))
        {
            yield return $"{where}: unknown id; expected {string.Join(", ", CardKeywords.Placeholders.Keys)}";
            yield break;
        }

        foreach (var (field, text) in new[] { ("name", keyword.Name), ("value", keyword.Value), ("tooltip", keyword.Tooltip) })
        {
            if (text == null && field == "value")
                continue;
            if (string.IsNullOrWhiteSpace(text))
                yield return $"{where}: the {field} is missing";
            else
                foreach (var problem in BriefingText.Problems(text!, field == "name" ? [] : placeholders.ToList()))
                    yield return $"{where}, {field}: {problem}";
        }

        var rows = keyword.Rows ?? [];
        for (var i = 0; i < rows.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(rows[i]?.Name) || string.IsNullOrWhiteSpace(rows[i]?.Value))
                yield return $"{where}, row {i + 1}: a row needs a name and a value";
            else
                foreach (var problem in new[] { rows[i]!.Name!, rows[i]!.Value! }.SelectMany(text => BriefingText.Problems(text, placeholders.ToList())))
                    yield return $"{where}, row {i + 1}: {problem}";
        }
    }

    private static CardKeywordBook Failed(string error) => new(new Dictionary<string, KeywordDto>(), [error]);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public List<KeywordDto?>? Keywords { get; set; }
    }

    private sealed class KeywordDto
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Value { get; set; }
        public string? Tooltip { get; set; }
        public List<RowDto?>? Rows { get; set; }
    }

    private sealed class RowDto
    {
        public string? Name { get; set; }
        public string? Value { get; set; }
    }
}
