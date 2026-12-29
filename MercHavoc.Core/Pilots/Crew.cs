namespace MercHavoc.Core.Pilots;

/// <summary>Who flies a squadmate: one of the outfit's pilots, or the base crew.</summary>
/// <param name="Pilot">The pilot, or null for the base crew.</param>
/// <param name="Name">What they are called in the field.</param>
/// <param name="Skills">The levels of the skills.</param>
/// <param name="Habit">Id of the habit (<see cref="HabitBook.Find" />); the base crew has none.</param>
public sealed record Crew(Pilot? Pilot, string Name, PilotSkills Skills, string? Habit)
{
    /// <summary><paramref name="pilot" />, or the base crew of <paramref name="rules" /> for null.</summary>
    public static Crew Of(Pilot? pilot, PilotRules rules) =>
        pilot == null
            ? new Crew(null, rules.BaseCrew.Name, rules.BaseCrew.Skills, null)
            : new Crew(pilot, pilot.Callsign, pilot.Skills, pilot.Profile.Habit);
}
