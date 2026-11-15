using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Saves;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.GameMode;

/// <summary>
///     Moves between the title screen and a company or vanilla session. A session starts from the title screen through
///     the game's own Continue loader, so the data managers load from whichever save root is active. Returning to the
///     title tears the managers down and leaves merc mode, so the next session loads them afresh.
/// </summary>
/// <remarks>Actions throw <see cref="InvalidOperationException" /> with a player-facing message when not possible.</remarks>
internal static class SessionFlow
{
    internal const string TitleScene = "OpeningScreen";
    internal const string HubScene = "MainGameMenu";

    private static ILogger _logger = null!;
    private static SlotStore _store = null!;
    private static GameObject? _openingManagersToKeep;

    /// <summary>The active company's name, or null in vanilla mode.</summary>
    public static string? CompanyName { get; private set; }

    public static bool OnTitleScreen => SceneManager.GetActiveScene().name == TitleScene;

    public static bool InHub => SceneManager.GetActiveScene().name == HubScene;

    internal static void Initialize(ILogger logger, SlotStore store)
    {
        _logger = logger;
        _store = store;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    public static IReadOnlyList<Slot> Slots() => _store.List();

    /// <summary>Creates a company slot and starts it.</summary>
    public static void NewCompany(string name)
    {
        RequireSessionStartable();
        if (!Core.Saves.CompanyName.TryParse(name, out var companyName))
            throw new InvalidOperationException($"Enter a company name of 1 to {Core.Saves.CompanyName.MaxLength} characters.");

        var slot = _store.Create(companyName!);
        _logger.Info($"Created company '{slot.Metadata.Name}' in slot '{slot.Id}'");
        Continue(slot.Id);
    }

    /// <summary>Enters merc mode for <paramref name="slotId" /> and loads the game's data from that slot.</summary>
    public static void Continue(SlotId slotId)
    {
        RequireSessionStartable();
        var slot = _store.List().FirstOrDefault(s => s.Id == slotId)
                   ?? throw new InvalidOperationException($"There is no company slot '{slotId}'.");
        var loader = TitleContinueLoader()
                     ?? throw new InvalidOperationException("The title screen's Continue loader was not found.");

        if (!MercMode.TryEnter(slotId.Value))
            throw new InvalidOperationException("Merc mode could not be entered; see the log.");

        CompanyName = slot.Metadata.Name;
        try
        {
            _store.MarkPlayed(slotId);
        }
        catch (Exception e)
        {
            _logger.Warn($"Could not update slot '{slotId}' metadata: {e.Message}");
        }

        _logger.Info($"Starting company '{CompanyName}'");
        loader.LoadScene();
    }

    /// <summary>Deletes a company slot. The active slot can't be deleted.</summary>
    public static void Delete(SlotId slotId)
    {
        if (!OnTitleScreen)
            throw new InvalidOperationException("Companies can only be deleted from the title screen.");
        if (MercMode.State.Slot == slotId)
            throw new InvalidOperationException($"Slot '{slotId}' is active and can't be deleted.");

        _store.Delete(slotId);
        _logger.Info($"Deleted company slot '{slotId}'");
    }

    /// <summary>
    ///     Saves the session's documents (merc mode only; vanilla saves on its own schedule), tears down the data
    ///     managers, leaves merc mode and loads the title screen.
    /// </summary>
    public static void ReturnToTitle()
    {
        if (!InHub)
            throw new InvalidOperationException("Returning to the title screen is only possible from the main game menu.");

        if (MercMode.State.IsActive)
            DataManagers.SaveDocuments();

        var roots = DataManagers.TearDown();
        if (!MercMode.TryExit())
            throw new InvalidOperationException("Merc mode could not be left; see the log.");

        CompanyName = null;
        var sceneLoadManager = Object.FindAnyObjectByType<SceneLoadManager>();
        _openingManagersToKeep = sceneLoadManager != null ? sceneLoadManager.transform.root.gameObject : null;
        _logger.Info($"Returning to the title screen; tore down {roots} data manager root(s)");
        SceneManager.LoadScene(TitleScene);
    }

    private static void RequireSessionStartable()
    {
        if (!OnTitleScreen)
            throw new InvalidOperationException("Companies can only be started from the title screen.");
        if (DataManagers.AnyActive)
            throw new InvalidOperationException("Game data is still loaded; return to the title screen first.");
    }

    private static SceneLoadHandler? TitleContinueLoader()
    {
        var panel = Object.FindObjectsByType<OpeningScreenButtonPanel>(FindObjectsSortMode.None)
            .FirstOrDefault(p => p._continueButton != null && p.loader != null);
        return panel != null ? panel.loader : null;
    }

    // The title scene creates the game's persistent opening managers (scene loading, Steam, settings). The game never
    // reloads it, so after a return to the title the fresh copies are disabled before they start and the originals
    // stay in charge.
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != TitleScene || _openingManagersToKeep == null)
            return;

        var duplicates = Object.FindObjectsByType<SceneLoadManager>(FindObjectsSortMode.None)
            .Select(manager => manager.transform.root.gameObject)
            .Where(root => root != _openingManagersToKeep)
            .Distinct()
            .ToList();
        foreach (var root in duplicates)
        {
            root.SetActive(false);
            Object.Destroy(root);
        }

        _openingManagersToKeep = null;
        _logger.Info($"Title screen reloaded; removed {duplicates.Count} duplicate opening manager root(s)");
    }
}
