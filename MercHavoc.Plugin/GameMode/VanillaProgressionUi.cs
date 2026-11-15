using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.GameMode;

/// <summary>
///     Hides the vanilla research and resource UI in merc mode: the Tech Tree and Engineering tabs and the resource
///     bar of the base menu, the mission HUD's resource tracker, and the resource columns of the mission end panel.
///     Elements are found by component type, falling back to their names; missing ones are logged and skipped.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(RewardPanelHandler), nameof(RewardPanelHandler._rewardTotalPanelItemHandler))]
internal static class VanillaProgressionUi
{
    private const string FeatureName = "Vanilla progression UI off";
    private const string BaseMenuScene = "MainGameMenu";

    private static readonly Dictionary<string, List<string>> HiddenByScene = new();
    private static ILogger _logger = null!;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(VanillaProgressionUi)))
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; merc mode shows the vanilla research and resource UI");
            return;
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    /// <summary>The elements hidden per scene, as of each scene's last load in merc mode, or "disabled".</summary>
    internal static string Describe()
    {
        if (!Features.IsEnabled(typeof(VanillaProgressionUi)))
            return "disabled";

        return HiddenByScene.Count == 0
            ? "none"
            : string.Join("; ", HiddenByScene.Select(e => $"{e.Key}: {(e.Value.Count == 0 ? "none" : string.Join(", ", e.Value))}"));
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!MercMode.State.IsActive)
            return;

        try
        {
            HideIn(scene);
        }
        catch (Exception e)
        {
            _logger.Error($"Failed to hide the vanilla progression UI in scene '{scene.name}'", e);
        }
    }

    private static void HideIn(Scene scene)
    {
        var transforms = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToList();

        var resourceBar = OrNamed(Objects<MaterialsDisplayHandler>(transforms), transforms, "ResourceDisplay");
        var researchTabs = OrNamed(Components<Toggle>(transforms).Where(OpensResearchPanel).Select(t => t.gameObject), transforms, "R&DToggle", "WorkshopToggle");
        var hudTracker = Objects<HudRewardTracker>(transforms);
        var rewardColumns = Components<RewardPanelHandler>(transforms).SelectMany(RewardResourceColumns);

        var hidden = resourceBar.Concat(researchTabs).Concat(hudTracker).Concat(rewardColumns).Distinct().ToList();
        foreach (var gameObject in hidden)
            gameObject.SetActive(false);

        HiddenByScene[scene.name] = hidden.Select(go => go.name).ToList();
        if (hidden.Count > 0)
            _logger.Info($"Hid vanilla progression UI in {scene.name}: {string.Join(", ", HiddenByScene[scene.name])}");
        if (scene.name == BaseMenuScene && (resourceBar.Count == 0 || researchTabs.Count < 2))
            _logger.Warn($"Found {resourceBar.Count} resource bar(s) and {researchTabs.Count} of 2 research tabs in {scene.name}");
    }

    /// <summary>True for a tab toggle that switches to a panel holding the tech tree or the engineering list.</summary>
    private static bool OpensResearchPanel(Toggle toggle)
    {
        if (toggle.group == null)
            return false;

        var events = toggle.onValueChanged;
        for (var i = 0; i < events.GetPersistentEventCount(); i++)
        {
            var target = events.GetPersistentTarget(i) switch
            {
                GameObject go => go,
                Component component => component.gameObject,
                _ => null
            };
            if (target != null && (target.GetComponentInChildren<UiResearchNoteHandler>(true) != null ||
                                   target.GetComponentInChildren<WorkshopNodeListBuilder>(true) != null))
                return true;
        }

        return false;
    }

    private static IEnumerable<GameObject> RewardResourceColumns(RewardPanelHandler panel)
    {
        if (panel._rewardTotalPanelItemHandler != null)
            yield return panel._rewardTotalPanelItemHandler.gameObject;
        foreach (var icons in panel.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Icons"))
            yield return icons.gameObject;
    }

    private static IEnumerable<T> Components<T>(IEnumerable<Transform> transforms) where T : Component =>
        transforms.Select(t => t.GetComponent<T>()).Where(c => c != null);

    private static IEnumerable<GameObject> Objects<T>(IEnumerable<Transform> transforms) where T : Component =>
        Components<T>(transforms).Select(c => c.gameObject);

    private static List<GameObject> OrNamed(IEnumerable<GameObject> found, IEnumerable<Transform> transforms, params string[] names)
    {
        var list = found.ToList();
        return list.Count > 0 ? list : transforms.Where(t => names.Contains(t.name)).Select(t => t.gameObject).ToList();
    }
}
