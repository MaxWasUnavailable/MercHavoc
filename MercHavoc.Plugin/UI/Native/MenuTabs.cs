using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     The main game menu's merc tabs: the Strategic Map, Tech Tree and Engineering tabs relabelled as the
///     contract board, the hub and the unit bay, the latter two with a mod root (<see cref="TabRoot" />) that their
///     <see cref="ITabPage" /> fills. <see cref="VanillaProgressionUi" /> hides those two tabs' toggles and vanilla
///     content first; they are shown again only once everything is installed. Installed each time the main game menu
///     loads with an outfit; when a template (<see cref="NativeTemplates" />) or a tab is missing, or installing throws,
///     it is logged and the two tabs stay hidden for that visit.
/// </summary>
[Feature(FeatureName)]
internal static class MenuTabs
{
    internal const string FeatureName = "Native menu tabs";
    private const string ModPrefix = "MercHavoc.";

    private static readonly Dictionary<MenuTab, (string Title, string Subtitle)> Labels = new()
    {
        [MenuTab.Map] = ("Strategic Map", "Contracts"),
        [MenuTab.Hub] = ("Hub", "Outfit"),
        [MenuTab.Bay] = ("Unit Bay", "Units and Stock")
    };

    private static readonly MenuTab[] RootedTabs = [MenuTab.Hub, MenuTab.Bay];
    private static readonly Dictionary<MenuTab, TabRoot> Roots = new();

    private static ILogger _logger = null!;
    private static TabToggles? _toggles;
    private static string _status = "not installed";
    private static bool _blocked;

    /// <summary>
    ///     Raised once the tabs are installed in a freshly loaded main game menu, for selecting a tab on arrival. Each
    ///     subscriber runs on its own; one that throws is logged.
    /// </summary>
    public static event Action? Installed;

    /// <summary>True while the main game menu shows the merc tabs.</summary>
    public static bool IsInstalled => _toggles != null && Roots.Count == RootedTabs.Length && Roots.Values.All(r => r != null);

    /// <summary>
    ///     True while a modal screen covers the tabs: a <see cref="CanvasGroup" /> on the object holding the toggles and
    ///     their panels takes their input. Cleared on every scene load.
    /// </summary>
    public static bool Blocked
    {
        get => _blocked && IsInstalled;
        set
        {
            _blocked = value;
            if (!IsInstalled || _toggles!.Container() is not { } container)
                return;
            var group = container.GetComponent<CanvasGroup>();
            if (group == null)
                group = container.gameObject.AddComponent<CanvasGroup>();
            group.interactable = !value;
        }
    }

    /// <summary>The root canvas of the tabs, which a modal screen covers, or null when the tabs aren't installed.</summary>
    public static Canvas? Canvas
    {
        get
        {
            var canvas = IsInstalled ? _toggles!.Toggle(MenuTab.Map)!.GetComponentInParent<Canvas>() : null;
            return canvas == null ? null : canvas.rootCanvas;
        }
    }

    /// <summary>The tab shown, or null when the tabs aren't installed.</summary>
    public static MenuTab? Shown =>
        !IsInstalled ? null : _toggles!.Tabs.Where(t => _toggles.Toggle(t)!.isOn).Cast<MenuTab?>().FirstOrDefault();

    /// <summary>
    ///     The row of the header that lays out the tab toggles, spanning the header's width, or null when the tabs aren't
    ///     installed; the status bar sits in it beside them.
    /// </summary>
    internal static RectTransform? ToggleRow => IsInstalled ? (RectTransform)_toggles!.Toggle(MenuTab.Map)!.transform.parent : null;

    /// <summary>The cogwheel on the Unit Bay tab's toggle, or null when the tabs aren't installed or the toggle shows none.</summary>
    internal static Sprite? BayIcon => !IsInstalled || _toggles!.Toggle(MenuTab.Bay) is not { } toggle
        ? null
        : toggle.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.gameObject != toggle.gameObject && i.sprite != null)?.sprite;

    /// <summary>The rects of the tab toggles, or none when the tabs aren't installed.</summary>
    internal static IEnumerable<RectTransform> ToggleRects =>
        IsInstalled ? _toggles!.Tabs.Select(tab => (RectTransform)_toggles.Toggle(tab)!.transform) : [];

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        DebugState.Register("menu-tabs", Describe);
        if (!Features.IsEnabled(typeof(MenuTabs)) || !Features.IsEnabled(typeof(VanillaProgressionUi)))
        {
            _status = "disabled";
            logger.Warn($"Feature '{FeatureName}' is unavailable; the Tech Tree and Engineering tabs stay hidden");
            return;
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    /// <summary>The merc title of <paramref name="tab" />.</summary>
    public static string Title(MenuTab tab) => Labels[tab].Title;

    /// <summary>
    ///     Shows <paramref name="tab" />, first selecting its page's sub-page <paramref name="subPage" /> when given, and
    ///     rebuilds its page.
    /// </summary>
    /// <exception cref="InvalidOperationException">The tabs aren't installed, or there is no such sub-page.</exception>
    public static void Select(MenuTab tab, string? subPage = null)
    {
        if (!IsInstalled)
            throw new InvalidOperationException($"The merc menu tabs are not installed ({_status}).");

        if (subPage != null)
        {
            var page = TabPages.Of(tab) ?? throw new InvalidOperationException($"The {Title(tab)} tab has no sub-pages.");
            if (!page.SelectSubPage(subPage))
                throw new InvalidOperationException(
                    $"The {Title(tab)} tab has no sub-page '{subPage}'; sub-pages: {(page.SubPages.Count == 0 ? "none" : string.Join(", ", page.SubPages))}.");
            if (Roots.TryGetValue(tab, out var root) && root != null)
                root.ScrollToTop();
        }

        _toggles!.Toggle(tab)!.isOn = true;
        Refresh();
    }

    /// <summary>Rebuilds the page of the tab shown, if it has one; for changes made outside the page.</summary>
    public static void Refresh()
    {
        if (Shown is { } tab && Roots.TryGetValue(tab, out var root) && root != null)
            root.Rebuild();
    }

    /// <summary>Shows the widget kit's sample page in the tab shown until that tab is shown again.</summary>
    /// <exception cref="InvalidOperationException">The tab shown has no mod root.</exception>
    internal static void ShowSample()
    {
        if (Shown is not { } tab || !Roots.TryGetValue(tab, out var root) || root == null)
            throw new InvalidOperationException($"Show the {Title(MenuTab.Hub)} or {Title(MenuTab.Bay)} tab first.");
        root.ShowSample(KitSample.Build);
    }

    private static string Describe()
    {
        var pages = string.Join(", ", RootedTabs.Select(t => $"{t}: {TabPages.Of(t)?.GetType().Name ?? "none"}"));
        return IsInstalled ? $"installed, shown {Shown}{(Blocked ? ", blocked" : "")}; pages {pages}" : $"{_status}; pages {pages}";
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        // The templates outlast the menu, for the widgets of later scenes and visits; installing makes them again when they no longer fit.
        _toggles = null;
        Roots.Clear();
        _status = "not installed";
        _blocked = false;
        if (scene.name != SessionFlow.HubScene || !OutfitSession.IsActive)
            return;

        try
        {
            Install(scene);
        }
        catch (Exception e)
        {
            _status = "failed";
            _logger.Error("Failed to install the merc menu tabs", e);
            _toggles = null;
            Roots.Clear();
            NativeTemplates.Clear();
        }
    }

    private static void Install(Scene scene)
    {
        var transforms = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToList();
        var toggles = TabToggles.Find(transforms);
        var missing = NativeTemplates.Resolve(transforms).Select(name => $"template {name}")
            .Concat(Labels.Keys.Where(tab => toggles.Panel(tab) == null).Select(tab => $"tab {tab}"))
            .ToList();
        if (missing.Count > 0)
        {
            _status = $"disabled for this visit, missing {string.Join(", ", missing)}";
            _logger.Warn($"The merc menu tabs are disabled for this visit to the main game menu; missing {string.Join(", ", missing)}");
            return;
        }

        var roots = new Dictionary<MenuTab, TabRoot>();
        try
        {
            foreach (var tab in Labels.Keys)
                Relabel(toggles.Toggle(tab)!, Labels[tab].Title, Labels[tab].Subtitle);
            foreach (var tab in RootedTabs)
                roots[tab] = TabRoot.Create(tab, toggles.Panel(tab)!.transform, _logger);
        }
        catch
        {
            // The toggles stay hidden; nothing of the mod stays in their panels.
            foreach (var panel in RootedTabs.Select(toggles.Panel))
                foreach (var child in panel!.transform.Cast<Transform>().Where(c => c.name.StartsWith(ModPrefix, StringComparison.Ordinal)).ToList())
                    Object.Destroy(child.gameObject);
            throw;
        }

        foreach (var tab in RootedTabs)
        {
            Roots[tab] = roots[tab];
            toggles.Toggle(tab)!.gameObject.SetActive(true);
        }

        toggles.Container()!.gameObject.AddComponent<TabFocus>();
        _toggles = toggles;
        _status = "installed";
        _logger.Info("Installed the merc menu tabs");
        RaiseInstalled();
    }

    // Each subscriber runs on its own, so one that throws can't keep the others from running.
    private static void RaiseInstalled()
    {
        foreach (var subscriber in Installed?.GetInvocationList() ?? [])
        {
            try
            {
                ((Action)subscriber)();
            }
            catch (Exception e)
            {
                _logger.Error($"A subscriber of the menu tabs' Installed event failed ({subscriber.Method.DeclaringType?.FullName})", e);
            }
        }
    }

    // The toggle's largest text is its title, the next its subtitle.
    private static void Relabel(Component toggle, string title, string subtitle)
    {
        var texts = toggle.GetComponentsInChildren<TMP_Text>(true).OrderByDescending(t => t.fontSize).ToList();
        foreach (var (text, label) in texts.Zip(new[] { title, subtitle }, (text, label) => (text, label)))
        {
            NativeWidgets.Relabel(text, label);
            text.gameObject.SetActive(true);
        }

        if (texts.Count > 1)
            FitSubtitle(toggle.transform, texts[0], texts[1]);
    }

    // Shrinks the subtitle, which ends at the toggle's right edge, until it clears the title, which starts at the left;
    // the Engineering toggle is narrower than the others.
    private static void FitSubtitle(Transform toggle, TMP_Text title, TMP_Text subtitle)
    {
        const float gap = 8f;
        const float minSize = 11f;
        var titleRect = title.rectTransform;
        var subtitleRect = subtitle.rectTransform;
        var titleEnd = toggle.InverseTransformPoint(titleRect.TransformPoint(new Vector3(titleRect.rect.xMin + title.preferredWidth, 0f))).x;
        while (subtitle.fontSize > minSize &&
               toggle.InverseTransformPoint(subtitleRect.TransformPoint(new Vector3(subtitleRect.rect.xMax - subtitle.preferredWidth, 0f))).x - titleEnd < gap)
            subtitle.fontSize -= 1f;
    }
}
