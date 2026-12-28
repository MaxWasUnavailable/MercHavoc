using System.Linq;
using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Plugin.Units;

/// <summary>How a chassis moves, as the vehicle builder's stats name it.</summary>
internal enum MovementKind
{
    Walker,
    Wheeled,
    Tracked,
    Hover,

    /// <summary>A chassis of none of the game's movement types.</summary>
    Other
}

/// <summary>
///     The movement kind of a chassis by its item type, as the vehicle builder's stats tell them apart: the item types
///     <c>VehiclePropertyListSetter</c> keeps for mechs, tracked, wheeled and hover vehicles. Read from the builder's
///     stats in the loaded menu; without them every chassis is <see cref="MovementKind.Other" />.
/// </summary>
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._mechTypeData))]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._trackedTypeData))]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._wheeledTypeData))]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._hoverTypeData))]
internal sealed class Movement
{
    private readonly ItemTypeData? _mech;
    private readonly ItemTypeData? _tracked;
    private readonly ItemTypeData? _wheeled;
    private readonly ItemTypeData? _hover;

    private Movement(VehiclePropertyListSetter? stats)
    {
        if (stats == null)
            return;
        _mech = stats._mechTypeData;
        _tracked = stats._trackedTypeData;
        _wheeled = stats._wheeledTypeData;
        _hover = stats._hoverTypeData;
    }

    /// <summary>The movement kinds as the loaded vehicle builder tells them apart.</summary>
    public static Movement Load() =>
        new(Features.IsEnabled(typeof(Movement))
            ? Object.FindObjectsByType<VehiclePropertyListSetter>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(s => s._mechTypeData != null)
            : null);

    /// <summary>The movement kind of <paramref name="chassis" />.</summary>
    public MovementKind Of(ItemData? chassis)
    {
        var type = chassis == null ? null : chassis.ItemType;
        if (type == null)
            return MovementKind.Other;
        return type == _mech ? MovementKind.Walker
            : type == _wheeled ? MovementKind.Wheeled
            : type == _tracked ? MovementKind.Tracked
            : type == _hover ? MovementKind.Hover
            : MovementKind.Other;
    }
}
