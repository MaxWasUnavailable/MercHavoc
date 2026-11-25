using System.Linq;
using MercHavoc.Common.Requirements;
using UI.VehicleBuilder;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     Shows a fitted weapon's stats in the vehicle builder's item information panel while the pointer is over its slot, as
///     the panel shows a hovered item of the equipment list: with the unit's bonuses and those of the weapon's mount. The
///     game's module slots do this themselves.
/// </summary>
[Feature(UnitBay.FeatureName)]
[RequiresMember(typeof(EquipmentSlotCardHandler), nameof(EquipmentSlotCardHandler._mount))]
[RequiresMember(typeof(ItemInformationPanel), nameof(ItemInformationPanel._playerLoadoutData))]
[RequiresMember(typeof(ItemInformationPanel), nameof(ItemInformationPanel._selectedEquipmentMount))]
[RequiresMember(typeof(ItemInformationPanel), nameof(ItemInformationPanel.ClosePanel))]
internal sealed class BuilderSlotStats : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private EquipmentSlotCardHandler _slot = null!;
    private ItemInformationPanel? _shown;

    /// <summary>Makes the weapon slot <paramref name="slot" /> show its weapon's stats, unless it does already.</summary>
    public static void Attach(EquipmentSlotCardHandler slot)
    {
        if (slot.GetComponent<BuilderSlotStats>() == null)
            slot.gameObject.AddComponent<BuilderSlotStats>()._slot = slot;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        var builder = GetComponentInParent<LoadoutItemSelectionManager>();
        var panel = builder == null ? null : builder.GetComponentInChildren<ItemInformationPanel>();
        var weapon = _slot.EquipmentData;
        if (panel == null || weapon == null || !Fitted(panel, weapon))
            return;

        // The panel counts the bonuses of the mount selected.
        var selected = panel._selectedEquipmentMount;
        panel._selectedEquipmentMount = _slot._mount;
        panel.SetItemData(weapon);
        panel._selectedEquipmentMount = selected;
        _shown = panel;
    }

    public void OnPointerExit(PointerEventData eventData) => Hide();

    private void OnDisable() => Hide();

    private void Hide()
    {
        if (_shown != null)
            _shown.ClosePanel();
        _shown = null;
    }

    // A slot without a weapon holds a placeholder item.
    private static bool Fitted(ItemInformationPanel panel, EquipmentItemData weapon) =>
        panel._playerLoadoutData != null && panel._playerLoadoutData.SelectedWeaponItems?.Contains(weapon) == true;
}
