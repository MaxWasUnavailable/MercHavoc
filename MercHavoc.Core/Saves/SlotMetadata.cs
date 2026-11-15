using System;

namespace MercHavoc.Core.Saves;

/// <summary>
///     The slot picker's view of a company slot, stored as <c>slot.json</c> in the slot's folder.
/// </summary>
public sealed class SlotMetadata
{
    /// <summary>The current <see cref="SchemaVersion" />.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Format version of the stored document.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>The company's display name.</summary>
    public string Name { get; set; } = "";

    /// <summary>When the slot was created (UTC).</summary>
    public DateTime CreatedUtc { get; set; }

    /// <summary>When the slot was last entered (UTC).</summary>
    public DateTime LastPlayedUtc { get; set; }
}
