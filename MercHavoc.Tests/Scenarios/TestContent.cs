using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Scenarios;

/// <summary>A small content catalog with two chassis and items of each kind, for content validation tests.</summary>
internal static class TestContent
{
    public const string Mech = "mech-guid";
    public const string Scout = "scout-guid";
    public const string Gun = "gun-guid";
    public const string Cannon = "cannon-guid";
    public const string Rocket = "rocket-guid";
    public const string Mortar = "mortar-guid";
    public const string Plate = "plate-guid";
    public const string Bulkhead = "bulkhead-guid";
    public const string Frame = "frame-guid";
    public const string Railgun = "railgun-guid";

    private static readonly EquipmentMountSpec SupportSlot = new(["Portable"], ["Artillery"]);

    // Mech: mount 0 takes portable ballistics and rockets, mount 1 portable or light ballistics with a reload bonus; a
    // two-slot body mount for armour and systems and a one-slot structure mount; two support slots.
    public static readonly ChassisMounts MechMounts = new(
        [
            new EquipmentMountSpec(["Portable"], ["Ballistic", "Rocket"]),
            new EquipmentMountSpec(["Portable", "Light"], ["Ballistic"], [new MountModifierSpec("ReloadSpeed", 0.25)])
        ],
        [new ModuleMountSpec(2, ["Armor", "System"], "Body"), new ModuleMountSpec(1, ["Structure"], "Chassis")],
        [SupportSlot, SupportSlot]);

    public static readonly ContentCatalog Catalog = new([
        new ContentItem(Mech, ContentKind.Vehicle, Mounts: MechMounts),
        new ContentItem(Scout, ContentKind.Vehicle, Mounts: new ChassisMounts(
            [new EquipmentMountSpec(["Portable"], ["Ballistic"]), new EquipmentMountSpec(["Portable"], ["Ballistic"])],
            [new ModuleMountSpec(1, [])],
            [SupportSlot])),
        new ContentItem(Gun, ContentKind.Equipment, "Ballistic", "Portable"),
        new ContentItem(Cannon, ContentKind.Equipment, "Ballistic", "Light"),
        new ContentItem(Rocket, ContentKind.Equipment, "Rocket", "Portable"),
        new ContentItem(Mortar, ContentKind.Equipment, "Artillery", "Portable"),
        new ContentItem(Plate, ContentKind.Module, "Armor"),
        new ContentItem(Bulkhead, ContentKind.Module, "Armor", SlotCost: 2),
        new ContentItem(Frame, ContentKind.Module, "Structure"),
        new ContentItem(Railgun, ContentKind.Equipment, "Experimental", "Medium")
    ], ["ReloadSpeed", "RecoilModifier"]);
}
