using System;
using System.Collections.Generic;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Native;
using UI.VehicleBuilder;
using UnityEngine;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     The vehicle builder panel of the main game menu as the unit bay uses it. It opens on the selected unit without a
///     mission, so its mission launch buttons are hidden until it closes or a mission is picked on the map. Another
///     unit is shown through the builder's own chassis selection, so its slot cards, lists and stats follow. After each
///     pick, the shown item list is reloaded, so it offers and counts what is left to fit.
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
        MissionSelector.OnMissionSelected += _ => ShowLaunchButtons();
    }

    /// <summary>Opens the builder panel with its mission launch buttons hidden.</summary>
    /// <exception cref="InvalidOperationException">The main game menu has no builder panel.</exception>
    public static void Open()
    {
        var panel = Object.FindAnyObjectByType<VehicleBuilderPanel>();
        if (panel == null)
            throw new InvalidOperationException("The vehicle builder isn't loaded.");

        panel.EnablePanel(true);
        BuilderSupports.Hide();
        if (panel._content == null)
            return;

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
    ///     What happens when the builder closes, by its Close button or by Escape/Back: shows the launch buttons
    ///     <see cref="Open" /> hid, refits the selected unit with what was fitted and rebuilds the menu tab shown.
    /// </summary>
    public static void OnClosed()
    {
        ShowLaunchButtons();
        if (!MercMode.State.IsActive || ActiveOutfit.Company == null)
            return;

        UnitBay.CommitSafely();
        MenuTabs.Refresh();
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

    // Reloads each shown item list for the mount or module slot its selector last loaded it for.
    private static void RefreshOpenList()
    {
        if (!MercMode.State.IsActive || ActiveOutfit.Company == null)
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
