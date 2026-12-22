using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Reputations;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Maps;
using MercHavoc.Plugin.UI.Native.Hub;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     A contract in the strategic map's mission information panel (<see cref="MissionInformationPanel" />), the way
///     the game shows a hovered mission: the panel opens on the contract's template mission (map preview, turned for a
///     turned map), its title becomes the contract's name, its description the contract's briefing and its list
///     (<see cref="MissionInformationListHandler" />) the contract's terms, in the list's own rows, its window raised
///     level with the map preview to make room and scaled down when it is still too long. The map's crosshair (<see cref="SelectedLocationLineRenderers" />)
///     moves to the mission's map.
/// </summary>
[Feature(ContractBoardMap.FeatureName)]
[RequiresMember(typeof(MissionInformationPanel), nameof(MissionInformationPanel.SetMissionData))]
[RequiresMember(typeof(MissionInformationPanel), nameof(MissionInformationPanel.EnablePanel))]
[RequiresMember(typeof(MissionInformationPanel), nameof(MissionInformationPanel._listHandler))]
[RequiresMember(typeof(MissionInformationPanel), nameof(MissionInformationPanel._content))]
[RequiresMember(typeof(MissionInformationPanel), nameof(MissionInformationPanel._missionPreviewImage))]
[RequiresMember(typeof(MissionInformationPanel), nameof(MissionInformationPanel._resizeTransform))]
[RequiresMember(typeof(MissionInformationPanel), nameof(MissionInformationPanel._gridRenderer))]
[RequiresMember(typeof(MissionInformationPanel), nameof(MissionInformationPanel._missionNameText))]
[RequiresMember(typeof(MissionInformationPanel), nameof(MissionInformationPanel._missionNameLocalizeEvent))]
[RequiresMember(typeof(MissionInformationPanel), nameof(MissionInformationPanel._missionDescriptionText))]
[RequiresMember(typeof(MissionInformationPanel), nameof(MissionInformationPanel._missionDescriptionLocalizeEvent))]
[RequiresMember(typeof(MissionInformationListHandler), nameof(MissionInformationListHandler._headerObject))]
[RequiresMember(typeof(MissionInformationListHandler), nameof(MissionInformationListHandler._spacerObject))]
[RequiresMember(typeof(MissionInformationListHandler), nameof(MissionInformationListHandler._genericPropertyType))]
[RequiresMember(typeof(MissionInformationListHandler), nameof(MissionInformationListHandler._genericHeaderType))]
[RequiresMember(typeof(MissionInformationListHandler), nameof(MissionInformationListHandler._missionIntelHeaderType))]
[RequiresMember(typeof(MissionInformationListHandler), nameof(MissionInformationListHandler._missionDifficultyType))]
[RequiresMember(typeof(MissionInformationListHandler), nameof(MissionInformationListHandler._missionLocationType))]
[RequiresMember(typeof(MissionInformationListHandler), nameof(MissionInformationListHandler._missionObjectivesHeaderType))]
[RequiresMember(typeof(SelectedLocationLineRenderers), nameof(SelectedLocationLineRenderers.UpdateLineLocation))]
// The handler members PropertyRowFit uses.
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._nameText))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._valueText))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._rectTransform))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._startHeight))]
internal static class ContractDetails
{
    // The scale of the panel's map preview (MissionInformationPanel.UpdatePanelInfo).
    private const float PreviewScale = 1 / 1.25f;

    // Copies of the game's row types without their localised names, so a row shows the name it is given.
    private static readonly Dictionary<ItemPropertyTypeData, ItemPropertyTypeData> Looks = new();
    private static readonly TurnedImage Preview = new();
    private static readonly Vector3[] Corners = new Vector3[4];
    private static ItemPropertyTypeData? _plain;

    /// <summary>Shows <paramref name="contract" />, with what the outfit's <paramref name="reputation" /> has to do with it.</summary>
    public static void Show(MissionInformationPanel panel, Contract contract, Reputation reputation)
    {
        var mission = MissionTemplates.Find(contract.Mission);
        if (mission == null)
        {
            Hide(panel);
            return;
        }

        panel.SetMissionData(mission, true);
        var preview = panel._missionPreviewImage;
        if (MapLayouts.Find(contract.Layout) is { } layout)
            MapLayouts.Show(layout, preview, panel._resizeTransform, panel._gridRenderer, PreviewScale);
        if (TurnedMap.Applies(contract) && preview != null && preview.sprite != null)
            preview.sprite = Preview.Of(preview.sprite);
        // Switched off so the mission's localised name and story don't come back over the contract's.
        if (panel._missionNameLocalizeEvent != null)
            panel._missionNameLocalizeEvent.enabled = false;
        if (panel._missionNameText != null)
            panel._missionNameText.text = contract.Name;
        if (panel._missionDescriptionLocalizeEvent != null)
            panel._missionDescriptionLocalizeEvent.enabled = false;
        if (panel._missionDescriptionText != null)
            panel._missionDescriptionText.text = contract.Briefing ?? "";
        if (panel._listHandler != null)
        {
            Fill(panel._listHandler, contract, reputation);
            PlaceWindow(panel, panel._listHandler.transform);
        }

        var crosshair = ContractBoardMap.Crosshair;
        if (crosshair != null && mission.MapData != null)
            crosshair.UpdateLineLocation(mission.MapData.MapLocation.x, mission.MapData.MapLocation.y);
    }

    /// <summary>Closes the panel.</summary>
    public static void Hide(MissionInformationPanel panel) => panel.EnablePanel(false);

    // The panel's list window starts level with the panel's other windows (the map preview), which leaves room below it
    // for the contract's longer list, and shrinks when the list still doesn't fit.
    private static void PlaceWindow(MissionInformationPanel panel, Transform list)
    {
        if (panel._content == null)
            return;

        var content = panel._content.transform;
        Transform? window = null;
        for (var t = list; t != null && t != content; t = t.parent)
            if (t.parent == content)
                window = t;
        if (window == null)
            return;

        Scale((RectTransform)window, 1f);
        var others = content.Cast<Transform>().Where(c => c != window && c.gameObject.activeSelf).Select(c => Top((RectTransform)c)).ToList();
        if (others.Count > 0)
        {
            var raise = others.Max() - Top((RectTransform)window);
            if (raise > 0f)
                window.position += Vector3.up * raise;
        }

        Shrink((RectTransform)window, (RectTransform)content, (RectTransform)list.parent);
    }

    // Scales the window down until its body ends as far above the panel's bottom as the window starts below its top.
    private static void Shrink(RectTransform window, RectTransform panel, RectTransform body)
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(body);
        var top = Top(window);
        var room = top - Bottom(panel) - (Top(panel) - top);
        var height = top - Bottom(body);
        if (room > 0f && height > room)
            Scale(window, room / height);
    }

    // Keeps the window's top right corner, where it meets the list of contracts, in place.
    private static void Scale(RectTransform window, float scale)
    {
        window.GetWorldCorners(Corners);
        var corner = Corners[2];
        window.localScale = new Vector3(scale, scale, 1f);
        window.GetWorldCorners(Corners);
        window.position += corner - Corners[2];
    }

    private static float Top(RectTransform rect)
    {
        rect.GetWorldCorners(Corners);
        return Corners[1].y;
    }

    private static float Bottom(RectTransform rect)
    {
        rect.GetWorldCorners(Corners);
        return Corners[0].y;
    }

    private static void Fill(MissionInformationListHandler list, Contract contract, Reputation reputation)
    {
        Clear(list);
        foreach (var section in ContractSheet.Of(contract, MissionTemplates.ObjectiveLines(contract), reputation))
        {
            Header(list, section.Title, section.Kind switch
            {
                SheetSectionKind.Contract => list._missionIntelHeaderType,
                SheetSectionKind.Objectives => list._missionObjectivesHeaderType,
                _ => list._genericHeaderType
            });
            foreach (var row in section.Rows)
                Row(list, row.Name, HubRows.Toned(row.Value, row.Tone), row.Kind switch
                {
                    SheetRowKind.Location => list._missionLocationType,
                    SheetRowKind.Difficulty => list._missionDifficultyType,
                    _ => null
                });
            Spacer(list);
        }
    }

    // Hidden at once, destroyed by the list at the end of the frame.
    private static void Clear(MissionInformationListHandler list)
    {
        foreach (Transform child in list.ContentList)
            if (list.ExclusionList == null || !list.ExclusionList.Contains(child.gameObject))
                child.gameObject.SetActive(false);
        list.KillChildren();
    }

    private static void Header(MissionInformationListHandler list, string title, ItemPropertyTypeData? look)
    {
        if (list._headerObject == null)
            return;
        var item = list.LoadItem(list._headerObject);
        var card = item.GetComponentInChildren<ItemPropertyCardHandler>();
        if (card == null)
            return;
        card.SetItemProperty(title, "", Look(look));
        PropertyRowFit.Attach((RectTransform)item.transform, card);
    }

    private static void Row(MissionInformationListHandler list, string name, string value, ItemPropertyTypeData? look = null)
    {
        var item = list.LoadListItem();
        var card = item.GetComponentInChildren<ItemPropertyCardHandler>();
        if (card == null)
            return;
        card.SetItemProperty(name, value, Look(look ?? list._genericPropertyType));
        PropertyRowFit.Attach((RectTransform)item.transform, card);
    }

    private static void Spacer(MissionInformationListHandler list)
    {
        if (list._spacerObject != null)
            list.LoadItem(list._spacerObject);
    }

    private static ItemPropertyTypeData Look(ItemPropertyTypeData? source)
    {
        if (source == null)
            return _plain != null ? _plain : _plain = Copy(null);
        if (!Looks.TryGetValue(source, out var look) || look == null)
            Looks[source] = look = Copy(source);
        return look;
    }

    private static ItemPropertyTypeData Copy(ItemPropertyTypeData? source)
    {
        var look = ScriptableObject.CreateInstance<ItemPropertyTypeData>();
        look.hideFlags = HideFlags.HideAndDontSave;
        look.name = $"MercHavoc.{(source == null ? "Plain" : source.name)}";
        look.PropertyType = source == null ? ItemPropertyTypeData.Type.Property : source.PropertyType;
        look.TypeColor = source == null ? Color.black : source.TypeColor;
        look.TypeIcon = source == null ? null : source.TypeIcon;
        look.TypeName = "";
        look.DefaultValue = "";
        look.LocalizedTypeNameString = new LocalizedString();
        look.LocalizedDefaultValueString = new LocalizedString();
        return look;
    }
}
