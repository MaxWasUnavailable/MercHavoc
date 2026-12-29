using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Gunnery;
using MercHavoc.Common.Tactics;
using MercHavoc.Core.Pilots;
using MercHavoc.Damage;

namespace MercHavoc.Plugin.GameMode;

/// <summary>What a pilot's skills are to the driver of an AI vehicle, and what the driver has to know of the vehicle for them.</summary>
internal static class PilotDriving
{
    /// <summary>The driver's gunnery for <paramref name="skills" />, with the numbers <paramref name="rules" /> have for it.</summary>
    public static GunnerySkill Gunnery(this PilotRules rules, PilotSkills skills)
    {
        var level = rules.GunneryOf(skills);
        return new GunnerySkill((float)level.Wander, (float)level.Reaction, (float)level.Lead);
    }

    /// <summary>What <paramref name="habit" /> has the driver do; null for one that isn't about driving, or none.</summary>
    public static DrivingHabit? Driving(this Habit? habit) => habit?.Effect switch
    {
        FollowFireEffect => new FollowsFire(),
        PickToughestEffect => new PicksToughest(),
        FireOnEffect fireOn => new FiresOn((float)fireOn.Seconds),
        WatchRearEffect => new WatchesRear(),
        _ => null
    };

    /// <summary>Tells the driver of <paramref name="vehicle" /> of those of its <paramref name="sections" /> that are hit by themselves: its arms.</summary>
    public static void KnowArms(this AiVehicle vehicle, SectionedVehicle sections) =>
        vehicle.SetArms(sections.Sections.Where(section => section.Hitbox != null).Select(section => new VehicleArm(section.Root, () => section.State.Structure)).ToList());
}
