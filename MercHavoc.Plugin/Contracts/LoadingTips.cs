using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Tips;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.GameMode;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The tips of the loading screen, shipped as content (<see cref="FileName" /> next to the plugin, read once at
///     startup). The last one shown is exposed to <c>dump-state</c> as <c>loading-tip</c>.
/// </summary>
internal static class LoadingTips
{
    /// <summary>The tips content file's name.</summary>
    public const string FileName = "tips.json";

    private static ILogger _logger = null!;
    private static TipPicker? _picker;
    private static string _last = "none";

    /// <summary>Reads the tips, whose conditions and numbers refer to the contract, economy and debrief content.</summary>
    internal static void Initialize(ILogger logger, string path)
    {
        _logger = logger;
        DebugState.Register("loading-tip", () => _last);
        if (ContractRules.Content is not { } contracts)
        {
            logger.Error($"{FileName} isn't read without contracts; the loading screen shows the game's tips");
            return;
        }

        TipFile file;
        try
        {
            file = TipFile.Parse(File.ReadAllText(path), contracts, TipNumbers.Of(EconomyRates.Refit, OutfitDebrief.Rules, PilotContent.Book?.Rules, contracts.Board));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the loading tips from {path}: {e.Message}; the loading screen shows the game's tips");
            return;
        }

        foreach (var error in file.Errors)
            logger.Error($"{FileName}: {error}");
        _picker = new TipPicker(file.Tips, new SeededRandom(DateTime.UtcNow.Ticks));
        logger.Info($"Loaded {file.Tips.Count} loading tip(s)");
    }

    /// <summary>
    ///     The tip for the load under way: of <paramref name="game" />, the game's tips, the one drawn, or a text of the
    ///     mod's own with the picture of any of them. Null if there is none.
    /// </summary>
    public static LoadScreenTipData? Next(IReadOnlyList<LoadScreenTipData> game)
    {
        if (ContractRules.Content is not { } contracts || _picker?.Next(ContractRun.Contract, contracts) is not { } tip)
            return null;

        _last = tip.Text ?? tip.GameTip!;
        if (tip.GameTip != null)
        {
            var found = game.FirstOrDefault(data => data.name == tip.GameTip);
            if (found == null)
                _logger.Warn($"{FileName}: the game has no tip '{tip.GameTip}'");
            return found;
        }

        var shown = ScriptableObject.CreateInstance<LoadScreenTipData>();
        shown.TipText = tip.Text;
        shown.TipSprite = game[UnityEngine.Random.Range(0, game.Count)].TipSprite;
        return shown;
    }
}
