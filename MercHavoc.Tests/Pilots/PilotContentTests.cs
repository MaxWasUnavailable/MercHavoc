using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Pilots;

namespace MercHavoc.Tests.Pilots;

public class PilotContentTests
{
    // The errors of the shipped files with one text of a file replaced.
    private static IReadOnlyList<string> Errors(string file, string text, string replacement)
    {
        PilotFixtures.Files[file].Should().Contain(text);
        var files = PilotFixtures.Files.ToDictionary(entry => entry.Key, entry => entry.Key == file ? entry.Value.Replace(text, replacement) : entry.Value);
        var (book, errors) = PilotBook.Parse(files);
        book.Should().BeNull();
        return errors;
    }

    private static int LineOf(string file, string text) => PilotFixtures.Files[file].Split('\n').ToList().FindIndex(line => line.Contains(text)) + 1;

    [Test]
    public void ShippedFiles_AreValid()
    {
        var (book, errors) = PilotBook.Parse(PilotFixtures.Files);

        errors.Should().BeEmpty();
        book!.Rules.GunneryOf(PilotFixtures.Founding).Should().Be(new GunneryLevel(1.2, 0.4, 0.65));
        book.Rules.TextOf(PilotSkill.Piloting, 2).Should().Be("Sidesteps when shot at");
        book.Rules.BaseCrew.Should().Be(new BaseCrew("Base Crew", new PilotSkills(1, 1, 1)));
        book.Names.Given.Should().HaveCount(36);
        book.Names.Family.Should().HaveCount(36);
    }

    [Test]
    public void ShippedGunnery_AimsSteadierReactsFasterAndLeadsNoLessWithEveryLevel()
    {
        var levels = PilotBook.Parse(PilotFixtures.Files).Book!.Rules.Gunnery;

        levels.Select(level => level.Wander).Should().BeInDescendingOrder().And.OnlyHaveUniqueItems();
        levels.Select(level => level.Reaction).Should().BeInDescendingOrder().And.OnlyHaveUniqueItems();
        levels.Select(level => level.Lead).Should().BeInAscendingOrder();
    }

    [TestCase(PilotBook.RulesFileName, "\"wander\": 1.8", "\"wander\": -1", "wander")]
    [TestCase(PilotBook.RulesFileName, "\"wander\": 1.8", "\"wonder\": 1.8", "wonder")]
    [TestCase(PilotBook.RulesFileName, "\"4\": [30, 40, 25, 5]", "\"4\": [30, 40]", "4 weights")]
    [TestCase(PilotBook.RulesFileName, "\"4\": [30, 40, 25, 5]", "\"o'4\": [30, 40, 25, 5]", "isn't a contract ceiling")]
    [TestCase(PilotBook.RulesFileName, "\"wander\": 1.8, ", "", "wander is missing", "\"text\": \"Steadier aim\"")]
    [TestCase(PilotBook.RulesFileName, ", \"lead\": 0.65", "", "lead is missing", "\"text\": \"Leads moving targets\"")]
    [TestCase(PilotBook.RulesFileName, "\"candidates\": 3,", "", "hire.candidates is missing", "\"hire\": {")]
    [TestCase(PilotBook.RulesFileName, "\"completed\": 0.2", "\"completed\": 2", "killed.completed")]
    [TestCase(PilotBook.HabitsFileName, "\"kind\": \"bailOut\"", "\"kind\": \"nap\"", "unknown kind 'nap'")]
    [TestCase(PilotBook.HabitsFileName, "\"killed\": 0.5", "\"killed\": 5", "killed")]
    [TestCase(PilotBook.HabitsFileName, ", \"killed\": 0.5", "", "needs 'killed'", "\"id\": \"gets-out\"")]
    [TestCase(PilotBook.HabitsFileName, ", \"seconds\": 3", "", "needs 'seconds'", "\"id\": \"fires-on\"")]
    [TestCase(PilotBook.HabitsFileName, "\"seconds\": 3", "\"seconds\": 0", "seconds")]
    [TestCase(PilotBook.HabitsFileName, "\"id\": \"gets-out\"", "\"id\": \"follows-fire\"", "more than once")]
    [TestCase(PilotBook.NamesFileName, "\"Hamid\"", "\"ada\"", "more than once")]
    [TestCase(PilotBook.NamesFileName, "\"Ekman\"", "\"<b>Ekman</b>\"", "isn't a name")]
    [TestCase(PilotBook.FacesFileName, "\"mouth\": \"mask\"", "\"mouth\": \"grin\"", "names no part: 'grin'")]
    [TestCase(PilotBook.FacesFileName, "\"id\": \"glasses\", \"top\": 9", "\"id\": \"glasses\", \"top\": 25", "beyond")]
    public void Parse_NamesTheFileAndLineOfAProblem(string file, string text, string replacement, string problem, string? at = null)
    {
        var error = Errors(file, text, replacement).Should().ContainSingle().Which;

        error.Should().StartWith($"{file}: ").And.MatchRegex($"line {LineOf(file, at ?? text)}\\b").And.Contain(problem);
    }

    [Test]
    public void Parse_NamesWhatIsLeftOutAtTheLineOfWhatShouldHaveIt() =>
        Errors(PilotBook.RulesFileName, "\"failed\": 0.4", "").Should().ContainSingle().Which
            .Should().Contain($"line {LineOf(PilotBook.RulesFileName, "\"killed\": {")}: killed.failed");

    [Test]
    public void Parse_ReportsAMissingFile() =>
        PilotBook.Parse(PilotFixtures.Files.Where(file => file.Key != PilotBook.NamesFileName).ToDictionary(file => file.Key, file => file.Value))
            .Errors.Should().Equal("names.json: the file is missing");

    [Test]
    public void Faces_AreTheSameForTheSameNumber_AndDifferBetweenNumbers()
    {
        var faces = PilotFixtures.Book.Faces;

        Pixels(faces.Of(5)).Should().Be(Pixels(FaceBook.Parse(PilotFixtures.Files[PilotBook.FacesFileName]).Faces!.Of(5)));
        Enumerable.Range(0, 200).Select(number => Pixels(faces.Of(number))).Distinct().Should().HaveCountGreaterThan(150).And.NotContain(Pixels(faces.BaseCrew));
    }

    [Test]
    public void Faces_AreMirroredExceptForPartsWithALeft()
    {
        var crew = PilotFixtures.Book.Faces.BaseCrew;

        for (var y = 0; y < PilotFace.Height; y++)
        for (var x = 0; x < PilotFace.Width; x++)
            crew[x, y].Should().Be(crew[PilotFace.Width - 1 - x, y]);
        crew[11, 0].Should().Be(FacePixel.Lit);
        crew[0, 0].Should().Be(FacePixel.Empty);
    }

    private static string Pixels(PilotFace face) => string.Concat(
        from y in Enumerable.Range(0, PilotFace.Height)
        from x in Enumerable.Range(0, PilotFace.Width)
        select (int)face[x, y]);
}
