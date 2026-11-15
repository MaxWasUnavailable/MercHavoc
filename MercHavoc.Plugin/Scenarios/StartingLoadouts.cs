using System.Collections.Generic;
using System.Linq;
using DataManager;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Scenarios;
using Selections = DataManager.PlayerLoadoutManager.SerializableLoadoutSelectioneData;
using Selection = DataManager.PlayerLoadoutManager.SerializableLoadoutSelectioneData.SerializedSelectionData;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>
///     Turns units into the vehicle builder's loadout document (<see cref="PlayerLoadoutManager" />'s
///     <c>LoadoutSelections.json</c>): one selection per chassis, with weapon item ids by mount and module placements
///     by mount group. No artillery support is selected.
/// </summary>
[Feature(StartingScenarios.FeatureName)]
[RequiresMember(typeof(PlayerLoadoutManager), nameof(PlayerLoadoutManager._localFilePath))]
internal static class StartingLoadouts
{
    // The game's marker for an empty weapon or support slot.
    private const string NoItem = "NA";

    /// <summary>The loadout document's file name in the save root.</summary>
    public static string FileName => PlayerLoadoutManager._localFilePath;

    /// <summary>The loadout document for <paramref name="units" />, whose chassis must be in <paramref name="content" />.</summary>
    public static Selections Document(IEnumerable<UnitSpec> units, ContentCatalog content)
    {
        var document = new Selections();
        for (var i = 0; i < document.SelectedSupportGUIDS.Length; i++)
            document.SelectedSupportGUIDS[i] = NoItem;
        foreach (var unit in units)
            document.LoadoutSelections.Add(ToSelection(unit, content.TryGet(unit.Chassis, out var chassis) ? chassis.ModuleMounts : 0));
        return document;
    }

    private static Selection ToSelection(UnitSpec unit, int moduleMounts)
    {
        var selection = new Selection { VehicleGUID = unit.Chassis };
        for (var mount = 0; mount < selection.SelectedWeaponGUIDS.Length; mount++)
            selection.SelectedWeaponGUIDS[mount] = unit.Weapons.FirstOrDefault(weapon => weapon.Mount == mount)?.Item ?? NoItem;

        for (var mount = 0; mount < moduleMounts; mount++)
        {
            var group = new Selection.SerializedModuleGroupData();
            group.Placements.AddRange(unit.Modules
                .Where(module => module.Mount == mount)
                .Select(module => new Selection.SerializedModulePlacementData { ModuleGUID = module.Item, AnchorSlot = module.Slot }));
            selection.ModuleGroups.Add(group);
        }

        return selection;
    }
}
