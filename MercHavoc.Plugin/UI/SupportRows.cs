using System;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Contracts;
using UI.Hud;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     Puts the support rows of the game's mission HUD (<see cref="HudSupportListHandler" />) at the bottom right in a
///     contract's mission, on top of the column of the key hints and the weapon rows
///     (<see cref="HudWeaponGroupsManager" />). The column's own layout stacks them and grows upwards, and the list is as
///     high as the rows it shows. Each row is mirrored: its key is at the left, and its bar ends at the right edge of the
///     weapon rows. Its number, which the key repeats, is hidden.
/// </summary>
[RequiresMember(typeof(HudSupportRowHandler), nameof(HudSupportRowHandler._indexImage))]
[RequiresMember(typeof(HudSupportRowHandler), nameof(HudSupportRowHandler._slider))]
internal static class SupportRows
{
    // In units of the HUD: the width the game gives the rows, and the space between them and the key hints.
    private const float Width = 290f;
    private const int Gap = 8;

    private static ILogger _logger = null!;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(SupportRows)))
        {
            logger.Warn("The HUD's support rows stay at the bottom left: the game lacks members they need");
            return;
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || !ContractRun.IsLoading(scene))
            return;
        try
        {
            if (!Place())
                _logger.Warn($"The HUD of {scene.name} has no support rows or no weapon rows; the support rows aren't moved");
        }
        catch (Exception e)
        {
            _logger.Error("Could not move the HUD's support rows", e);
        }
    }

    // Moves the rows; false when the HUD lacks them or the column.
    private static bool Place()
    {
        var list = Object.FindAnyObjectByType<HudSupportListHandler>(FindObjectsInactive.Include);
        var weapons = Object.FindAnyObjectByType<HudWeaponGroupsManager>(FindObjectsInactive.Include);
        if (list == null || weapons == null)
            return false;
        var rows = list.GetComponentInChildren<VerticalLayoutGroup>(true);
        var column = weapons.GetComponentInChildren<VerticalLayoutGroup>(true);
        if (rows == null || column == null)
            return false;

        foreach (var row in rows.GetComponentsInChildren<HudSupportRowHandler>(true))
            Mirror(row);

        var rect = (RectTransform)rows.transform;
        rect.SetParent(column.transform, false);
        rect.SetAsFirstSibling();
        // The column places the list before the list fits its height to the rows; with this pivot its bottom stays in place.
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(Width, 0f);
        rows.padding.bottom = Gap;
        rows.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return true;
    }

    private static void Mirror(HudSupportRowHandler row)
    {
        row._indexImage.gameObject.SetActive(false);
        var bar = (RectTransform)row._slider.transform.parent;
        var inset = bar.offsetMin.x;
        Mirror(bar, inset);
        Mirror((RectTransform)row.GetComponentInChildren<UIInputObjectToggler>(true).transform, inset);
    }

    // Mirrors the rect within its parent, moved right by shift.
    private static void Mirror(RectTransform rect, float shift)
    {
        Vector2 anchorMin = rect.anchorMin, anchorMax = rect.anchorMax, offsetMin = rect.offsetMin, offsetMax = rect.offsetMax;
        rect.anchorMin = new Vector2(1f - anchorMax.x, anchorMin.y);
        rect.anchorMax = new Vector2(1f - anchorMin.x, anchorMax.y);
        rect.offsetMin = new Vector2(shift - offsetMax.x, offsetMin.y);
        rect.offsetMax = new Vector2(shift - offsetMin.x, offsetMax.y);
    }
}
