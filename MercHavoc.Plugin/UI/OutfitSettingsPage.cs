using System;
using System.Linq;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The Outfit page of the main game menu's options panel (escape menu, Options): a tab before Credits, a copy of the
///     panel's page toggles in their toggle group, and a page beside the game's listing the outfit's settings
///     (<see cref="OutfitSettingRows" />). The tab shows while an outfit is played that hasn't ended; missions keep the
///     game's panel as it is. A change is saved at once, raises <see cref="ActiveOutfit.SettingChanged" /> and rebuilds the
///     menu tab's page under the escape menu (<see cref="MenuTabs.Refresh" />), so the market's restock day shows at once.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(SettingsPanel), nameof(SettingsPanel._resolutionDropdown))]
[RequiresMember(typeof(SettingsPanel), nameof(SettingsPanel._volumeSliderMaster))]
[RequiresMember(typeof(ButtonDataSetter), nameof(ButtonDataSetter._toggleInteractable))]
internal sealed class OutfitSettingsPage : MonoBehaviour
{
    /// <summary>The self-check feature of the page.</summary>
    public const string FeatureName = "Outfit settings page";

    private const string TogglesName = "ToggleButtons";
    private const string TemplateTabName = "CreditsToggle";
    private const string FirstPageName = "AllSettings";
    private const string TabName = "MercHavoc.OutfitToggle";
    private const string PageName = "MercHavoc.OutfitSettings";
    private const string Label = "Outfit";
    private const float Padding = 24f;
    private const float Spacing = 8f;

    private static ILogger _logger = null!;

    private Toggle _tab = null!;
    private RectTransform _page = null!;
    private OptionsParts? _parts;

    /// <summary>Adds the page to the options panels of the main game menu from now on, unless the self-check disabled it.</summary>
    public static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(OutfitSettingsPage)))
        {
            logger.Warn($"Feature '{FeatureName}' is unavailable; the outfit's settings aren't in the options");
            return;
        }

        SceneManager.sceneLoaded += (scene, _) =>
        {
            if (scene.name == SessionFlow.HubScene)
                AddPages(scene);
        };
    }

    private static void AddPages(Scene scene)
    {
        foreach (var panel in FindObjectsByType<SettingsPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(panel => panel.gameObject.scene == scene))
        {
            try
            {
                Add(panel);
            }
            catch (Exception e)
            {
                _logger.Error($"Could not add the outfit's settings to the options panel {panel.name}", e);
            }
        }
    }

    private static void Add(SettingsPanel panel)
    {
        var toggles = Named(panel, TogglesName);
        var template = toggles == null ? null : toggles.Find(TemplateTabName);
        var group = template == null ? null : template.GetComponent<Toggle>().group;
        var first = Named(panel, FirstPageName);
        if (template == null || group == null || first == null)
        {
            _logger.Warn($"The options panel {panel.name} has no page toggles or pages to copy; the outfit's settings aren't listed");
            return;
        }

        if (toggles!.Find(TabName) != null)
            return;

        Fit(toggles);
        var tab = NativeClone.Instantiate(template.gameObject, toggles, TabName).GetComponent<Toggle>();
        tab.transform.SetSiblingIndex(template.GetSiblingIndex());
        tab.GetComponentInChildren<TMP_Text>(true).text = Label;
        tab.SetIsOnWithoutNotify(false);
        tab.group = group;

        var page = new GameObject(PageName, typeof(RectTransform)).GetComponent<RectTransform>();
        page.SetParent(first.parent, false);
        page.anchorMin = first.anchorMin;
        page.anchorMax = first.anchorMax;
        page.pivot = first.pivot;
        page.offsetMin = first.offsetMin;
        page.offsetMax = first.offsetMax;
        page.gameObject.SetActive(false);

        var host = panel.gameObject.AddComponent<OutfitSettingsPage>();
        host._tab = tab;
        host._page = page;
        tab.onValueChanged.AddListener(host.Select);
        host.ShowTab();
    }

    // Lets the bar share its width among its tabs in proportion to their widths, so one more fits.
    private static void Fit(Transform toggles)
    {
        var row = toggles.GetComponent<HorizontalLayoutGroup>();
        if (row == null)
            return;
        row.childControlWidth = true;
        row.childForceExpandWidth = false;
        foreach (RectTransform tab in toggles)
        {
            var layout = OptionsParts.Layout(tab);
            layout.flexibleWidth = tab.rect.width;
            layout.minWidth = layout.preferredWidth = 0f;
        }
    }

    private static RectTransform? Named(Component root, string name) =>
        root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(part => part.name == name);

    private static bool Shown => ActiveOutfit.Company is { End: null };

    private void OnEnable()
    {
        if (_tab == null)
            return;
        ShowTab();
        if (_tab.isOn)
            Build();
    }

    private void OnDestroy() => _parts?.Dispose();

    // Shows the tab while an outfit is played; without one, the panel's first page takes the place of the outfit's.
    private void ShowTab()
    {
        _tab.gameObject.SetActive(Shown);
        if (Shown || !_tab.isOn)
            return;
        var first = _tab.transform.parent.GetComponentsInChildren<Toggle>().FirstOrDefault(toggle => toggle != _tab);
        if (first != null)
            first.isOn = true;
    }

    private void Select(bool on)
    {
        _page.gameObject.SetActive(on);
        if (on)
            Build();
    }

    private void Build()
    {
        try
        {
            for (var i = _page.childCount - 1; i >= 0; i--)
                DestroyImmediate(_page.GetChild(i).gameObject);
            if (ActiveOutfit.Company is not { End: null } company)
                return;

            _parts ??= new OptionsParts(GetComponentInParent<Canvas>(true).rootCanvas);
            var area = OptionsParts.Column(_page, 0f);
            area.offsetMin = new Vector2(Padding, Padding);
            area.offsetMax = new Vector2(-Padding, -Padding);
            var list = _parts.ScrollList(area, Spacing);
            TMP_Text? problem = null;
            _ = new OutfitSettingRows(_parts, list, OutfitSettingsContent.Catalog, company.Settings, () =>
            {
                var message = MenuAction.Run(ActiveOutfit.SettingsChanged, _logger);
                MenuTabs.Refresh();
                if (problem != null)
                    problem.gameObject.SetActive(message != null);
                if (message != null && problem != null)
                    problem.text = message;
            });
            problem = _parts.Text(list, "", color: OptionsParts.ProblemColor);
            problem.gameObject.SetActive(false);
            OptionsParts.Navigable(_page);
        }
        catch (Exception e)
        {
            _logger.Error("Could not show the outfit's settings", e);
        }
    }
}
