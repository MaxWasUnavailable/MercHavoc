using MercHavoc.Common.Requirements;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     The selected unit's title (<see cref="Formats.UnitTitle" />) after the chassis name over the vehicle builder's
///     stats, while the builder shows the unit's chassis.
/// </summary>
[Feature(UnitBay.FeatureName)]
[RequiresMember(typeof(VehicleBuilderPreview), nameof(VehicleBuilderPreview._vehicleNameText))]
[RequiresMember(typeof(VehicleBuilderPreview), nameof(VehicleBuilderPreview._playerLoadoutData))]
internal static class BuilderTitle
{
    private const string LabelName = "MercHavoc.UnitTitle";

    private static UnitInstance? _unit;
    private static string _title = "";

    /// <summary>Shows or hides the title after the chassis name of <paramref name="preview" />.</summary>
    public static void Show(VehicleBuilderPreview preview)
    {
        var chassisName = preview._vehicleNameText;
        if (chassisName == null)
            return;

        var title = Title(preview);
        if (title != null)
        {
            TrailingLabel.Ensure(chassisName, LabelName).Show(title);
            return;
        }

        var label = TrailingLabel.Find(chassisName, LabelName);
        if (label != null)
            label.Show(null);
    }

    // The selected unit's title while the builder shows its chassis; null otherwise.
    private static string? Title(VehicleBuilderPreview preview)
    {
        var unit = ActiveOutfit.Company?.SelectedUnit;
        var data = preview._playerLoadoutData;
        var vehicle = data == null ? null : data.SelectedVehicleItem;
        if (unit == null || vehicle == null || vehicle.UnlockGuid != unit.Chassis)
            return null;

        if (unit != _unit)
        {
            _unit = unit;
            _title = Formats.UnitTitle(unit, unit.Variant == null ? null : UnitVariants.Current.Find(unit.Variant));
        }

        return _title;
    }
}
