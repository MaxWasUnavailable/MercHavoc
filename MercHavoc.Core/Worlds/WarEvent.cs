using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Worlds;

/// <summary>What happened in the war.</summary>
public enum WarEventKind
{
    /// <summary>A front opened.</summary>
    Opened,

    /// <summary>The attacker took the sector.</summary>
    Taken,

    /// <summary>The holder beat the attack off.</summary>
    Held,

    /// <summary>A contract was completed in a contested sector, whether it moved the front or not.</summary>
    Contract,

    /// <summary>The outfit took a side in a contested sector in an encounter.</summary>
    Encounter,

    /// <summary>A week passed without a front that opened or ended by itself, whatever contracts did in it. The sector is one nobody attacks.</summary>
    Quiet
}

/// <summary>Something that happened in the war.</summary>
/// <param name="Kind">What.</param>
/// <param name="Day">When.</param>
/// <param name="Sector">Where.</param>
/// <param name="Holder">Who held the sector up to then.</param>
/// <param name="Attacker">Who attacked it; null for <see cref="WarEventKind.Quiet" />.</param>
/// <param name="ContractId">The contract's id, for <see cref="WarEventKind.Contract" />.</param>
public sealed record WarEvent(WarEventKind Kind, CalendarDate Day, Sector Sector, Holder Holder, Holder? Attacker,string? ContractId = null);

/// <summary>What a contract does to the front of the contested sector it is fought in.</summary>
/// <param name="Sector">The sector's id.</param>
/// <param name="Side">The id of the holder it helps, or null when it is for and against neither side.</param>
/// <param name="Segments">The segments the front moves for that side.</param>
public sealed record FrontMove(string Sector, string? Side, int Segments);
