namespace MercHavoc.Common.Tactics;

/// <summary>
///     Something a vehicle's pilot does of their own accord, where its order, its stance and its <see cref="TacticsLevel" /> leave
///     it open. None of them moves the vehicle off the place its order gives it.
/// </summary>
public abstract record DrivingHabit;

/// <summary>The pilot takes the opponent the player fires at for their next target.</summary>
public sealed record FollowsFire : DrivingHabit;

/// <summary>The pilot takes the toughest opponent in sight for their next target.</summary>
public sealed record PicksToughest : DrivingHabit;

/// <summary>The pilot fires on at where a target went out of sight.</summary>
/// <param name="Seconds">For how long.</param>
public sealed record FiresOn(float Seconds) : DrivingHabit;

/// <summary>The pilot aims away from the squad's front while there is no opponent.</summary>
public sealed record WatchesRear : DrivingHabit;
