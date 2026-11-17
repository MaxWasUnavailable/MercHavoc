using System;
using ManagerData;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Patches;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     The hull of the outfit's units in a mission: the pooled health of a deployed unit starts at its condition times
///     full, through the vehicle's own <see cref="HealthHandler" />, once the game has sized the pool (the player's unit
///     when <c>PlayerHealthHandler</c> sets it up, see <see cref="PlayerHealthHandlerPatch" />; a squadmate when it is
///     deployed). The player's unit's hull left is tracked for the contract's outcome (<see cref="MainUnitHull" />);
///     a squadmate's comes with the squad report. Armor and shield start full, and the game's own regeneration applies.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._maxHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentHealth))]
internal static class UnitHull
{
    /// <summary>The self-check feature of unit hull condition.</summary>
    public const string FeatureName = "Unit hull";

    private static ILogger _logger = null!;
    private static (int UnitId, double Hull)? _main;

    /// <summary>True if units deploy at their condition: the feature passed the self-check.</summary>
    public static bool IsAvailable { get; private set; }

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        IsAvailable = Features.IsEnabled(typeof(UnitHull));
        if (!IsAvailable)
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; units deploy at full health and their condition doesn't change in missions");
            return;
        }

        DebugState.Register("hull", () => _main is { } main ? $"#{main.UnitId} {main.Hull:0.###}" : "none");
    }

    /// <summary>
    ///     The hull health the player's unit <paramref name="unitId" /> has left as a fraction of full, if it was fielded
    ///     since the last <see cref="Forget" />; otherwise null.
    /// </summary>
    public static double? MainUnitHull(int? unitId) => _main is { } main && main.UnitId == unitId ? main.Hull : null;

    /// <summary>Forgets the player's unit fielded before, so a mission only reports the unit it fielded.</summary>
    public static void Forget() => _main = null;

    /// <summary>
    ///     Sets <paramref name="health" />'s pool, already sized, to <paramref name="unit" />'s condition of full. A failure
    ///     is logged and leaves the pool full.
    /// </summary>
    public static void Apply(HealthHandler health, UnitInstance unit)
    {
        if (!IsAvailable || unit.Condition >= 1)
            return;
        try
        {
            var max = health._maxHealth;
            var current = Mathf.Max(1f, max * (float)unit.Condition);
            health.SetHealth(max, current);
            // Tells the listeners of the pool, such as the player's health bar, what SetHealth doesn't.
            health.OnHealthChange.Invoke(max, current);
            _logger.Info($"Unit {unit} deployed at {unit.Condition:0.###} condition: health {current:0.#}/{max:0.#}");
        }
        catch (Exception e)
        {
            _logger.Error($"Could not apply unit {unit}'s condition; it deploys at full health", e);
        }
    }

    /// <summary>Applies the selected unit's condition to the player's vehicle the game has just set up, and tracks its hull.</summary>
    internal static void OnPlayerHealthSetUp(HealthHandler? health, PlayerLoadoutData? loadout)
    {
        var unit = ActiveOutfit.Company?.SelectedUnit;
        if (!IsAvailable || health == null || unit == null || loadout == null || loadout.SelectedVehicleItem == null)
            return;
        if (loadout.SelectedVehicleItem.UnlockGuid != unit.Chassis)
        {
            _logger.Warn($"The spawned vehicle '{loadout.SelectedVehicleItem.ItemName}' isn't unit {unit}'s chassis; it deploys at full health");
            return;
        }

        Apply(health, unit);
        var unitId = unit.Id;
        _main = (unitId, Fraction(health._currentHealth, health._maxHealth));
        health.OnHealthChange.AddListener((max, current) => _main = (unitId, Fraction(current, max)));
    }

    private static double Fraction(float current, float max) => max <= 0f ? 0 : Math.Min(1, current / (double)max);
}
