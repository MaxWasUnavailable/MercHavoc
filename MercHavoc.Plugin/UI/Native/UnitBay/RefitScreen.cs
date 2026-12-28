using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Text;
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
///     fits, a weapon group change, the refit's Scrip and days in work against the funds and the berths, and Confirm, Discard
///     and Back. Confirm carries the refit out (<see cref="Bay.Confirm" />) and is disabled while the unit is in work,
///     which a State row shows, or the funds or the berths don't allow it; another refusal shows on the refusal line and
///     the refit stays pending.
///     Discard puts the unit's own loadout back (<see cref="Bay.Revert" />). Back, Escape and the game's Back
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
            Actions(column, context, false, false);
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

        var company = context.Company;
        var rows = new List<TableRow>();
        var refusal = company.RefitRefusalOf(unit, plan.Change, plan.Cost, plan.Days);
        if (refusal == RefitRefusal.UnitInWork)
            rows.Add(new TableRow("State", MercText.State(company.StateOf(unit))));
        if (plan.WeaponGroupsChanged)
            rows.Add(new TableRow("Weapon groups", "Changed"));
        rows.Add(new TableRow("Cost", MercText.Scrip(plan.Cost), color: plan.Cost > company.Funds ? NativeWidgets.RefusalColor : null));
        rows.Add(new TableRow("Funds", MercText.Scrip(company.Funds)));
        rows.Add(new TableRow("Duration", plan.Days > 0 ? MercText.Days(plan.Days) : "None"));
        if (plan.Days > 0)
            rows.Add(RepairRows.Berths(company));
        StatTable.Rows(StatTable.Create(column), rows);
        Actions(column, context, true,
            refusal is not (RefitRefusal.UnitInWork or RefitRefusal.InsufficientFunds or RefitRefusal.BaysBusy));
    }

    protected override void BuildFallback(RectTransform root)
    {
        var column = NativeWidgets.Column(root);
        NativeWidgets.Label(column, "The refit failed to build; see the log.", NativeWidgets.RefusalColor);
        var actions = NativeWidgets.Row(column, Spacing, false);
        NativeWidgets.Layout(NativeWidgets.Button(actions, "Discard", () => Run(Discard))).preferredWidth = ActionWidth;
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

    private void Actions(Transform column, PageContext context, bool isPending, bool canConfirm)
    {
        var actions = NativeWidgets.Row(column, Spacing, false);
        NativeWidgets.Layout(NativeWidgets.Button(actions, "Confirm", () => context.Run(Confirm), canConfirm)).preferredWidth = ActionWidth;
        NativeWidgets.Layout(NativeWidgets.Button(actions, "Discard", () => context.Run(Discard), isPending)).preferredWidth = ActionWidth;
        NativeWidgets.Layout(NativeWidgets.Button(actions, "Back", () => context.Run(Back))).preferredWidth = ActionWidth;
    }

    private void Confirm()
    {
        if (Bay.Confirm() is { } refusal)
            throw new InvalidOperationException(refusal);
        BuilderPanel.RefreshOpenList();
        _done = true;
    }

    private void Discard()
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

    // "MG7, Improvised Armor ×2".
    private static string Items(IEnumerable<GearStock> items, Func<string, string> name) =>
        string.Join(", ", items.Select(item => Formats.Counted(name(item.Item), item.Count)));
}
