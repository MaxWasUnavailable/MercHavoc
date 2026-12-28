using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Items;

namespace MercHavoc.Tests.Items;

public class CardKeywordBookTests
{
    private const string Jams = """
        { "id": "jams", "name": "Jams", "value": "{chance}", "tooltip": "Each shot may jam it.", "rows": [ { "name": "Clears", "value": "{clear}" } ] }
        """;

    // The keywords the rules name that a test doesn't write itself, each with a name and a tooltip only.
    private static string File(params string[] keywords)
    {
        var written = keywords.Select(k => k.Split('"')[3]).ToHashSet();
        var rest = CardKeywords.Placeholders.Keys.Where(id => !written.Contains(id)).Select(id => $$"""{ "id": "{{id}}", "name": "{{id}}", "tooltip": "{{id}}." }""");
        return $$"""{ "schemaVersion": 1, "keywords": [ {{string.Join(", ", keywords.Concat(rest))}} ] }""";
    }

    private static CardKeyword Keyword(string id, params (string Name, string Value)[] values) =>
        new(id, values.ToDictionary(v => v.Name, v => v.Value));

    [Test]
    public void Resolve_FillsTheNameValueTooltipAndRows_AndLeavesTheValueEmptyWithoutOne()
    {
        var book = CardKeywordBook.Parse(File(Jams));

        book.Errors.Should().BeEmpty();
        book.Resolve(Keyword("jams", ("chance", "2%"), ("clear", "1.5 s"))).Should().BeEquivalentTo(
            new KeywordText("Jams", "2%", "Each shot may jam it.", [("Clears", "1.5 s")]));
        book.Resolve(new CardKeyword("recharge"))!.Value.Should().BeEmpty();
    }

    [Test]
    public void Resolve_LeavesOutARowWithoutAValue_AndAKeywordWhoseValueHasNone()
    {
        var book = CardKeywordBook.Parse(File(Jams));

        book.Resolve(Keyword("jams", ("chance", "2%")))!.Rows.Should().BeEmpty();
        book.Resolve(Keyword("jams", ("clear", "1.5 s"))).Should().BeNull();
    }

    [Test]
    public void Resolve_FillsPlaceholdersInRowNames()
    {
        var book = CardKeywordBook.Parse(File("""
            { "id": "jams", "name": "Jams", "tooltip": "Jams.", "rows": [ { "name": "Clears in {clear}", "value": "{chance}" } ] }
            """));

        book.Errors.Should().BeEmpty();
        book.Resolve(Keyword("jams", ("chance", "2%"), ("clear", "1.5 s")))!.Rows.Should().Equal(("Clears in 1.5 s", "2%"));
        book.Resolve(Keyword("jams", ("chance", "2%")))!.Rows.Should().BeEmpty();
    }

    [Test]
    public void Parse_RefusesATitle_AndAPlaceholderInAName()
    {
        CardKeywordBook.Parse("""{ "schemaVersion": 1, "keywords": [ { "id": "jams", "name": "Jams", "title": "Jams", "tooltip": "x" } ] }""")
            .Errors.Should().ContainSingle().Which.Should().Contain("title");
        CardKeywordBook.Parse("""{ "schemaVersion": 1, "keywords": [ { "id": "jams", "name": "Jams {chance}", "tooltip": "x" } ] }""")
            .Errors.Should().Contain("keyword 'jams', name: unknown placeholder {chance}");
    }

    [Test]
    public void Parse_LeavesOutKeywordsWithProblems_AndNamesTheMissingOnes()
    {
        var book = CardKeywordBook.Parse("""
            { "schemaVersion": 1, "keywords": [
              { "id": "jams", "name": "Jams", "value": "{odds}", "tooltip": "Jams {" },
              { "id": "jamming", "name": "Jamming", "tooltip": "x" },
              { "id": "autoloader", "name": "Autoloader", "tooltip": "", "rows": [ { "name": "Delay" } ] },
              { "id": "recharge", "name": "Recharge", "tooltip": "Faster." },
              { "id": "recharge", "name": "Recharge", "tooltip": "Faster." }
            ] }
            """);

        book.Errors.Should().Equal(
            "keyword 'jams', value: unknown placeholder {odds}",
            "keyword 'jams', tooltip: a brace isn't matched; braces only enclose placeholders",
            "keyword 'jamming': unknown id; expected unique-per-vehicle, unique-per-mount, autoloader, jams, overheats, recharge, recharge-delay, shield-delay",
            "keyword 'autoloader': the tooltip is missing",
            "keyword 'autoloader', row 1: a row needs a name and a value",
            "keyword 'recharge' is defined twice",
            "no keyword 'unique-per-vehicle'", "no keyword 'unique-per-mount'", "no keyword 'autoloader'", "no keyword 'jams'",
            "no keyword 'overheats'", "no keyword 'recharge-delay'", "no keyword 'shield-delay'");
        book.Resolve(new CardKeyword("recharge"))!.Tooltip.Should().Be("Faster.");
        book.Resolve(Keyword("jams", ("chance", "2%"))).Should().BeNull();
    }

    [Test]
    public void Parse_RefusesAnotherSchemaVersion() =>
        CardKeywordBook.Parse("""{ "schemaVersion": 2, "keywords": [] }""").Errors.Should().Equal("Unsupported keyword file schemaVersion 2; expected 1");

    [Test]
    public void ShippedKeywords_ResolveEveryKeywordTheRulesGive()
    {
        var book = CardKeywordBook.Parse(System.IO.File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "keywords.json")));

        book.Errors.Should().BeEmpty();
        var given = new WeaponAutoloader(0, 3).Keywords
            .Concat(new WeaponFaults(new WeaponJam(2, 1.5), new WeaponHeat(2, 25)).Keywords)
            .Concat(new ModuleSettings(null, null, ModuleUniqueness.PerVehicle).Keywords)
            .Concat(new ModuleSettings(null, null, ModuleUniqueness.PerMount).Keywords)
            .Concat(new[] { CardKeywords.Recharge, CardKeywords.RechargeDelay, CardKeywords.ShieldDelay }.Select(id => new CardKeyword(id)))
            .ToList();
        given.Select(k => k.Id).Should().BeEquivalentTo(CardKeywords.Placeholders.Keys);
        given.Select(book.Resolve).Should().NotContainNulls();
        given.Select(book.Resolve).Select(text => (text!.Name, text.Value)).Should().Equal(("Autoloader", "0 s"), ("Jams", "2%"), ("Overheats", "50 shots"),
            ("Unique", ""), ("Unique", ""), ("Recharge", ""), ("Recharge Delay", ""), ("Shield Delay", ""));
        book.Resolve(given[0])!.Rows.Should().BeEmpty();
        book.Resolve(given[2])!.Rows.Should().Equal(("Cools", "4 s"));
    }
}
