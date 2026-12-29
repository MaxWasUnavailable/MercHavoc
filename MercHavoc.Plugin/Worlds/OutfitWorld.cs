using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Encounters;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Worlds;

/// <summary>
///     Where the outfit being played is on the strategic map, and its trip to the accepted contract
///     (<see cref="WorldDocument.FileName" /> in its slot). The contracts decide on the trip (<see cref="Follow" />) and the
///     outfit's calendar on how far it has got (<see cref="Journey" />), so the document is written only as a trip begins and
///     ends, and as an encounter comes up and is answered (<see cref="OutfitEncounters" />), whose state it holds as well. One
///     that can't be used counts as none, and a copy of it is kept.
/// </summary>
/// <remarks>Members throw <see cref="InvalidOperationException" /> with a player-facing message when not possible.</remarks>
internal static class OutfitWorld
{
    private static ILogger _logger = null!;
    private static SlotStore _store = null!;
    private static WorldRead? _stored;
    private static Company? _storedCompany;

    internal static void Initialize(ILogger logger, SlotStore store)
    {
        _logger = logger;
        _store = store;
        DebugState.Register("outfit-sector", () => ActiveOutfit.Company == null || ContractRules.World == null ? "none" : Sector.Id);
        DebugState.Register("outfit-trip", DescribeTrip);
    }

    /// <summary>The strategic map.</summary>
    public static World World => ContractRules.World ?? throw new InvalidOperationException("The strategic map is unavailable; see the log.");

    /// <summary>Who holds and attacks each sector today, by sector id; as an outfit is founded without a war (<see cref="OutfitWar" />).</summary>
    public static IReadOnlyDictionary<string, SectorState> States => OutfitWar.Current?.Sectors.ToDictionary(s => s.Sector.Id) ?? World.Founding;

    /// <summary>The sector the outfit is in; on a trip the last one it reached.</summary>
    public static Sector Sector => Place.SectorOn(Company.Date);

    /// <summary>The trip to the accepted contract, which stays while the contract waits at its end; null without one.</summary>
    public static Journey? Journey => Place.Journey;

    private static Company Company => ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");

    /// <summary>Where the outfit is, with its trip.</summary>
    internal static Whereabouts Place => Stored.Place;

    /// <summary>What the outfit keeps of its encounters, or null when the document can't be opened or there is no strategic map.</summary>
    internal static EncounterState? Encounters
    {
        get
        {
            if (ContractRules.World == null)
                return null;

            try
            {
                return Stored.Encounters;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }
    }

    // Read from the outfit's slot once per session.
    private static WorldRead Stored
    {
        get
        {
            var company = Company;
            if (_stored != null && _storedCompany == company)
                return _stored;

            WorldRead read;
            try
            {
                read = WorldDocument.Read(_store.ReadDocument(ActiveOutfit.SlotId!, WorldDocument.FileName), World);
                if (read.Problem != null)
                    _logger.Warn($"{WorldDocument.FileName} of outfit '{ActiveOutfit.Name}' can't be used: {read.Problem}; the outfit stands in {read.Place.Base.Name}, " +
                                 $"and a copy is kept as {_store.KeepCopy(ActiveOutfit.SlotId!, WorldDocument.FileName)}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _logger.Error($"Could not open {WorldDocument.FileName} of outfit '{ActiveOutfit.Name}'", e);
                throw new InvalidOperationException("The outfit's place on the strategic map can't be read; see the log.");
            }

            _storedCompany = company;
            _stored = read;
            if (read.Encounters.Waiting != read.Encounters.WaitingOn(company.Date))
                DropUnsaved(read);
            return _stored;
        }
    }

    // An encounter of another day belongs to a day that was never saved. The calendar can get to that day again, so it is
    // taken out of the document too.
    private static void DropUnsaved(WorldRead read)
    {
        var encounters = read.Encounters with { Waiting = null };
        _stored = read with { Encounters = encounters };
        try
        {
            Save(read.Place, encounters);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _logger.Error($"Could not write {WorldDocument.FileName} of outfit '{ActiveOutfit.Name}'", e);
        }
    }

    /// <summary>
    ///     The days from the outfit's sector to the one the map <paramref name="map" /> lies in, or for a hand-made one
    ///     <paramref name="layout" />; null for a map without a place.
    /// </summary>
    public static int? DaysTo(string map, string? layout) => World.SectorOf(map, layout) is { } sector ? World.Days(Sector, sector) : null;

    /// <summary>The days to the place of <paramref name="contract" />: those left of the trip for the accepted one.</summary>
    public static int DaysTo(Contract contract) =>
        Journey is { } journey && journey.ContractId == contract.Id ? journey.DaysLeft(Company.Date) : DaysTo(contract.Map, contract.Layout) ?? 0;

    /// <summary>Puts the outfit in <paramref name="sector" /> and saves it. No days pass. For testing; refused on a trip.</summary>
    public static void MoveTo(Sector sector)
    {
        ActiveOutfit.RunningCompany();
        if (Journey != null)
            throw new InvalidOperationException("The outfit has an accepted contract.");
        Save(new Whereabouts(sector), Stored.Encounters);
        _logger.Info($"Outfit '{ActiveOutfit.Name}' stands in {sector.Name}");
    }

    /// <summary>
    ///     Brings the trip up to the contracts in <paramref name="book" /> (<see cref="Whereabouts.Following" />) and saves it if
    ///     that changed it. To be called once they are saved. A problem is logged and tried again the next time.
    /// </summary>
    internal static void Follow(ContractBook book)
    {
        if (ContractRules.World is not { } world)
            return;

        try
        {
            var company = Company;
            var place = Place.Following(book, world, company.Date);
            if (place.Equals(Place))
                return;
            Save(place, Stored.Encounters);
            _logger.Info(place.Journey is { } journey
                ? $"Outfit '{ActiveOutfit.Name}' set out from {place.Base.Name} to {journey.Site.Map}, {journey.Way.Days} day(s) away, on {journey.Departed}"
                : $"Outfit '{ActiveOutfit.Name}' stands in {place.Base.Name}");
        }
        catch (Exception e)
        {
            _logger.Error("Could not bring the outfit's trip up to its contracts", e);
        }
    }

    /// <summary>Writes the document with <paramref name="place" /> and <paramref name="encounters" />; both stay as they were if that fails.</summary>
    internal static void Save(Whereabouts place, EncounterState encounters)
    {
        _store.WriteDocument(ActiveOutfit.SlotId!, WorldDocument.FileName, WorldDocument.From(place, encounters));
        _stored = new WorldRead(place, null) { Encounters = encounters };
        _storedCompany = ActiveOutfit.Company;
    }

    private static string DescribeTrip()
    {
        if (ActiveOutfit.Company is not { } company || ContractRules.World == null || Journey is not { } journey)
            return "none";
        return $"to {journey.Site.Map}, day {journey.Travelled(company.Date)} of {journey.Way.Days}, since {journey.Departed}";
    }
}
