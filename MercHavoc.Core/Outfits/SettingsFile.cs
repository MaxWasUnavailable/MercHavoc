using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Outfits;

/// <summary>
///     A parsed outfit settings content file: JSON with a <c>schemaVersion</c> and the <c>settings</c>, each with an
///     <c>id</c>, a <c>label</c>, a <c>kind</c> (number, toggle or choice), a <c>default</c>, and for a number its
///     <c>min</c>, <c>max</c>, <c>step</c> (1 if left out) and <c>unit</c>, for a choice its <c>choices</c> (<c>id</c> and
///     <c>label</c>). Comments are allowed and unknown fields are errors, so a misspelt field doesn't silently fall back
///     to a default.
/// </summary>
public sealed class SettingsFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private SettingsFile(SettingCatalog? catalog, IReadOnlyList<string> errors)
    {
        Catalog = catalog;
        Errors = errors;
    }

    /// <summary>The settings, or null if the file has problems.</summary>
    public SettingCatalog? Catalog { get; }

    /// <summary>Problems found in the file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses a settings file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static SettingsFile Parse(string json)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid settings file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid settings file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported settings file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");

        var errors = new List<string>();
        var definitions = new List<SettingDefinition>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (dto, index) in (file.Settings ?? []).Select((dto, index) => (dto, index)))
        {
            var name = string.IsNullOrWhiteSpace(dto.Id) ? $"setting {index + 1}" : $"setting '{dto.Id}'";
            var problems = new List<string>();
            if (string.IsNullOrWhiteSpace(dto.Id))
                problems.Add("has no id");
            else if (!ids.Add(dto.Id!))
                problems.Add("is defined more than once");
            if (string.IsNullOrWhiteSpace(dto.Label))
                problems.Add("has no label");
            if (Definition(dto, problems) is { } definition && problems.Count == 0)
                definitions.Add(definition);
            errors.AddRange(problems.Select(problem => $"{name} {problem}"));
        }

        return errors.Count > 0 ? new SettingsFile(null, errors) : new SettingsFile(new SettingCatalog(definitions), []);
    }

    private static SettingsFile Failed(string error) => new(null, [error]);

    // The definition of dto, with what is wrong with it in problems; null if its kind is unknown.
    private static SettingDefinition? Definition(SettingDto dto, List<string> problems)
    {
        if (!Enum.TryParse<SettingKind>(dto.Kind, true, out var kind) || !Enum.IsDefined(typeof(SettingKind), kind))
        {
            problems.Add($"has kind '{dto.Kind}'; expected number, toggle or choice");
            return null;
        }

        var choices = (dto.Choices ?? []).Select(choice => new SettingChoice(choice.Id ?? "", choice.Label ?? "")).ToList();
        if (kind == SettingKind.Number && (dto.Step <= 0 || dto.Min > dto.Max))
            problems.Add("needs a min at most its max and a step above 0");
        if (kind == SettingKind.Choice && (choices.Count < 2 || choices.Any(choice => choice.Id == "" || choice.Label == "")))
            problems.Add("needs two or more choices, each with an id and a label");
        if (problems.Count > 0)
            return null;

        var definition = new SettingDefinition(dto.Id!, dto.Label!, kind, "", dto.Min, dto.Max, dto.Step, choices, dto.Unit ?? "");
        if (definition.Parse(Text(dto.Default), out var value) is { } problem)
        {
            problems.Add($"has a default that isn't one of its values ({problem})");
            return null;
        }

        return definition with { Default = value };
    }

    private static string Text(JToken? token) => token switch
    {
        null => "",
        { Type: JTokenType.Boolean } => token.Value<bool>() ? "on" : "off",
        { Type: JTokenType.Integer or JTokenType.Float } => token.Value<double>().ToString(CultureInfo.InvariantCulture),
        _ => token.ToString()
    };

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public List<SettingDto>? Settings { get; set; }
    }

    private sealed class SettingDto
    {
        public string? Id { get; set; }
        public string? Label { get; set; }
        public string? Kind { get; set; }
        public JToken? Default { get; set; }
        public double Min { get; set; }
        public double Max { get; set; }
        public double Step { get; set; } = 1;
        public string? Unit { get; set; }
        public List<ChoiceDto>? Choices { get; set; }
    }

    private sealed class ChoiceDto
    {
        public string? Id { get; set; }
        public string? Label { get; set; }
    }
}
