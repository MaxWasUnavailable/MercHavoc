namespace MercHavoc.Common.Piloting;

/// <summary>What whoever drives an AI vehicle does where it stands in a fight. Each level also does what those below it do.</summary>
public enum PilotingLevel
{
    /// <summary>It stands still.</summary>
    Stands = 1,

    /// <summary>It steps from side to side while it is under fire (<see cref="Sidestep" />, <see cref="UnderFire" />).</summary>
    Sidesteps = 2,

    /// <summary>
    ///     It keeps its better arm in front of a damaged one (<see cref="GoodSide" />); one without arms rolls back and forth under
    ///     fire without a rest (<see cref="Sidestep.Rolls" />).
    /// </summary>
    TurnsGoodSide = 3,

    /// <summary>It gets out of the way of slow shots (<see cref="Dodge" />).</summary>
    Dodges = 4
}
