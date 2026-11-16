using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.ReleaseNotes;

namespace MercHavoc.Tests.ReleaseNotes;

public class ReleaseNotesFileTests
{
    private const string File = """
        {
          // Comments are allowed.
          "schemaVersion": 1,
          "releases": [
            { "version": "0.3.0", "date": "unreleased", "highlights": [ "Pilots" ], "general": [ "Bug fixes" ] },
            { "version": "0.2.0", "date": "2026-12-01", "highlights": [ "Operations", "Base walker" ] },
            { "version": "0.1.0", "date": "2026-11-20", "general": [ "Performance improvements" ] }
          ]
        }
        """;

    [Test]
    public void Parse_ReadsReleasesInFileOrder()
    {
        var file = ReleaseNotesFile.Parse(File);

        file.Errors.Should().BeEmpty();
        var releases = file.History!.Releases;
        releases.Select(r => r.Version).Should().Equal("0.3.0", "0.2.0", "0.1.0");
        releases[0].Should().BeEquivalentTo(new { Date = "unreleased", Unreleased = true, Highlights = new[] { "Pilots" }, General = new[] { "Bug fixes" } });
        releases[1].General.Should().BeEmpty();
        releases[2].Highlights.Should().BeEmpty();
    }

    [Test]
    public void StartingWith_PutsTheGivenVersionFirstAndKeepsTheRestInOrder() =>
        ReleaseNotesFile.Parse(File).History!.StartingWith("0.2.0").Select(r => r.Version).Should().Equal("0.2.0", "0.3.0", "0.1.0");

    [Test]
    public void StartingWith_AnUnknownVersionKeepsFileOrder() =>
        ReleaseNotesFile.Parse(File).History!.StartingWith("9.9.9").Select(r => r.Version).Should().Equal("0.3.0", "0.2.0", "0.1.0");

    [TestCase("""{ "version": "", "date": "unreleased", "general": [ "x" ] }""", "version")]
    [TestCase("""{ "version": "0.1.0", "date": "soon", "general": [ "x" ] }""", "date")]
    [TestCase("""{ "version": "0.1.0", "date": "unreleased" }""", "no notes")]
    [TestCase("""{ "version": "0.1.0", "date": "unreleased", "general": [ " " ] }""", "blank")]
    [TestCase("""{ "version": "0.1.0", "date": "unreleased", "general": [ "x" ] }, { "version": "0.1.0", "date": "unreleased", "general": [ "x" ] }""", "more than once")]
    public void Parse_RejectsBadReleases(string releases, string error)
    {
        var file = ReleaseNotesFile.Parse($$"""{ "schemaVersion": 1, "releases": [ {{releases}} ] }""");

        file.History.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain(error);
    }

    [TestCase("not json", "Invalid")]
    [TestCase("""{ "schemaVersion": 2, "releases": [] }""", "schemaVersion")]
    [TestCase("""{ "schemaVersion": 1 }""", "no releases")]
    [TestCase("""{ "schemaVersion": 1, "releases": [], "extra": 1 }""", "Invalid")]
    public void Parse_RejectsBadFiles(string json, string error) =>
        ReleaseNotesFile.Parse(json).Errors.Should().ContainSingle().Which.Should().Contain(error);

    [Test]
    public void ShippedFile_IsValidAndCoversThePluginVersion()
    {
        var file = ReleaseNotesFile.Parse(System.IO.File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "release-notes.json")));

        file.Errors.Should().BeEmpty();
        file.History!.Releases[0].Version.Should().Be(PluginVersion());
    }

    // The plugin's <Version>, read from its project file.
    private static string PluginVersion()
    {
        var project = System.IO.File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "MercHavoc.Plugin.csproj"));
        var start = project.IndexOf("<Version>", System.StringComparison.Ordinal) + "<Version>".Length;
        return project.Substring(start, project.IndexOf("</Version>", start, System.StringComparison.Ordinal) - start);
    }
}
