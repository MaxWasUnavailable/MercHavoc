using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Worlds;

/// <summary>
///     Where the outfit being played is on the strategic map (<see cref="WorldDocument.FileName" /> in its slot). The
///     document is written on every change; one that can't be used counts as none and is replaced by the next change.
/// </summary>
/// <remarks>Members throw <see cref="InvalidOperationException" /> with a player-facing message when not possible.</remarks>
internal static class OutfitWorld
{
    private static ILogger _logger = null!;
    private static SlotStore _store = null!;
    private static Sector? _sector;
    private static Company? _sectorCompany;

    internal static void Initialize(ILogger logger, SlotStore store)
    {
        _logger = logger;
        _store = store;
        DebugState.Register("outfit-sector", () => ActiveOutfit.Company == null || ContractRules.World == null ? "none" : Sector.Id);
    }

    /// <summary>The strategic map.</summary>
    public static World World => ContractRules.World ?? throw new InvalidOperationException("The strategic map is unavailable; see the log.");

    /// <summary>Who holds and attacks each sector today, by sector id; as an outfit is founded without a war (<see cref="OutfitWar" />).</summary>
    public static IReadOnlyDictionary<string, SectorState> States => OutfitWar.Current?.Sectors.ToDictionary(s => s.Sector.Id) ?? World.Founding;

    /// <summary>The sector the outfit stands in, read from its slot once per session.</summary>
    public static Sector Sector
    {
        get
        {
            var company = ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");
            if (_sector != null && _sectorCompany == company)
                return _sector;

            var read = WorldDocument.Read(_store.ReadDocument(ActiveOutfit.SlotId!, WorldDocument.FileName), World);
            if (read.Problem != null)
                _logger.Warn($"{WorldDocument.FileName} of outfit '{ActiveOutfit.Name}' can't be used: {read.Problem}; the outfit stands in {read.Sector.Name}");
            _sectorCompany = company;
            return _sector = read.Sector;
        }
    }

    /// <summary>
    ///     The days from the outfit's sector to the one the map <paramref name="map" /> lies in, or for a hand-made one
    ///     <paramref name="layout" />; null for a map without a place.
    /// </summary>
    public static int? DaysTo(string map, string? layout) => World.SectorOf(map, layout) is { } sector ? World.Days(Sector, sector) : null;

    /// <summary>Puts the outfit in <paramref name="sector" /> and saves it. No days pass.</summary>
    public static void MoveTo(Sector sector)
    {
        var company = ActiveOutfit.RunningCompany();
        _store.WriteDocument(ActiveOutfit.SlotId!, WorldDocument.FileName, WorldDocument.From(sector));
        _sector = sector;
        _sectorCompany = company;
        _logger.Info($"Outfit '{ActiveOutfit.Name}' stands in {sector.Name}");
    }
}
