namespace MercHavoc.Common.Piloting;

/// <summary>What whoever drives an AI vehicle does where it stands in a fight. Each level also does what those below it do.</summary>
public enum PilotingLevel
{
    /// <summary>It stands still.</summary>
    Stands = 1,

    /// <summary>It steps from side to side (<see cref="Sidestep" />).</summary>
    Sidesteps = 2,

    /// <summary>It is meant to turn the side with less damage to its opponent; the driver carries out <see cref="Sidesteps" />.</summary>
    TurnsGoodSide = 3,

    /// <summary>It gets out of the way of slow shots (<see cref="Dodge" />).</summary>
    Dodges = 4
}
