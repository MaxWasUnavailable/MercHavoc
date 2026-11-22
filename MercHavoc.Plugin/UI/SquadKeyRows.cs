using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Patches;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.UI.Native;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Samples.RebindUI;
using UnityEngine.Localization.Components;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The squad order rows of the game's key rebinding page (Options, Key bindings): a "Squad Orders" sub-header and a row
///     per squad action (<see cref="SquadKeys" />) under the game's rows, copied from its last row with the game's
///     <see cref="RebindActionUI" />, so they rebind, reset and report duplicates as the game's rows do
///     (<see cref="Patches.RebindActionUIPatch" /> keeps their overrides out of the game's saved bindings). The game's rows
///     already fill the page, so the page becomes a scroll view with a copy of the Credits page's scrollbar. Every page in
///     a scene is extended as the scene loads.
/// </summary>
[Feature(FeatureName)]
internal static class SquadKeyRows
{
    /// <summary>The self-check feature of the squad rows and the patches that keep their bindings apart.</summary>
    public const string FeatureName = "Squad key rebinding";

    private const string PageName = "KeybindSettings";
    private const string CreditsPageName = "Credits";
    private const string HeaderName = "SubHeader_MercHavocSquad";

    private static readonly HashSet<InputActionMap> GameMaps = [];
    private static ILogger _logger = null!;

    /// <summary>The game's actions shown in the rebinding pages extended so far, of action assets still loaded.</summary>
    public static IEnumerable<InputAction> GameActions => GameMaps.Where(map => map.asset != null).SelectMany(map => map.actions);

    /// <summary>
    ///     Adds the rows to every rebinding page from now on, if the squad keys exist and <paramref name="harmony" /> holds
    ///     the save and load prefixes that keep the rows out of the game's saved bindings.
    /// </summary>
    public static void Initialize(ILogger logger, Harmony harmony)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(SquadKeyRows)) || SquadKeys.Asset == null)
            return;
        if (!RebindActionUIPatch.IsApplied(harmony))
        {
            logger.Error("The squad keys aren't listed in the key rebinding page: its save and load patches aren't applied, so a squad row would overwrite the game's saved bindings");
            return;
        }

        SceneManager.sceneLoaded += (scene, _) => ExtendPages(scene);
    }

    private static void ExtendPages(Scene scene)
    {
        try
        {
            var stacks = Object.FindObjectsByType<RebindActionUI>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(row => row.gameObject.scene == scene && !SquadKeys.Owns(row.actionReference == null ? null : row.actionReference.action))
                .Select(row => row.transform.parent)
                .Where(stack => stack != null && stack.parent != null && stack.parent.name == PageName)
                .Distinct();
            foreach (var stack in stacks)
                Extend(stack);
        }
        catch (Exception e)
        {
            _logger.Error($"Could not add the squad keys to the key rebinding page of {scene.name}", e);
        }
    }

    private static void Extend(Transform stack)
    {
        if (stack.Find(HeaderName) != null)
            return;

        var gameRows = stack.GetComponentsInChildren<RebindActionUI>(true).Where(row => row.actionReference != null).ToList();
        GameMaps.RemoveWhere(map => map.asset == null);
        foreach (var row in gameRows.Where(row => row.actionReference.action != null))
            GameMaps.Add(row.actionReference.action.actionMap);
        var template = gameRows.LastOrDefault();
        var header = stack.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("SubHeader", StringComparison.Ordinal));
        var spacer = stack.Cast<Transform>().LastOrDefault(t => t.name.StartsWith("SettingSpacerItem", StringComparison.Ordinal));
        if (template == null || header == null)
        {
            _logger.Warn($"The key rebinding page {stack.parent.name} has no row or sub-header to copy; the squad keys aren't listed");
            return;
        }

        if (spacer != null)
            NativeClone.Place(NativeClone.Stage(spacer.gameObject, "SettingSpacerItem_MercHavocSquad"), stack);
        var title = NativeClone.Stage(header.gameObject, HeaderName);
        SetLabel(title, "Squad Orders");
        NativeClone.Place(title, stack);

        foreach (var (action, label) in SquadKeys.Rows)
            AddRow(stack, template, action, label);

        Scrollable(stack.parent, stack);
        _logger.Info($"Added the squad keys to the key rebinding page in {stack.gameObject.scene.name}");
    }

    // A copy of a game row bound to a squad action; its buttons keep their calls to its own RebindActionUI.
    private static void AddRow(Transform stack, RebindActionUI template, InputAction action, string label)
    {
        var copy = NativeClone.Stage(template.gameObject, $"SettingItem KeyRebind_MercHavoc{action.name.Replace(" ", "")}");
        SetLabel(copy, label);
        var row = copy.GetComponent<RebindActionUI>();
        var reference = InputActionReference.Create(action);
        reference.hideFlags = HideFlags.HideAndDontSave;
        row.actionReference = reference;
        row.bindingId = action.bindings[0].id.ToString();
        NativeClone.Place(copy, stack);
    }

    // The first text of a copied part, set to a fixed label instead of its localised one.
    private static void SetLabel(GameObject part, string label)
    {
        foreach (var localized in part.GetComponentsInChildren<LocalizeStringEvent>(true))
            Object.DestroyImmediate(localized);
        var text = part.GetComponentInChildren<TextMeshProUGUI>(true);
        if (text != null)
            text.text = label;
    }

    // Turns the page into a vertical scroll view over its stack, with a copy of the Credits page's scrollbar.
    private static void Scrollable(Transform page, Transform stack)
    {
        var content = (RectTransform)stack;
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.anchoredPosition = Vector2.zero;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        page.gameObject.AddComponent<RectMask2D>();
        var scroll = page.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = (RectTransform)page;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        var credits = page.parent.Find(CreditsPageName);
        var template = credits == null ? null : credits.GetComponentInChildren<ScrollRect>(true);
        if (template == null || template.verticalScrollbar == null)
            return;
        scroll.scrollSensitivity = template.scrollSensitivity;
        var scrollbar = NativeClone.Instantiate(template.verticalScrollbar.gameObject, page, "Scrollbar Vertical");
        scroll.verticalScrollbar = scrollbar.GetComponent<Scrollbar>();
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }
}
