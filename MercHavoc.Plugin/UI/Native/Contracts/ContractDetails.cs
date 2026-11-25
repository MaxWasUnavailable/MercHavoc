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

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     A contract in the strategic map's mission information panel (<see cref="MissionInformationPanel" />), the way
///     the game shows a hovered mission: the panel opens on the contract's template mission (map preview, turned for a
///     turned map), its title becomes the contract's name, its description the contract's briefing and its list
///     (<see cref="MissionInformationListHandler" />) the contract's terms, in the list's own rows, its window raised
///     level with the map preview to make room. The map's crosshair (<see cref="SelectedLocationLineRenderers" />)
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
            RaiseWindow(panel, panel._listHandler.transform);
        }

        var crosshair = ContractBoardMap.Crosshair;
        if (crosshair != null && mission.MapData != null)
            crosshair.UpdateLineLocation(mission.MapData.MapLocation.x, mission.MapData.MapLocation.y);
    }

    /// <summary>Closes the panel.</summary>
    public static void Hide(MissionInformationPanel panel) => panel.EnablePanel(false);

    // The panel's list window starts level with the panel's other windows (the map preview), which leaves room below it
    // for the contract's longer list.
    private static void RaiseWindow(MissionInformationPanel panel, Transform list)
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

        var others = content.Cast<Transform>().Where(c => c != window && c.gameObject.activeSelf).Select(c => Top((RectTransform)c)).ToList();
        if (others.Count == 0)
            return;
        var raise = others.Max() - Top((RectTransform)window);
        if (raise > 0f)
            window.position += Vector3.up * raise;
    }

    private static float Top(RectTransform rect)
    {
        rect.GetWorldCorners(Corners);
        return Corners[1].y;
    }

    private static void Fill(MissionInformationListHandler list, Contract contract, Reputation reputation)
    {
        Clear(list);
        Header(list, "Contract", list._missionIntelHeaderType);
        if (contract.Type != null)
            Row(list, "Type", ContractTemplate.TypeName(contract.Type));
        Row(list, "Employer", contract.EmployerName);
        var opposing = FactionStanding.Opposing(reputation, contract.TargetId);
        Row(list, "Target", opposing == null ? contract.TargetName : $"{contract.TargetName}, {Band(opposing)}");
        Row(list, "Location", contract.Map, list._missionLocationType);
        Row(list, "Difficulty", HubRows.Toned(Difficulties.Label(contract.Difficulty), Difficulties.Tone(contract.Difficulty)), list._missionDifficultyType);
        Row(list, "Days", contract.Days.ToString());
        if (contract.MaxSquadmates is { } squadmates)
            Row(list, "Squad", squadmates == 0 ? "Main unit only" : $"Up to {squadmates} squadmate{(squadmates == 1 ? "" : "s")}");
        Spacer(list);

        Header(list, "Objectives", list._missionObjectivesHeaderType);
        var objectives = MissionTemplates.ObjectiveLines(contract);
        var staged = objectives.Any(o => o.Stage > 1);
        foreach (var objective in objectives)
            Row(list, !staged ? objective.Required ? "Objective" : "Bonus" : objective.Required ? $"Stage {objective.Stage}" : $"Stage {objective.Stage} Bonus",
                objective.Text);
        Row(list, "Time Limit", contract.TimeLimitSeconds is { } seconds ? $"{seconds / 60} min" : "None");
        Row(list, "Fails On", string.Join(", ", contract.FailureConditions().Select(MercText.Ending)));
        Spacer(list);

        Header(list, "Terms", list._genericHeaderType);
        Row(list, "Pay", MercText.Scrip(contract.Pay));
        Row(list, "Per Bonus", $"+{MercText.Scrip(contract.BonusPerObjective)}");
        Row(list, "Salvage Share", $"{contract.SalvageSharePercent}%");
        var stakes = contract.Stakes;
        var standing = FactionStanding.With(reputation, contract.EmployerId);
        Row(list, "Standing", $"{Band(standing)}, {MercText.Signed(standing.Standing)}");
        Row(list, "At Stake", MercText.Stakes(stakes.StandingGain, stakes.StandingLoss));
        Row(list, "Notoriety", MercText.Stakes(stakes.NotorietyGain, stakes.NotorietyLoss));
        if (opposing != null)
            Row(list, "Opposition", stakes.FailedOppositionLoss == 0
                ? MercText.Signed(-stakes.OppositionLoss)
                : MercText.Stakes(-stakes.OppositionLoss, stakes.FailedOppositionLoss));
        Spacer(list);
    }

    private static string Band(FactionStanding standing) => HubRows.Toned(standing.Band, standing.Tone);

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
