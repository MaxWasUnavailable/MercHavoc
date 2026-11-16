using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.UI.Native;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.GameMode;

/// <summary>
///     Hides the vanilla research and resource UI in merc mode: the resource bar of the base menu, its Tech Tree and
///     Engineering tab toggles (recognised by type and by name) and those tabs' content, the mission HUD's resource
///     tracker, and the resource columns of the mission end panel. <see cref="MenuTabs" /> shows the two toggles again
///     once it has installed the merc tabs. Elements are found by component type, falling back to their names; missing
///     ones are logged and skipped. Objects of the mod (named <c>MercHavoc.*</c>) are left alone.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(RewardPanelHandler), nameof(RewardPanelHandler._rewardTotalPanelItemHandler))]
internal static class VanillaProgressionUi
{
    private const string FeatureName = "Vanilla progression UI off";
    private const string BaseMenuScene = "MainGameMenu";
    private const string ModPrefix = "MercHavoc.";

    private static readonly MenuTab[] ResearchTabs = [MenuTab.Hub, MenuTab.Bay];
    private static readonly string[] ToggleNames = ["R&DToggle", "WorkshopToggle"];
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
        var tabs = TabToggles.Find(transforms);
        var researchToggles = ResearchTabs.Select(tabs.Toggle).Where(t => t != null).Select(t => t!.gameObject)
            .Concat(transforms.Where(t => ToggleNames.Contains(t.name) && t.GetComponent<Toggle>() != null).Select(t => t.gameObject));
        var researchContent = ResearchTabs.Select(tabs.Panel).Where(panel => panel != null).SelectMany(panel => VanillaChildren(panel!));
        var researchTabs = researchToggles.Concat(researchContent).ToList();
        var hudTracker = Objects<HudRewardTracker>(transforms);
        var rewardColumns = Components<RewardPanelHandler>(transforms).SelectMany(RewardResourceColumns);

        var hidden = resourceBar.Concat(researchTabs).Concat(hudTracker).Concat(rewardColumns).Distinct().ToList();
        foreach (var gameObject in hidden)
            gameObject.SetActive(false);

        HiddenByScene[scene.name] = hidden.Select(go => go.name).ToList();
        if (hidden.Count > 0)
            _logger.Info($"Hid vanilla progression UI in {scene.name}: {string.Join(", ", HiddenByScene[scene.name])}");
        if (scene.name == BaseMenuScene && (resourceBar.Count == 0 || ResearchTabs.Any(t => tabs.Panel(t) == null)))
            _logger.Warn($"Found {resourceBar.Count} resource bar(s) and {ResearchTabs.Count(t => tabs.Panel(t) != null)} of 2 research tabs in {scene.name}");
    }

    private static IEnumerable<GameObject> VanillaChildren(GameObject panel) =>
        panel.transform.Cast<Transform>().Where(child => !child.name.StartsWith(ModPrefix, StringComparison.Ordinal)).Select(child => child.gameObject);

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
