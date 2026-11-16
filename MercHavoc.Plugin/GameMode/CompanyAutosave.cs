using System;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Requirements;

namespace MercHavoc.Plugin.GameMode;

/// <summary>Saves the active outfit's company where the game saves its own documents: entering and leaving a mission.</summary>
[Feature(FeatureName)]
[RequiresMember(typeof(SceneLoadManager), nameof(SceneLoadManager.OnMissionSceneLoaded))]
[RequiresMember(typeof(SceneLoadManager), nameof(SceneLoadManager.OnExitMission))]
internal static class CompanyAutosave
{
    /// <summary>The self-check feature of company autosaves.</summary>
    public const string FeatureName = "Company autosave";

    private static ILogger _logger = null!;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(CompanyAutosave)))
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; outfit companies are saved only on returning to the title screen");
            return;
        }

        SceneLoadManager.OnMissionSceneLoaded += Save;
        SceneLoadManager.OnExitMission += Save;
    }

    private static void Save()
    {
        try
        {
            ActiveOutfit.Save();
        }
        catch (Exception e)
        {
            _logger.Error("Could not save the outfit's company", e);
        }
    }
}
