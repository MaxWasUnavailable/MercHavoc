using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Pilots;

/// <summary>Everything content says about pilots: their rules, habits, names and faces.</summary>
public sealed record PilotBook(PilotRules Rules, HabitBook Habits, PilotNames Names, FaceBook Faces)
{
    /// <summary>The file of <see cref="Rules" />.</summary>
    public const string RulesFileName = "pilots.json";

    /// <summary>The file of <see cref="Habits" />.</summary>
    public const string HabitsFileName = "habits.json";

    /// <summary>The file of <see cref="Names" />.</summary>
    public const string NamesFileName = "names.json";

    /// <summary>The file of <see cref="Faces" />.</summary>
    public const string FacesFileName = "faces.json";

    /// <summary>
    ///     Parses the book from the texts of its four files by file name. The book is null if a file is missing or has
    ///     problems, which are returned with the file and, where they have one, the line.
    /// </summary>
    public static (PilotBook? Book, IReadOnlyList<string> Errors) Parse(IReadOnlyDictionary<string, string> files)
    {
        var errors = new List<string>();
        var rules = Read(RulesFileName, PilotRules.Parse);
        var habits = Read(HabitsFileName, HabitBook.Parse);
        var names = Read(NamesFileName, PilotNames.Parse);
        var faces = Read(FacesFileName, FaceBook.Parse);
        return (rules == null || habits == null || names == null || faces == null ? null : new PilotBook(rules, habits, names, faces), errors);

        T? Read<T>(string file, Func<string, (T?, IReadOnlyList<string>)> parse) where T : class
        {
            var (content, problems) = files.TryGetValue(file, out var text) ? parse(text) : (null, ["the file is missing"]);
            errors.AddRange(problems.Select(problem => $"{file}: {problem}"));
            return content;
        }
    }

    /// <summary>
    ///     Draws a pilot with <paramref name="skills" />: a name whose family name isn't among <paramref name="taken" /> as
    ///     long as there is one, a face and a habit.
    /// </summary>
    public PilotProfile Draw(SeededRandom random, PilotSkills skills, ICollection<string> taken)
    {
        var (given, family) = Names.Draw(random, taken);
        return new PilotProfile(given, family, random.Range(0, int.MaxValue - 1), random.PickWeighted(Habits.Habits, habit => habit.Weight).Id, skills);
    }

    /// <summary>
    ///     Draws a candidate for hire: a number of points weighed at the contract <paramref name="ceiling" />, spread over the
    ///     skills at random, and the rest as <see cref="Draw" /> does.
    /// </summary>
    public PilotProfile DrawCandidate(SeededRandom random, int ceiling, ICollection<string> taken)
    {
        var weights = Rules.Hire.PointWeightsAt(ceiling);
        var points = random.PickWeighted(Enumerable.Range(1, weights.Count).ToList(), count => weights[count - 1]);
        var skills = PilotSkills.Lowest;
        while (skills.Points < points)
            skills = skills.Raised(random.Pick(Enum.GetValues(typeof(PilotSkill)).Cast<PilotSkill>().Where(skill => skills[skill] < PilotSkills.MaxLevel).ToList()));
        return Draw(random, skills, taken);
    }
}
