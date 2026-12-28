using System;

namespace MercHavoc.Core.Pilots;

/// <summary>What a pilot is good at.</summary>
public enum PilotSkill
{
    /// <summary>Aim, reaction and lead.</summary>
    Gunnery,

    /// <summary>How the unit moves in a fight.</summary>
    Piloting,

    /// <summary>Which target and which place the pilot picks.</summary>
    Tactics
}

/// <summary>A pilot's level in each skill, from <see cref="MinLevel" /> to <see cref="MaxLevel" />.</summary>
public sealed record PilotSkills
{
    /// <summary>The lowest level.</summary>
    public const int MinLevel = 1;

    /// <summary>The highest level.</summary>
    public const int MaxLevel = 4;

    /// <summary>The points of a pilot at the highest level of every skill.</summary>
    public const int MaxPoints = 3 * MaxLevel - 2;

    /// <summary>The lowest level of every skill.</summary>
    public static readonly PilotSkills Lowest = new(MinLevel, MinLevel, MinLevel);

    /// <summary>Creates skills at these levels.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A level is out of bounds.</exception>
    public PilotSkills(int gunnery, int piloting, int tactics)
    {
        Gunnery = Valid(gunnery, nameof(gunnery));
        Piloting = Valid(piloting, nameof(piloting));
        Tactics = Valid(tactics, nameof(tactics));
    }

    /// <summary>The level in <see cref="PilotSkill.Gunnery" />.</summary>
    public int Gunnery { get; }

    /// <summary>The level in <see cref="PilotSkill.Piloting" />.</summary>
    public int Piloting { get; }

    /// <summary>The level in <see cref="PilotSkill.Tactics" />.</summary>
    public int Tactics { get; }

    /// <summary>What the levels add up to, less 2: from 1 to <see cref="MaxPoints" />. Wage, fee and experience follow from it.</summary>
    public int Points => Gunnery + Piloting + Tactics - 2;

    /// <summary>The level in <paramref name="skill" />.</summary>
    public int this[PilotSkill skill] => skill switch
    {
        PilotSkill.Gunnery => Gunnery,
        PilotSkill.Piloting => Piloting,
        PilotSkill.Tactics => Tactics,
        _ => throw new ArgumentOutOfRangeException(nameof(skill), skill, "Not a skill")
    };

    /// <summary>True for a level from <see cref="MinLevel" /> to <see cref="MaxLevel" />.</summary>
    public static bool IsLevel(int level) => level is >= MinLevel and <= MaxLevel;

    /// <summary>These skills with <paramref name="skill" /> one level higher.</summary>
    /// <exception cref="ArgumentOutOfRangeException">It is at the highest level.</exception>
    public PilotSkills Raised(PilotSkill skill) => new(
        Gunnery + (skill == PilotSkill.Gunnery ? 1 : 0),
        Piloting + (skill == PilotSkill.Piloting ? 1 : 0),
        Tactics + (skill == PilotSkill.Tactics ? 1 : 0));

    private static int Valid(int level, string name) =>
        IsLevel(level) ? level : throw new ArgumentOutOfRangeException(name, level, $"A level is from {MinLevel} to {MaxLevel}");
}
