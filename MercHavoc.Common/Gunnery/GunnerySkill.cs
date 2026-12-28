using System;

namespace MercHavoc.Common.Gunnery;

/// <summary>How well whoever drives an AI vehicle shoots.</summary>
/// <param name="Wander">How far the aim of each turret wanders to either side of where it is meant, in degrees.</param>
/// <param name="Reaction">Seconds from seeing a new target to firing on it.</param>
/// <param name="Lead">The part of the way a target covers during a shot's flight that the aim is ahead of it, from 0 to 1.</param>
public sealed record GunnerySkill(float Wander, float Reaction, float Lead)
{
    /// <summary>The lowest level.</summary>
    public const int MinLevel = 1;

    /// <summary>The highest level.</summary>
    public const int MaxLevel = 4;

    private static readonly GunnerySkill[] Levels =
    [
        new(3.6f, 1f, 0f),
        new(2.2f, 0.7f, 0.3f),
        new(1.3f, 0.4f, 0.65f),
        new(0f, 0.2f, 1f)
    ];

    /// <summary>The skill of <paramref name="level" />.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such level.</exception>
    public static GunnerySkill Of(int level) =>
        level is >= MinLevel and <= MaxLevel
            ? Levels[level - MinLevel]
            : throw new ArgumentOutOfRangeException(nameof(level), level, $"A level of gunnery is from {MinLevel} to {MaxLevel}");
}
