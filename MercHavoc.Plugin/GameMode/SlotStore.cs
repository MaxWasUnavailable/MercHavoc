using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Text;
using Newtonsoft.Json;

namespace MercHavoc.Plugin.GameMode;

/// <summary>An outfit slot as listed by the slot picker, with its company as read when it was listed.</summary>
internal sealed class Slot(SlotId id, SlotMetadata metadata, CompanyRead company)
{
    public SlotId Id { get; } = id;

    public SlotMetadata Metadata { get; } = metadata;

    public CompanyRead Company { get; } = company;

    /// <summary>True if the outfit's company was read and the outfit hasn't ended.</summary>
    public bool CanContinue => Company.Company is { HasEnded: false };

    /// <summary>One line for the player on where the outfit stands, or why it can't be continued.</summary>
    public string Status => Company switch
    {
        { Company: { End: { } end } } => Describe(end),
        { Company: { } company } => $"{Formats.Date(company.Date)} | {Formats.Scrip(company.Funds)}",
        { Failure: CompanyReadFailure.Missing } => "No company record",
        { Failure: CompanyReadFailure.UnsupportedVersion } => "Saved by a newer version of MercHavoc",
        _ => "Damaged company record"
    };

    /// <summary>How an outfit ended, for the player.</summary>
    public static string Describe(OutfitEnd end) => $"{(end.Reason == OutfitEndReason.Bankrupt ? "Bankrupt" : "Retired")} on {Formats.Date(end.Date)}";
}

/// <summary>
///     Outfit slots on disk: one folder per slot under <c>Saves/MercHavoc</c>, each with a <c>slot.json</c>
///     metadata document and the outfit's <see cref="CompanyDocument.FileName" /> next to the game's own documents.
///     Documents are written atomically.
/// </summary>
internal sealed class SlotStore(string slotsRoot, ILogger logger)
{
    private const string MetadataFile = "slot.json";

    // Slots are founded in a folder with this prefix and moved into place once complete. '.' can't appear in a slot
    // id, so such a folder is never listed.
    private const string FoundingPrefix = ".founding-";

    /// <summary>All slots, most recently played first. A slot folder without valid metadata is listed under its id.</summary>
    public IReadOnlyList<Slot> List()
    {
        if (!Directory.Exists(slotsRoot))
            return [];

        return Directory.GetDirectories(slotsRoot)
            .Select(Path.GetFileName)
            .Select(name => SlotId.TryParse(name, out var id) ? id : null)
            .Where(id => id != null)
            .Select(id => new Slot(id!, ReadMetadata(id!), ReadCompany(id!)))
            .OrderByDescending(slot => slot.Metadata.LastPlayedUtc)
            .ToList();
    }

    /// <summary>
    ///     Creates a slot for a new outfit founded with the starting scenario <paramref name="scenarioId" />, with an id
    ///     derived from its name, holding <paramref name="documents" /> by file name. The slot appears complete or not at
    ///     all: it is written in a hidden folder that is moved into place last.
    /// </summary>
    public Slot Create(OutfitName name, string scenarioId, IReadOnlyDictionary<string, object> documents)
    {
        Directory.CreateDirectory(slotsRoot);
        foreach (var leftover in Directory.GetDirectories(slotsRoot, FoundingPrefix + "*"))
            Directory.Delete(leftover, true);

        var id = SlotId.ForName(name, List().Select(slot => slot.Id));
        var now = DateTime.UtcNow;
        var metadata = new SlotMetadata { Name = name.Value, ScenarioId = scenarioId, CreatedUtc = now, LastPlayedUtc = now };
        var founding = Path.Combine(slotsRoot, FoundingPrefix + id.Value);
        Directory.CreateDirectory(founding);
        try
        {
            WriteJson(Path.Combine(founding, MetadataFile), metadata);
            foreach (var document in documents)
                WriteJson(Path.Combine(founding, document.Key), document.Value);
            Directory.Move(founding, SlotPath(id));
        }
        catch
        {
            Directory.Delete(founding, true);
            throw;
        }

        return new Slot(id, metadata, ReadCompany(id));
    }

    /// <summary>Records that <paramref name="id" /> is being played now.</summary>
    public void MarkPlayed(SlotId id)
    {
        var metadata = ReadMetadata(id);
        metadata.LastPlayedUtc = DateTime.UtcNow;
        WriteJson(Path.Combine(SlotPath(id), MetadataFile), metadata);
    }

    /// <summary>Deletes the slot's folder with everything in it; returns false if there is no such slot.</summary>
    public bool Delete(SlotId id)
    {
        var path = SlotPath(id);
        if (!Directory.Exists(path))
            return false;

        Directory.Delete(path, true);
        return true;
    }

    /// <summary>Reads the slot's company document.</summary>
    public CompanyRead ReadCompany(SlotId id)
    {
        var path = Path.Combine(SlotPath(id), CompanyDocument.FileName);
        try
        {
            return CompanyDocument.Read(File.Exists(path) ? File.ReadAllText(path) : null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new CompanyRead(null, CompanyReadFailure.Malformed, $"Could not read {path}: {e.Message}");
        }
    }

    /// <summary>Writes <paramref name="company" /> as the slot's company document.</summary>
    public void WriteCompany(SlotId id, Company company) => WriteDocument(id, CompanyDocument.FileName, CompanyDocument.From(company));

    /// <summary>The JSON of the slot's document <paramref name="fileName" />, or null if there is none.</summary>
    public string? ReadDocument(SlotId id, string fileName)
    {
        var path = Path.Combine(SlotPath(id), fileName);
        return File.Exists(path) ? File.ReadAllText(path) : null;
    }

    /// <summary>Writes <paramref name="document" /> as the slot's document <paramref name="fileName" />, atomically.</summary>
    public void WriteDocument(SlotId id, string fileName, object document) => WriteJson(Path.Combine(SlotPath(id), fileName), document);

    private string SlotPath(SlotId id) => Path.Combine(slotsRoot, id.Value);

    private SlotMetadata ReadMetadata(SlotId id)
    {
        var path = Path.Combine(SlotPath(id), MetadataFile);
        try
        {
            if (File.Exists(path) && JsonConvert.DeserializeObject<SlotMetadata>(File.ReadAllText(path)) is { } metadata)
                return metadata;
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            logger.Warn($"Unreadable slot document {path}: {e.Message}");
        }

        return new SlotMetadata
        {
            Name = id.Value,
            CreatedUtc = Directory.GetCreationTimeUtc(SlotPath(id)),
            LastPlayedUtc = Directory.GetLastWriteTimeUtc(SlotPath(id))
        };
    }

    // Writes the document as indented JSON, as the game writes its documents. A temporary file is swapped in, so an
    // interrupted write never leaves a truncated document.
    private static void WriteJson(string path, object document)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonConvert.SerializeObject(document, Formatting.Indented));
        if (File.Exists(path))
            File.Replace(temp, path, null);
        else
            File.Move(temp, path);
    }
}
