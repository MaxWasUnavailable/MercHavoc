using System.Globalization;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI.Native.UnitBay;
using MercHavoc.Plugin.Units;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Deployment;

/// <summary>
///     The card hovering a squad selection card shows: the unit's label, why it can't deploy, its warning (a destroyed
///     weapon section, low condition), its chassis, condition, state and threat, its health, armor, shield and top speed
///     as fitted (<see cref="UnitStats" />), its loadout and its traits, in the Unit Bay detail's rows. It floats beside
///     the hovered card inside the screen, in the Engineering tab's window, and takes no pointer input, so it never blocks
///     a click or a drag.
/// </summary>
internal static class UnitCard
{
    private const float Width = 460f;
    private const float Gap = 12f;
    private const int Padding = 12;
    private static readonly Vector3[] Corners = new Vector3[4];

    /// <summary>Builds the card of <paramref name="entry" /> under <paramref name="screen" />, beside <paramref name="anchor" />.</summary>
    public static RectTransform Show(RectTransform screen, RectTransform anchor, Company company, RosterEntry entry, GameItems items)
    {
        var card = (RectTransform)new GameObject("MercHavoc.UnitCard", typeof(RectTransform)).transform;
        card.SetParent(screen, false);
        card.SetAsLastSibling();
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.pivot = new Vector2(0f, 1f);
        card.sizeDelta = new Vector2(Width, 0f);
        var group = card.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.ignoreParentGroups = true;

        var backdrop = NativeWidgets.Backdrop(card);
        NativeWidgets.Layout(backdrop).ignoreLayout = true;
        var column = card.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(Padding, Padding, Padding, Padding);
        column.spacing = 4f;
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Fill(card, company, entry, items);
        foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
        LayoutRebuilder.ForceRebuildLayoutImmediate(card);
        Place(card, screen, anchor);
        return card;
    }

    private static void Fill(Transform card, Company company, RosterEntry entry, GameItems items)
    {
        var unit = entry.Unit;
        NativeWidgets.Header(card, NativeWidgets.UnitLabel(unit));
        if (entry.Refusal != DeployRefusal.None)
            NativeWidgets.Label(card, $"Can't deploy. {SquadSelection.Reason(company, unit)}.", NativeWidgets.RefusalColor);
        if (UnitDetail.Warning(unit) is { } warning)
            NativeWidgets.Label(card, warning, NativeWidgets.RefusalColor);

        NativeWidgets.PropertyRow(card, "Chassis", items.Name(unit.Chassis));
        UnitDetail.Row(card, "Condition", $"{unit.ConditionPercent}%", unit.HasLowCondition);
        UnitDetail.Row(card, "State", MercText.State(company.StateOf(unit)), entry.Refusal != DeployRefusal.None);
        if (entry.Threat is { } threat)
            NativeWidgets.PropertyRow(card, "Threat", $"{threat} ({MercText.Scrip(entry.Value!.Value)})");

        if (UnitStats.Of(unit, items) is { } stats)
        {
            NativeWidgets.SubHeader(card, "Stats");
            NativeWidgets.PropertyRow(card, "Health", stats.Health.ToString(CultureInfo.InvariantCulture));
            if (stats.Armor > 0f)
                NativeWidgets.PropertyRow(card, "Armor", stats.Armor.ToString("0.#", CultureInfo.InvariantCulture));
            if (stats.Shield > 0f)
                NativeWidgets.PropertyRow(card, "Shield", stats.Shield.ToString("0.#", CultureInfo.InvariantCulture));
            NativeWidgets.PropertyRow(card, "Top speed", $"{stats.Speed.ToString("0.0", CultureInfo.InvariantCulture)} km/h");
        }

        UnitDetail.Loadout(card, unit.Loadout, items);
        UnitDetail.Traits(card, unit.Changes.Traits);
    }

    /// <summary>
    ///     Places <paramref name="card" /> right of <paramref name="anchor" /> if it fits, else left of it, its top level
    ///     with the anchor's top, kept inside <paramref name="screen" />. Called again while it shows, as its rows grow
    ///     to fit wrapped text after the first layout.
    /// </summary>
    public static void Place(RectTransform card, RectTransform screen, RectTransform anchor)
    {
        anchor.GetWorldCorners(Corners);
        var bottomLeft = (Vector2)screen.InverseTransformPoint(Corners[0]);
        var topRight = (Vector2)screen.InverseTransformPoint(Corners[2]);
        var bounds = screen.rect;
        var size = card.rect.size;

        var x = topRight.x + Gap + size.x <= bounds.xMax ? topRight.x + Gap : bottomLeft.x - Gap - size.x;
        x = Mathf.Clamp(x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - size.x));
        var y = Mathf.Clamp(topRight.y, Mathf.Min(bounds.yMax, bounds.yMin + size.y), bounds.yMax);
        card.anchoredPosition = new Vector2(x, y);
    }
}
