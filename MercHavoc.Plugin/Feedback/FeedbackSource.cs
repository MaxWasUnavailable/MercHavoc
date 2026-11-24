using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Plugins;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Feedback;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using Application = UnityEngine.Application;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Feedback;

/// <summary>
///     Reads what a feedback report holds from the running game: the mod and game versions with the self-check's result,
///     the installed mods, and the outfit being played with its contract's mission. What can't be read is logged and left out.
/// </summary>
internal static class FeedbackSource
{
    /// <summary>The mod and game running, and the mods installed.</summary>
    public static FeedbackBuild Build(ILogger logger) => new(MyPluginInfo.PLUGIN_VERSION, Application.version, GameBuild.Guid, Features.All.Count,
        Features.All.Where(feature => !feature.IsEnabled)
            .Select(feature => new DisabledFeature(feature.Name, feature.Requirements.Where(r => !r.IsMet).Select(r => r.Member).ToList()))
            .ToList(),
        Read("installed mods", Plugins, logger));

    /// <summary>The outfit being played, or null without one.</summary>
    public static FeedbackOutfit? Outfit(ILogger logger) =>
        ActiveOutfit.Name is { } name && ActiveOutfit.Company is { } company
            ? new FeedbackOutfit(name, company, Read("contracts", OutfitContracts.Book, logger), Mission(logger))
            : null;

    /// <summary>The display names of items by identifier, each looked up once.</summary>
    public static Func<string, string> Names(ILogger logger)
    {
        var lookUp = Read("item names", GameContent.Names, logger) ?? (item => item);
        var names = new Dictionary<string, string>();
        return item => names.TryGetValue(item, out var name) ? name : names[item] = lookUp(item);
    }

    /// <summary>The names of the player's account and machine.</summary>
    public static IReadOnlyList<string> Identities() => [Environment.UserName, Environment.MachineName, Environment.UserDomainName];

    private static IReadOnlyList<ReportedPlugin> Plugins() => InstalledPlugins.All()
        .Select(plugin => new ReportedPlugin(plugin.Guid, plugin.Name, plugin.Version, plugin.Loaded, plugin.Problem?.Split('\n') ?? []))
        .ToList();

    private static FeedbackMission? Mission(ILogger logger) =>
        ContractRun.Playing && ContractRun.Contract is { } contract
            ? new FeedbackMission(contract, Read("mission", () => ForceDirector.Snapshot(contract), logger), ContractRun.Ending, ContractRun.RemainingSeconds,
                ContractRun.Kills, ContractRun.Deployed?.Main, ContractRun.Deployed?.Squadmates ?? [], Read("enemies", EnemySpawns.Current, logger)?.Ongoing)
            : null;

    private static T? Read<T>(string what, Func<T> read, ILogger logger) where T : class
    {
        try
        {
            return read();
        }
        catch (Exception e)
        {
            logger.Error($"Feedback: the {what} could not be read", e);
            return null;
        }
    }
}
