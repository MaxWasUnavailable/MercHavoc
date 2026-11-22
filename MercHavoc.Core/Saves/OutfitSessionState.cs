using System;
using System.IO;

namespace MercHavoc.Core.Saves;

/// <summary>
///     Whether an outfit session is running, for which slot, and the slot's save root that replaces the vanilla save
///     folder. The vanilla save folder is never used: without a session there is no save root.
/// </summary>
public sealed class OutfitSessionState
{
    private const string SavesFolder = "Saves";
    private const string ModFolder = "MercHavoc";

    /// <summary>True while an outfit's slot is loaded.</summary>
    public bool IsActive => Slot != null;

    /// <summary>The loaded slot, or null without a session.</summary>
    public SlotId? Slot { get; private set; }

    /// <summary>The loaded slot's save root (<c>Saves/MercHavoc/&lt;slot&gt;</c>), or null without a session.</summary>
    public string? SaveRoot { get; private set; }

    /// <summary>The loaded slot's save root; throws without a session, as there is no other save root to use.</summary>
    public string RequireSaveRoot() =>
        SaveRoot ?? throw new InvalidOperationException("No outfit is loaded, so there is no save root; the vanilla save is never used");

    /// <summary>The folder that holds one subfolder per slot (<c>Saves/MercHavoc</c>).</summary>
    public static string SlotsRoot(string persistentDataPath) => Path.Combine(persistentDataPath, SavesFolder, ModFolder);

    /// <summary>Starts the session of <paramref name="slot" /> under the game's persistent data folder.</summary>
    public void Start(SlotId slot, string persistentDataPath)
    {
        SaveRoot = Path.Combine(SlotsRoot(persistentDataPath), slot.Value);
        Slot = slot;
    }

    /// <summary>Ends the session.</summary>
    public void End()
    {
        Slot = null;
        SaveRoot = null;
    }
}
