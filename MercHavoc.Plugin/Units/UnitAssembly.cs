using System;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Units;

/// <summary>Units assembled from the active outfit's chassis pieces, for the Unit Bay and the debug channel.</summary>
/// <remarks>Actions throw <see cref="InvalidOperationException" /> with a player-facing message when not possible.</remarks>
internal static class UnitAssembly
{
    /// <summary>The key a kind of chassis piece is shown by: "chassis/variant", or "chassis/" for the plain chassis.</summary>
    public static string Key(ChassisPiece piece) => $"{piece.Chassis}/{piece.Variant}";

    /// <summary>The kind of chassis piece <paramref name="key" /> (<see cref="Key" />) is shown by; a key without "/" is the plain chassis.</summary>
    public static ChassisPiece Parse(string key)
    {
        var slash = key.IndexOf('/');
        return slash < 0 ? new ChassisPiece(key)
            : new ChassisPiece(key.Substring(0, slash), slash == key.Length - 1 ? null : key.Substring(slash + 1));
    }

    /// <summary>The pieces that assemble a unit of <paramref name="piece" />'s chassis, or null without salvage rules.</summary>
    public static int? Needed(ChassisPiece piece) => OutfitDebrief.Rules?.Salvage.PiecesFor(piece.Chassis);

    /// <summary>
    ///     Assembles a stripped unit from one full set of <paramref name="piece" /> in stock and saves the company; the
    ///     unit is swapped in if no unit is active. An incomplete set throws.
    /// </summary>
    public static UnitInstance Assemble(ChassisPiece piece)
    {
        var company = ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");
        var rules = OutfitDebrief.Rules?.Salvage ?? throw new InvalidOperationException("The debrief rules are unavailable; see the log.");
        var builds = OutfitDebrief.Builds();
        var outcome = company.Assemble(piece, rules, builds);
        if (outcome.Unit is not { } unit)
            throw new InvalidOperationException($"{builds.NameOf(piece)}: {Formats.Share(outcome.InStock, outcome.Needed)} pieces.");

        MercHavocPlugin.Log.Info($"Outfit '{ActiveOutfit.Name}': assembled unit {unit} from {outcome.Needed} {builds.NameOf(piece)} pieces");
        ActiveOutfit.Save();
        UnitBay.FollowRoster();
        return unit;
    }
}
