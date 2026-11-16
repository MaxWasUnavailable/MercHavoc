using System;
using System.IO;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;

namespace MercHavoc.Plugin.GameMode;

/// <summary>The economy rates shipped as content (<see cref="FileName" /> next to the plugin, read once at startup).</summary>
internal static class EconomyRates
{
    /// <summary>The economy content file's name.</summary>
    public const string FileName = "economy.json";

    /// <summary>The monthly upkeep rates, or null if the file couldn't be loaded.</summary>
    public static UpkeepRates? Upkeep { get; private set; }

    /// <summary>The refit rates, or null if the file couldn't be loaded.</summary>
    public static RefitRates? Refit { get; private set; }

    /// <summary>The repair rates, or null if the file couldn't be loaded.</summary>
    public static RepairRates? Repair { get; private set; }

    /// <summary>The engineering bay's capacity, or null if the file couldn't be loaded.</summary>
    public static EngineeringBay? Bay { get; private set; }

    internal static void Initialize(ILogger logger, string path)
    {
        EconomyFile file;
        try
        {
            file = EconomyFile.Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the economy rates from {path}: {e.Message}; time can't pass and units can't be refitted or repaired for outfits");
            return;
        }

        foreach (var error in file.Errors)
            logger.Error($"{FileName}: {error}");
        Upkeep = file.Upkeep;
        Refit = file.Refit;
        Repair = file.Repair;
        Bay = file.Bay;
        if (Upkeep == null || Refit == null || Repair == null || Bay == null)
            logger.Error($"{FileName} has problems; time can't pass and units can't be refitted or repaired for outfits");
        else
            logger.Info($"Loaded economy rates: monthly upkeep {Upkeep.Base} base, {Upkeep.PerUnit} per unit by default; " +
                        $"refits take {Refit.Days} day(s) and cost {Refit.CostPerItem} per item; a destroyed section costs {Repair.SectionCost} " +
                        $"and {Repair.DestroyedSectionDays} day(s) to repair; the engineering bay runs {Bay.ParallelJobs} job(s) at once");
    }
}
