namespace MercHavoc.Common.Gunnery;

/// <summary>How well whoever drives an AI vehicle shoots.</summary>
/// <param name="Wander">How far the aim of each turret wanders to either side of where it is meant, in degrees.</param>
/// <param name="Reaction">Seconds from seeing a new target to firing on it.</param>
/// <param name="Lead">The part of the way a target covers during a shot's flight that the aim is ahead of it, from 0 to 1.</param>
public sealed record GunnerySkill(float Wander, float Reaction, float Lead);
