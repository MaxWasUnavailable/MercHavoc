using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Saves;
using Newtonsoft.Json;

namespace MercHavoc.Plugin.GameMode;

/// <summary>An outfit slot as listed by the slot picker.</summary>
internal sealed class Slot(SlotId id, SlotMetadata metadata)
{
    public SlotId Id { get; } = id;

    public SlotMetadata Metadata { get; } = metadata;
}

/// <summary>
///     Outfit slots on disk: one folder per slot under <c>Saves/MercHavoc</c>, each with a <c>slot.json</c>
///     metadata document next to the game's own documents.
/// </summary>
internal sealed class SlotStore(string slotsRoot, ILogger logger)
{
    private const string MetadataFile = "slot.json";

    /// <summary>All slots, most recently played first. A slot folder without valid metadata is listed under its id.</summary>
    public IReadOnlyList<Slot> List()
    {
        if (!Directory.Exists(slotsRoot))
            return [];

        return Directory.GetDirectories(slotsRoot)
            .Select(Path.GetFileName)
            .Select(name => SlotId.TryParse(name, out var id) ? id : null)
            .Where(id => id != null)
            .Select(id => new Slot(id!, ReadMetadata(id!)))
            .OrderByDescending(slot => slot.Metadata.LastPlayedUtc)
            .ToList();
    }

    /// <summary>
    ///     Creates a slot for a new outfit founded with the starting scenario <paramref name="scenarioId" />, with an id
    ///     derived from its name.
    /// </summary>
    public Slot Create(OutfitName name, string scenarioId)
    {
        var id = SlotId.ForName(name, List().Select(slot => slot.Id));
        var now = DateTime.UtcNow;
        var metadata = new SlotMetadata { Name = name.Value, ScenarioId = scenarioId, CreatedUtc = now, LastPlayedUtc = now };
        Directory.CreateDirectory(SlotPath(id));
        WriteDocument(id, MetadataFile, metadata);
        return new Slot(id, metadata);
    }

    /// <summary>Records that <paramref name="id" /> is being played now.</summary>
    public void MarkPlayed(SlotId id)
    {
        var metadata = ReadMetadata(id);
        metadata.LastPlayedUtc = DateTime.UtcNow;
        WriteDocument(id, MetadataFile, metadata);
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

    /// <summary>Reads the JSON document <paramref name="file" /> in the slot's folder; null if it is missing or unreadable.</summary>
    public T? ReadDocument<T>(SlotId id, string file) where T : class
    {
        var path = Path.Combine(SlotPath(id), file);
        try
        {
            return File.Exists(path) ? JsonConvert.DeserializeObject<T>(File.ReadAllText(path)) : null;
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            logger.Warn($"Unreadable slot document {path}: {e.Message}");
            return null;
        }
    }

    /// <summary>
    ///     Writes <paramref name="document" /> as indented JSON, as the game writes its documents, to
    ///     <paramref name="file" /> in the slot's folder. A temporary file is swapped in, so an interrupted write never
    ///     leaves a truncated document.
    /// </summary>
    public void WriteDocument(SlotId id, string file, object document)
    {
        var path = Path.Combine(SlotPath(id), file);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonConvert.SerializeObject(document, Formatting.Indented));
        if (File.Exists(path))
            File.Replace(temp, path, null);
        else
            File.Move(temp, path);
    }

    private string SlotPath(SlotId id) => Path.Combine(slotsRoot, id.Value);

    private SlotMetadata ReadMetadata(SlotId id) =>
        ReadDocument<SlotMetadata>(id, MetadataFile) ?? new SlotMetadata
        {
            Name = id.Value,
            CreatedUtc = Directory.GetCreationTimeUtc(SlotPath(id)),
            LastPlayedUtc = Directory.GetLastWriteTimeUtc(SlotPath(id))
        };
}
