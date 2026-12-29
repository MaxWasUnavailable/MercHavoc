using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Damage;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.GameMode;
using UI.TacMap;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native.MissionEnd;

/// <summary>
///     The game's mission end screen (<see cref="RewardPanelHandler" />) as the contract's debrief. When the
///     screen shows for a contract's mission, the run is concluded (<see cref="ContractRun.Conclude" />) and what it
///     settles with is shown in place of the vanilla Rewards list (<see cref="MissionDebrief" />): the pay and standing
///     the book would settle (<see cref="ContractBook.Preview" />) and the units' fates the debrief would resolve
///     (<see cref="Debriefing.Preview" />), by the same rules. The banner names the contract's outcome, a failure in red, the
///     replay button is hidden so "Return to Base" is the one way out, and the HUD over the screen (the game's mission
///     HUD and tactical map, the paper doll, and the squad panel, which hides once the squadmates stand down) is hidden. Without
///     a contract running the screen stays the game's.
/// </summary>
/// <remarks>
///     The widgets come from the templates the main game menu resolved (<see cref="NativeTemplates" />); without them,
///     or when building throws, it is logged and the vanilla screen stays, with the run concluded all the same.
/// </remarks>
[Feature(FeatureName)]
[RequiresMember(typeof(RewardPanelHandler), nameof(RewardPanelHandler._titleText))]
[RequiresMember(typeof(TacMapHandler), nameof(TacMapHandler.EnableMap))]
internal static class MissionEndScreen
{
    /// <summary>The self-check feature of the mission end debrief.</summary>
    internal const string FeatureName = "Mission end debrief";

    private const string RootName = "MercHavoc.MissionEnd";
    private const float Padding = 16f;

    // The game's mission HUD, the end screen's siblings under the HUD canvas: objectives, health and weapon bars, "Health
    // Critical", minimap; and the comms box.
    private static readonly string[] HudNames = ["Content", "DialoguePanel"];

    private static ILogger _logger = null!;
    private static string _status = "not shown";

    /// <summary>True while a contract's mission end screen is the debrief: while a contract's mission runs.</summary>
    public static bool Applies => ContractRun.Active && Features.IsEnabled(typeof(MissionEndScreen));

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        DebugState.Register("mission-end", () => _status);
        if (!Features.IsEnabled(typeof(MissionEndScreen)))
        {
            _status = "disabled";
            logger.Warn($"Feature '{FeatureName}' is unavailable; a contract's mission ends on the game's Rewards screen and settles as it is left");
            return;
        }

        SceneManager.sceneLoaded += (_, mode) =>
        {
            if (mode != LoadSceneMode.Single)
                return;
            _status = "not shown";
            SectionDamage.PaperDollHidden = false;
        };
    }

    /// <summary>Concludes the contract's run and turns the end screen <paramref name="panel" />, just shown, into its debrief.</summary>
    internal static void Show(RewardPanelHandler panel)
    {
        var run = ContractRun.Conclude();
        if (run == null)
            return;

        HideOverlays(panel);
        try
        {
            if (NativeTemplates.Current == null)
                throw new InvalidOperationException("the native menu templates were not resolved in the main game menu");
            var record = OutfitContracts.Preview(run.Report);
            var fates = Fates(run, record);
            var pilots = OutfitDebrief.Rules == null ? [] : Debriefing.PreviewPilots(ActiveOutfit.Company!, record, run.Outcome, PilotContent.Book);
            Build(panel, run, record, fates, pilots);
            _status = $"shown for '{record.Name}': {record.Ending}, pay {record.Pay} (bonus {record.Bonus}), standing {record.StandingChange:+0;-0;0}, " +
                      $"notoriety {record.NotorietyChange:+0;-0;0}{(record.Opposition is { } opposition ? $", {opposition.Name} {opposition.Change:+0;-0;0}" : "")}; " +
                      $"units [{string.Join("; ", fates.Select(f => $"#{f.UnitId} {f.Fate}"))}], pilots [{string.Join("; ", pilots.Select(OutfitDebrief.Describe))}]";
            _logger.Info($"Mission end debrief {_status}");
        }
        catch (Exception e)
        {
            _status = $"failed: {e.Message}";
            _logger.Error("Could not show the contract's debrief on the mission end screen; it shows the game's Rewards", e);
            Restore(panel);
        }
    }

    // The fates of the deployed units, as the settlement's debrief would resolve them; none without debrief rules, as then
    // the contract settles without a debrief.
    private static IReadOnlyList<UnitFate> Fates(ConcludedRun run, ContractRecord record)
    {
        var company = ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");
        if (OutfitDebrief.Rules is not { } rules)
            return [];
        var deployed = run.Outcome.Squadmates.Select(l => l.UnitId).Append(run.Outcome.MainUnitId ?? -1).ToHashSet();
        return Debriefing.Preview(company, record, run.Outcome, rules.Losses).Where(f => deployed.Contains(f.UnitId)).ToList();
    }

    private static void Build(RewardPanelHandler panel, ConcludedRun run, ContractRecord record, IReadOnlyList<UnitFate> fates, IReadOnlyList<PilotFate> pilots)
    {
        var rewards = panel.ContentList == null ? null : panel.ContentList.parent;
        var area = rewards == null ? null : rewards.parent;
        if (area == null)
            throw new InvalidOperationException("the end screen has no rewards list");

        var root = NativeWidgets.Row(area, 32f);
        root.name = RootName;
        root.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset((int)Padding, (int)Padding, (int)Padding, (int)Padding);
        MissionDebrief.Build(root, run, record, fates, pilots, ActiveOutfit.Company!);

        rewards!.gameObject.SetActive(false);
        HideColumnLines(area.parent);
        if (panel._titleText != null)
        {
            var (banner, color) = Banner(record.Ending);
            NativeWidgets.Relabel(panel._titleText, banner);
            panel._titleText.color = color ?? panel._titleText.color;
        }

        HideReplayButtons(panel);
    }

    // The banner's text, and its colour where it isn't the game's.
    private static (string Text, Color? Color) Banner(ContractEnding ending) => ending switch
    {
        ContractEnding.Completed => ("Contract Completed", null),
        ContractEnding.Withdrawn => ("Contract Abandoned", null),
        _ => ("Contract Failed", NativeWidgets.RefusalColor)
    };

    // The panel background's lines mark the vanilla list's resource columns; the debrief has none.
    private static void HideColumnLines(Transform? panel)
    {
        var background = panel == null ? null : panel.Find("Background");
        if (background == null)
            return;
        foreach (Transform line in background)
            if (line.name.StartsWith("Line", StringComparison.Ordinal) && line.childCount == 0)
                line.gameObject.SetActive(false);
    }

    // The replay buttons return to base (see ContractOnlyMissions), beside the screen's own Return to Base.
    private static void HideReplayButtons(RewardPanelHandler panel)
    {
        var buttons = panel.GetComponentsInChildren<Button>(true);
        foreach (var replay in buttons.Where(ContractOnlyMissions.Replays))
            replay.gameObject.SetActive(false);
        var shown = buttons.Count(b => b.gameObject.activeInHierarchy);
        if (shown != 1)
            _logger.Warn($"The mission end screen shows {shown} buttons; expected only Return to Base");
    }

    // Puts the vanilla list back when the debrief couldn't be built.
    private static void Restore(RewardPanelHandler panel)
    {
        try
        {
            var rewards = panel.ContentList == null ? null : panel.ContentList.parent;
            if (rewards != null)
                rewards.gameObject.SetActive(true);
            var root = rewards == null || rewards.parent == null ? null : rewards.parent.Find(RootName);
            if (root != null)
                Object.Destroy(root.gameObject);
        }
        catch (Exception e)
        {
            _logger.Error("Could not restore the mission end screen's Rewards list", e);
        }
    }

    // The overlays drawn over the end screen: the section paper doll, the game's mission HUD and its tactical map, whose
    // key does nothing while its handler is disabled.
    private static void HideOverlays(RewardPanelHandler panel)
    {
        SectionDamage.PaperDollHidden = true;
        foreach (var map in Object.FindObjectsByType<TacMapHandler>(FindObjectsSortMode.None))
        {
            map.EnableMap(false);
            map.enabled = false;
        }

        var canvas = panel.transform.parent;
        foreach (var name in HudNames)
        {
            var hud = canvas == null ? null : canvas.Find(name);
            if (hud == null || panel.transform.IsChildOf(hud))
                _logger.Warn($"The mission end screen has no sibling '{name}' of the mission HUD; it stays visible");
            else
                hud.gameObject.SetActive(false);
        }
    }
}
