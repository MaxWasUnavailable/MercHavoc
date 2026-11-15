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

    /// <summary>Creates a slot for a new outfit, with an id derived from its name.</summary>
    public Slot Create(OutfitName name)
    {
        var id = SlotId.ForName(name, List().Select(slot => slot.Id));
        var now = DateTime.UtcNow;
        var metadata = new SlotMetadata { Name = name.Value, CreatedUtc = now, LastPlayedUtc = now };
        Directory.CreateDirectory(SlotPath(id));
        WriteMetadata(id, metadata);
        return new Slot(id, metadata);
    }

    /// <summary>Records that <paramref name="id" /> is being played now.</summary>
    public void MarkPlayed(SlotId id)
    {
        var metadata = ReadMetadata(id);
        metadata.LastPlayedUtc = DateTime.UtcNow;
        WriteMetadata(id, metadata);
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

    private string SlotPath(SlotId id) => Path.Combine(slotsRoot, id.Value);

    private SlotMetadata ReadMetadata(SlotId id)
    {
        var file = Path.Combine(SlotPath(id), MetadataFile);
        try
        {
            if (File.Exists(file) && JsonConvert.DeserializeObject<SlotMetadata>(File.ReadAllText(file)) is { } metadata)
                return metadata;
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            logger.Warn($"Unreadable slot metadata {file}: {e.Message}");
        }

        return new SlotMetadata
        {
            Name = id.Value,
            CreatedUtc = Directory.GetCreationTimeUtc(SlotPath(id)),
            LastPlayedUtc = Directory.GetLastWriteTimeUtc(SlotPath(id))
        };
    }

    // Writes a temporary file and swaps it in, so an interrupted write never leaves a truncated slot.json.
    private void WriteMetadata(SlotId id, SlotMetadata metadata)
    {
        var file = Path.Combine(SlotPath(id), MetadataFile);
        var temp = file + ".tmp";
        File.WriteAllText(temp, JsonConvert.SerializeObject(metadata, Formatting.Indented));
        if (File.Exists(file))
            File.Replace(temp, file, null);
        else
            File.Move(temp, file);
    }
}
