using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Bases;

/// <summary>
///     The parsed layer file of the base's drawing: JSON with a <c>schemaVersion</c>, the canvas's <c>width</c> and
///     <c>height</c> in pixels, and the <c>layers</c> from back to front. Unknown fields are errors.
/// </summary>
public sealed class BaseDrawingFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 1;

    private BaseDrawingFile(BaseDrawing? drawing, IReadOnlyList<string> errors)
    {
        Drawing = drawing;
        Errors = errors;
    }

    /// <summary>The drawing, or null if the file has problems.</summary>
    public BaseDrawing? Drawing { get; }

    /// <summary>Problems found in the file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>Parses a layer file. Problems are reported in <see cref="Errors" />, never thrown.</summary>
    public static BaseDrawingFile Parse(string json)
    {
        FileDto file;
        try
        {
            file = JObject.Parse(json).ToObject<FileDto>(ContractFile.TemplateSerializer)!;
        }
        catch (JsonException e)
        {
            return new BaseDrawingFile(null, [$"Invalid layer file: {ContractFile.OneLine(e)}"]);
        }

        if (file.SchemaVersion != CurrentSchemaVersion)
            return new BaseDrawingFile(null, [$"Unsupported layer file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}"]);

        var layers = file.Layers ?? [];
        var errors = new List<string>();
        if (file.Width < 1 || file.Height < 1)
            errors.Add("width and height must be at least 1");
        if (layers.Count == 0)
            errors.Add("there are no layers");
        errors.AddRange(layers.Where(layer => !ContentId.IsValid(layer ?? "")).Select(layer => $"layer '{layer}': {ContentId.Rule}"));
        errors.AddRange(layers.GroupBy(layer => layer).Where(same => same.Count() > 1).Select(same => $"layer '{same.Key}' is listed twice"));
        return errors.Count == 0 ? new BaseDrawingFile(new BaseDrawing(file.Width, file.Height, layers), []) : new BaseDrawingFile(null, errors);
    }

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public List<string>? Layers { get; set; }
    }
}
