namespace MercHavoc.Common.Tactics;

/// <summary>How whoever drives an AI vehicle fights where its order and stance leave that open. Each level also does what those below it do.</summary>
public enum TacticsLevel
{
    /// <summary>It fires on the nearest opponent in sight.</summary>
    ShootsNearest = 1,

    /// <summary>It keeps to its target until that is out of the fight or out of sight (<see cref="TargetKept" />).</summary>
    FinishesTarget = 2,

    /// <summary>It attacks from where its weapons do the most (<see cref="BestRange" />).</summary>
    FightsAtBestRange = 3,

    /// <summary>
    ///     It aims at what brings its target down and, where the target's sides differ, attacks it from where it doesn't face and
    ///     keeps from between opponents (<see cref="AttackAngle" />).
    /// </summary>
    GoesForWeakSide = 4
}
