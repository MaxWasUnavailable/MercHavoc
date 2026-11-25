using System;
using System.Collections.Generic;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native;
using MercHavoc.Plugin.UI.Native.UnitBay;
using UI.VehicleBuilder;
using UnityEngine;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     The vehicle builder panel of the main game menu as the unit bay uses it. It opens on the active unit without a
///     mission, so its mission launch buttons and its vehicle list (<see cref="BuilderVehicles" />) are hidden until it
///     closes or a mission is picked on the map. Another unit is shown through the builder's own chassis selection, so
///     its slot cards, lists and stats follow. After each
///     pick, the shown item list is reloaded, so it offers and counts what is left to fit. What the builder fits is the
///     active unit's pending refit: the builder's Confirm button (<see cref="BuilderConfirm" />) and closing the builder
///     with a refit pending show the refit dialogue (<see cref="RefitScreen" />).
/// </summary>
[Feature(UnitBay.FeatureName)]
[RequiresMember(typeof(VehicleBuilderPanel), nameof(VehicleBuilderPanel._content))]
[RequiresMember(typeof(VehicleBuilderPanel), nameof(VehicleBuilderPanel.EnablePanel))]
[RequiresMember(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager.HandleVehicleSelection))]
[RequiresMember(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager.OnEquipmentSelected))]
[RequiresMember(typeof(LoadoutItemSelectionManager), nameof(LoadoutItemSelectionManager.OnModuleSlotsUpdated))]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter.SetProperties))]
[RequiresMember(typeof(EquipmentSelectorManager), nameof(EquipmentSelectorManager._equipmentItemListBuilder))]
[RequiresMember(typeof(EquipmentSelectorManager), nameof(EquipmentSelectorManager._mode))]
[RequiresMember(typeof(EquipmentSelectorManager), nameof(EquipmentSelectorManager._selectedEquipmentMount))]
[RequiresMember(typeof(EquipmentSelectorManager), nameof(EquipmentSelectorManager._selectedModulesMount))]
[RequiresMember(typeof(EquipmentSelectorManager), nameof(EquipmentSelectorManager._selectedModuleAnchorSlotId))]
internal static class BuilderPanel
{
    private const string LaunchMethod = nameof(SceneLoadHandler.LoadMissionScene);

    private static readonly List<GameObject> HiddenLaunchButtons = [];
    private static ILogger _logger = null!;
    private static VehicleBuilderPanel? _panel;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        LoadoutItemSelectionManager.OnEquipmentSelected += (_, _, _) => RefreshOpenList();
        LoadoutItemSelectionManager.OnModuleSlotsUpdated += (_, _) => RefreshOpenList();
        MissionSelector.OnMissionSelected += _ => OnMissionPicked();
    }

    // A mission picked on the map opens the builder too, with its launch buttons.
    private static void OnMissionPicked()
    {
        ShowLaunchButtons();
        BuilderVehicles.Show();
        var panel = ActiveOutfit.Company == null ? null : Object.FindAnyObjectByType<VehicleBuilderPanel>();
        if (panel != null)
            BuilderConfirm.Ensure(panel, _logger);
    }

    /// <summary>Opens the builder panel with its mission launch buttons and vehicle list hidden.</summary>
    /// <exception cref="InvalidOperationException">The main game menu has no builder panel.</exception>
    public static void Open()
    {
        var panel = Object.FindAnyObjectByType<VehicleBuilderPanel>();
        if (panel == null)
            throw new InvalidOperationException("The vehicle builder isn't loaded.");

        panel.EnablePanel(true);
        BuilderSupports.Hide();
        BuilderConfirm.Ensure(panel, _logger);
        if (panel._content == null)
            return;

        BuilderVehicles.Hide(panel._content, _logger);
        foreach (var button in panel._content.GetComponentsInChildren<Button>())
            if (Launches(button))
            {
                button.gameObject.SetActive(false);
                HiddenLaunchButtons.Add(button.gameObject);
            }

        if (HiddenLaunchButtons.Count == 0)
            _logger.Warn("Found no mission launch button in the vehicle builder; it stays as it is");
    }

    /// <summary>Shows the launch buttons <see cref="Open" /> hid.</summary>
    public static void ShowLaunchButtons()
    {
        foreach (var button in HiddenLaunchButtons)
            if (button != null)
                button.SetActive(true);
        HiddenLaunchButtons.Clear();
    }

    /// <summary>Whether the builder panel's content is shown.</summary>
    public static bool IsOpen()
    {
        if (_panel == null)
            _panel = Object.FindAnyObjectByType<VehicleBuilderPanel>();
        return _panel != null && _panel._content != null && _panel._content.activeInHierarchy;
    }

    /// <summary>
    ///     What happens when the builder closes, by its Close button or by Escape/Back: shows what
    ///     <see cref="Open" /> hid, asks about a pending refit of the active unit (<see cref="AskRefit" />, whose Back opens
    ///     the builder again) and rebuilds the menu tab shown.
    /// </summary>
    public static void OnClosed()
    {
        ShowLaunchButtons();
        BuilderVehicles.Show();
        if (ActiveOutfit.Company == null)
            return;

        if (UnitBay.PendingPlan() is { IsEmpty: false })
            AskRefit(true);
        MenuTabs.Refresh();
    }

    /// <summary>
    ///     Shows the refit dialogue for the active unit's pending refit; with <paramref name="reopenBuilder" />, its Back
    ///     opens the builder again. A dialogue that can't be shown cancels the refit.
    /// </summary>
    public static void AskRefit(bool reopenBuilder)
    {
        if (RefitScreen.Show(reopenBuilder) is not { } failure)
            return;

        _logger.Warn($"The refit dialogue can't be shown ({failure}); the pending refit is cancelled");
        UnitBay.RevertSafely();
    }

    /// <summary>
    ///     Selects <paramref name="vehicle" /> through the builder's chassis selection, which rebuilds its slot cards and
    ///     lists from the active loadout, and recomputes its stats, which the game only does for a different chassis.
    ///     Does nothing while the builder isn't loaded.
    /// </summary>
    public static void ShowVehicle(VehicleItemData vehicle)
    {
        var selection = Object.FindAnyObjectByType<LoadoutItemSelectionManager>();
        if (selection == null)
            return;

        selection.HandleVehicleSelection(vehicle);
        foreach (var stats in Object.FindObjectsByType<VehiclePropertyListSetter>(FindObjectsSortMode.None))
            stats.SetProperties(vehicle);
    }

    /// <summary>
    ///     Reloads each shown item list for the mount or module slot its selector last loaded it for, so it offers and
    ///     counts what is left to fit now.
    /// </summary>
    public static void RefreshOpenList()
    {
        if (ActiveOutfit.Company == null)
            return;

        try
        {
            var selectors = Object.FindObjectsByType<EquipmentSelectorManager>(FindObjectsSortMode.None);
            foreach (var selector in selectors)
            {
                var list = selector._equipmentItemListBuilder;
                if (list == null || !list.isActiveAndEnabled)
                    continue;

                if (selector._mode == EquipmentSelectorManager.SelectorMode.Equipment && selector._selectedEquipmentMount != null)
                    list.LoadEquipmentLists(selector._selectedEquipmentMount);
                else if (selector._mode == EquipmentSelectorManager.SelectorMode.Module && selector._selectedModulesMount != null)
                    list.LoadModuleLists(selector._selectedModulesMount, selector._selectedModuleAnchorSlotId);
            }
        }
        catch (Exception e)
        {
            _logger.Error("Failed to rebuild the vehicle builder's item list after a pick", e);
        }
    }

    private static bool Launches(Button button)
    {
        for (var i = 0; i < button.onClick.GetPersistentEventCount(); i++)
            if (button.onClick.GetPersistentTarget(i) is SceneLoadHandler && button.onClick.GetPersistentMethodName(i) == LaunchMethod)
                return true;
        return false;
    }
}
