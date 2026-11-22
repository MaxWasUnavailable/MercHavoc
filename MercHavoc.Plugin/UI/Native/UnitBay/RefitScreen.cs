using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using UnityEngine;
using Bay = MercHavoc.Plugin.Units.UnitBay;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native.UnitBay;

/// <summary>
///     The refit dialogue, a <see cref="ModalScreen" /> over the main game menu and the vehicle builder that shows the
///     active unit's pending refit (<see cref="Bay.PendingPlan" />): each changed mount with what it removes and
///     fits, a weapon group change, the refit's Scrip and days in work, and Confirm, Cancel and Back. Confirm carries the
///     refit out (<see cref="Bay.Confirm" />); a refusal shows on its refusal line and the refit stays pending.
///     Cancel puts the unit's own loadout back (<see cref="Bay.Revert" />). Back, Escape and the game's Back
///     leave the refit pending and return to the builder, opening it again when its closing asked.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(PanelNavigation), nameof(PanelNavigation._blockList))]
[RequiresMember(typeof(PlayerInputController), nameof(PlayerInputController.OnEscape))]
[RequiresMember(typeof(PlayerInputController), nameof(PlayerInputController.OnBackAction))]
internal sealed class RefitScreen : ModalScreen
{
    internal const string FeatureName = "Refit confirmation";
    private const float Spacing = 8f;
    private const float ActionWidth = 200f;
    private static readonly Vector2 WindowMin = new(0.25f, 0.25f);
    private static readonly Vector2 WindowMax = new(0.75f, 0.75f);

    private static ILogger _logger = null!;
    private static RefitScreen? _open;

    private bool _reopenBuilder;
    private bool _done;
    private bool _backToBuilder;

    /// <summary>The open dialogue, or null.</summary>
    public static RefitScreen? Current => _open == null ? null : _open;

    /// <summary>True if the dialogue can be shown: its feature is enabled.</summary>
    public static bool IsAvailable => Features.IsEnabled(typeof(RefitScreen));

    internal static void Initialize(ILogger logger) => _logger = logger;

    /// <summary>
    ///     Shows the dialogue for the active unit's pending refit; with <paramref name="reopenBuilder" />, Back opens the
    ///     vehicle builder again, which closed. Returns why it couldn't be shown, or null.
    /// </summary>
    internal static string? Show(bool reopenBuilder)
    {
        if (!IsAvailable)
            return $"feature '{FeatureName}' is disabled";
        if (_open != null)
            return null;
        try
        {
            _open = Open<RefitScreen>("MercHavoc.Refit", WindowMin, WindowMax, _logger, screen => screen._reopenBuilder = reopenBuilder);
            return null;
        }
        catch (Exception e)
        {
            _logger.Error("The refit dialogue failed to open", e);
            return e.Message;
        }
    }

    protected override void Build(PageContext context)
    {
        var unit = Bay.ActiveUnit;
        var plan = Bay.PendingPlan();
        var column = NativeWidgets.Column(context.Root, Spacing);
        NativeWidgets.Header(column, unit == null ? "Refit" : $"Refit {NativeWidgets.UnitLabel(unit)}");
        if (unit == null || plan is not { IsEmpty: false })
        {
            NativeWidgets.Label(column, "No changes", NativeWidgets.MutedColor);
            Actions(column, context, false);
            return;
        }

        var list = NativeWidgets.ScrollList(column);
        if (plan.Mounts.Count > 0)
        {
            Cells(list, NativeWidgets.MutedColor, "Mount", "Removed", "Fitted");
            var name = GameContent.Names();
            foreach (var mount in plan.Mounts)
                Cells(list, null, $"{(mount.Kind == MountKind.Weapon ? "Weapon" : "Module")} {mount.Number}",
                    Items(mount.Removed, name), Items(mount.Fitted, name));
        }

        if (plan.WeaponGroupsChanged)
            NativeWidgets.PropertyRow(column, "Weapon groups", "Changed");
        NativeWidgets.PropertyRow(column, "Cost", MercText.Scrip(plan.Cost));
        NativeWidgets.PropertyRow(column, "In work", plan.Days > 0 ? MercText.Days(plan.Days) : "None");
        Actions(column, context, true);
    }

    protected override void BuildFallback(RectTransform root)
    {
        var column = NativeWidgets.Column(root);
        NativeWidgets.Label(column, "The refit failed to build; see the log.", NativeWidgets.RefusalColor);
        var actions = NativeWidgets.Row(column, Spacing, false);
        NativeWidgets.Layout(NativeWidgets.Button(actions, "Cancel", () => Run(Cancel))).preferredWidth = ActionWidth;
        NativeWidgets.Layout(NativeWidgets.Button(actions, "Back", () => Run(Back))).preferredWidth = ActionWidth;
    }

    protected override void LateUpdate()
    {
        if (_done || GameMode.ActiveOutfit.Company == null)
        {
            Close();
            return;
        }

        base.LateUpdate();
    }

    protected override void OnClosed()
    {
        if (_open == this)
            _open = null;
        if (!_backToBuilder || Bay.ActiveUnit is not { } unit)
            return;
        try
        {
            Bay.OpenBuilder(unit.Id);
        }
        catch (Exception e)
        {
            Logger.Error("Could not open the vehicle builder again after the refit dialogue", e);
        }
    }

    private void Actions(Transform column, PageContext context, bool canConfirm)
    {
        var actions = NativeWidgets.Row(column, Spacing, false);
        NativeWidgets.Layout(NativeWidgets.Button(actions, "Confirm", () => context.Run(Confirm), canConfirm)).preferredWidth = ActionWidth;
        NativeWidgets.Layout(NativeWidgets.Button(actions, "Cancel", () => context.Run(Cancel), canConfirm)).preferredWidth = ActionWidth;
        NativeWidgets.Layout(NativeWidgets.Button(actions, "Back", () => context.Run(Back))).preferredWidth = ActionWidth;
    }

    private void Confirm()
    {
        if (Bay.Confirm() is { } refusal)
            throw new InvalidOperationException(refusal);
        BuilderPanel.RefreshOpenList();
        _done = true;
    }

    private void Cancel()
    {
        Bay.Revert();
        BuilderPanel.RefreshOpenList();
        _done = true;
    }

    private void Back()
    {
        _backToBuilder = _reopenBuilder;
        _done = true;
    }

    private void OnEnable()
    {
        PlayerInputController.OnEscape += OnEscape;
        PlayerInputController.OnBackAction += OnEscape;
    }

    private void OnDisable()
    {
        PlayerInputController.OnEscape -= OnEscape;
        PlayerInputController.OnBackAction -= OnEscape;
    }

    private void OnEscape()
    {
        if (!_done)
            Run(Back);
    }

    // A table row of three cells of equal width.
    private static void Cells(Transform parent, Color? color, string mount, string removed, string fitted)
    {
        var row = NativeWidgets.Row(parent, Spacing);
        foreach (var text in new[] { mount, removed, fitted })
        {
            var cell = NativeWidgets.Layout(NativeWidgets.Label(row, text, color));
            cell.preferredWidth = 0f;
            cell.flexibleWidth = 1f;
        }
    }

    // "MG7, 2x Improvised Armor".
    private static string Items(IEnumerable<GearStock> items, Func<string, string> name) =>
        string.Join(", ", items.Select(item => item.Count == 1 ? name(item.Item) : $"{item.Count}x {name(item.Item)}"));
}
