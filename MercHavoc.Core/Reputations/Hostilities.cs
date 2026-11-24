using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Reputations;

/// <summary>How a contract's hostility is written for the player.</summary>
public static class Hostilities
{
    /// <summary>"Reinforced" or "Kill squad"; null for none.</summary>
    public static string? Label(Hostility hostility) => hostility switch
    {
        Hostility.Reinforcements => "Reinforced",
        Hostility.KillSquad => "Kill squad",
        _ => null
    };

    /// <summary>The tone of a hostility: a warning for reinforcements, an alert for a kill squad.</summary>
    public static StatusTone Tone(Hostility hostility) => hostility switch
    {
        Hostility.Reinforcements => StatusTone.Warning,
        Hostility.KillSquad => StatusTone.Alert,
        _ => StatusTone.Normal
    };
}
