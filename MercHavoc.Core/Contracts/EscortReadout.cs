namespace MercHavoc.Core.Contracts;

/// <summary>Where an escorted unit is.</summary>
public enum EscortUnitState
{
    /// <summary>On its way to the destination.</summary>
    OnWay,

    /// <summary>Home at the destination.</summary>
    Home,

    /// <summary>Destroyed, or never fielded.</summary>
    Lost
}

/// <summary>Whether escorted units walk, from the least held back.</summary>
public enum EscortMove
{
    /// <summary>Following the player's unit.</summary>
    Coming,

    /// <summary>Waiting where they are on the player's order.</summary>
    Waiting,

    /// <summary>Held where they were fielded until the work they are stranded at is done.</summary>
    Stranded
}

/// <summary>The escort's line in the mission HUD's squad strip.</summary>
public static class EscortReadout
{
    /// <summary>
    ///     Whether the units follow the player's unit, wait or are stranded, the units home of <paramref name="count" /> and
    ///     those lost, and the <paramref name="meters" /> the lead still has to go (left out for null).
    /// </summary>
    public static string Line(EscortMove move, int home, int count, int lost, int? meters) =>
        $"{move} · Home {home} of {count}  Lost {lost}" + (meters is { } m ? $" · {Distance(m)}" : "");

    /// <summary>A distance of <paramref name="meters" />, as the HUD shows it.</summary>
    public static string Distance(int meters) => $"{meters}m";

    /// <summary>The move the line shows for two groups: the more held back.</summary>
    public static EscortMove Of(EscortMove one, EscortMove other) => one > other ? one : other;
}

/// <summary>Whether a unit is to flash as taking damage: for <see cref="Seconds" /> after it was last seen to take a hit.</summary>
public sealed class DamageFlash
{
    /// <summary>How long a unit flashes after a hit, in seconds.</summary>
    public const double Seconds = 0.8;

    private int? _hits;
    private double _until = double.MinValue;

    /// <summary>Takes the <paramref name="hits" /> the unit has taken so far at <paramref name="now" />; true while it is to flash.</summary>
    public bool Update(double now, int hits)
    {
        if (_hits is { } last && hits > last)
            _until = now + Seconds;
        _hits = hits;
        return now < _until;
    }
}
