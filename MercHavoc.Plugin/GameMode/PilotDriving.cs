using MercHavoc.Common.Gunnery;
using MercHavoc.Core.Pilots;

namespace MercHavoc.Plugin.GameMode;

/// <summary>What a pilot's skills are to the driver of an AI vehicle.</summary>
internal static class PilotDriving
{
    /// <summary>The driver's gunnery for <paramref name="skills" />, with the numbers <paramref name="rules" /> have for it.</summary>
    public static GunnerySkill Gunnery(this PilotRules rules, PilotSkills skills)
    {
        var level = rules.GunneryOf(skills);
        return new GunnerySkill((float)level.Wander, (float)level.Reaction, (float)level.Lead);
    }
}
