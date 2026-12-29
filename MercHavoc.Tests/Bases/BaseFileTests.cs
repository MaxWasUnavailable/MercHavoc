using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Tests.Bases;

public class BaseFileTests
{
    [Test]
    public void Parse_ReadsLevelsAndModules()
    {
        var file = BaseFile.Parse(BaseFixtures.File);

        file.Errors.Should().BeEmpty();
        file.Catalog!.Sections.Select(s => s.Id).Should().Equal("catapults", "engineering", "artillery");
        var catapults = file.Catalog.Section("catapults")!;
        catapults.Should().BeEquivalentTo(new { Kind = BaseSectionKind.Levels, RepairPrice = 60, RepairDays = 3 });
        catapults.Start.Should().BeSameAs(catapults.Entry("two"));
        catapults.Entry("three").Should().BeEquivalentTo(new BaseEntry("three", "Three catapults", 300, 6, 30, [new SquadEffect(3)], "wide"));
        catapults.Entry("two").Should().BeEquivalentTo(new BaseEntry("two", "Two catapults", 0, 0, 0, [new SquadEffect(2)], "two"));
        var artillery = file.Catalog.Section("artillery")!;
        artillery.Should().BeEquivalentTo(new { Kind = BaseSectionKind.Modules, RepairPrice = 0, RepairDays = 0 });
        artillery.Start.Should().BeNull();
        artillery.Entry("crane")!.Effects.Should().Equal(new BerthsEffect(3), new SquadEffect(1));
    }

    [Test]
    public void ShippedFile_StartsWithASquadOfTwoAndOneBerth()
    {
        var file = BaseFile.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "base.json")));

        file.Errors.Should().BeEmpty();
        var start = new OutfitBase(file.Catalog!);
        start.SquadLimit.Should().Be(2);
        start.Berths.Should().Be(1);
        start.Intel.Should().Be(0);
        start.UpkeepOn(new CalendarDate(1)).Should().Be(0);
    }

    [Test]
    public void ShippedFile_HasSensorsOfEachLevel()
    {
        var sensors = BaseFile.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "base.json"))).Catalog!.Section("sensors")!;

        sensors.Start.Should().BeNull();
        sensors.Entries.Select(e => e.Id).Should().Equal("one", "two", "three");
        sensors.Entries.SelectMany(e => e.Effects).Should().Equal(new IntelEffect(1), new IntelEffect(2), new IntelEffect(3));
    }

    [TestCase("\"id\": \"artillery\"", "\"id\": \"kitchen\"", "section 'kitchen': there is no such section; expected one of catapults, engineering, artillery, sensors, comms")]
    [TestCase("\"id\": \"artillery\"", "\"id\": \"catapults\"", "section 'catapults': its id is used twice")]
    [TestCase("\"id\": \"artillery\", ", "", "section 3: there is no such section")]
    [TestCase("\"label\": \"Artillery\"", "\"label\": \"\"", "section 'artillery': has no label")]
    [TestCase("\"label\": \"Artillery\"", "\"label\": \"Artillery\", \"lable\": 1", "section 'artillery': Could not find member 'lable'")]
    [TestCase("\"modules\":", "\"levels\": [], \"modules\":", "section 'artillery': needs either levels or modules")]
    [TestCase("\"start\": \"two\"", "\"start\": \"five\"", "section 'catapults': start: there is no entry 'five'")]
    [TestCase("\"repairPrice\": 60", "\"repairPrice\": -1", "section 'catapults': repairPrice can't be negative")]
    [TestCase("\"repairDays\": 3", "\"repairDays\": -1", "section 'catapults': repairDays can't be negative")]
    [TestCase("\"id\": \"three\"", "\"id\": \"two\"", "section 'catapults', entry 'two': its id is used twice")]
    [TestCase("\"id\": \"three\"", "\"id\": \"Three!\"", "section 'catapults', entry 'Three!': the id must be lowercase")]
    [TestCase("\"id\": \"three\", ", "", "section 'catapults', entry 2: the id must be lowercase")]
    [TestCase("\"label\": \"Three catapults\"", "\"label\": null", "section 'catapults', entry 'three': has no label")]
    [TestCase("\"price\": 300", "\"price\": -1", "section 'catapults', entry 'three': price can't be negative")]
    [TestCase("\"price\": 300", "\"price\": \"much\"", "section 'catapults', entry 'three': ")]
    [TestCase("\"installDays\": 6", "\"installDays\": -1", "section 'catapults', entry 'three': installDays can't be negative")]
    [TestCase("\"upkeep\": 30", "\"upkeep\": -1", "section 'catapults', entry 'three': upkeep can't be negative")]
    [TestCase("\"kind\": \"squad\", \"units\": 3", "\"kind\": \"parade\", \"units\": 3", "section 'catapults', entry 'three', effect 1: there is no kind 'parade'")]
    [TestCase("\"kind\": \"squad\", \"units\": 3", "\"units\": 3", "section 'catapults', entry 'three', effect 1: there is no kind ''")]
    [TestCase("\"kind\": \"squad\", \"units\": 3", "\"kind\": \"squad\"", "section 'catapults', entry 'three', effect 1: units must be from 1 to 4")]
    [TestCase("\"kind\": \"squad\", \"units\": 3", "\"kind\": \"squad\", \"units\": 5", "section 'catapults', entry 'three', effect 1: units must be from 1 to 4")]
    [TestCase("\"kind\": \"berths\", \"units\": 2", "\"kind\": \"berths\"", "section 'engineering', entry 'two', effect 1: units must be at least 1")]
    [TestCase("\"kind\": \"squad\", \"units\": 3", "\"kind\": \"squad\", \"units\": 2.5", "section 'catapults', entry 'three', effect 1: ")]
    [TestCase("\"kind\": \"squad\", \"units\": 3", "\"kind\": \"squad\", \"unit\": 3", "section 'catapults', entry 'three', effect 1: Could not find member 'unit'")]
    [TestCase("\"kind\": \"squad\", \"units\": 3", "\"kind\": \"marketOffers\"", "section 'catapults', entry 'three', effect 1: needs at least one of units, weapons, modules, pieces")]
    [TestCase("\"kind\": \"squad\", \"units\": 3", "\"kind\": \"marketOffers\", \"units\": 1, \"weapons\": -1", "section 'catapults', entry 'three', effect 1: weapons can't be negative")]
    [TestCase("\"kind\": \"squad\", \"units\": 3", "\"kind\": \"marketRestock\"", "section 'catapults', entry 'three', effect 1: percent must be from 1 to 99")]
    [TestCase("\"kind\": \"squad\", \"units\": 3", "\"kind\": \"marketRestock\", \"percent\": 100", "section 'catapults', entry 'three', effect 1: percent must be from 1 to 99")]
    [TestCase("\"kind\": \"berths\", \"units\": 3", "\"kind\": \"intel\", \"level\": 4", "section 'artillery', entry 'crane', effect 1: level must be from 1 to 3")]
    [TestCase("\"start\": \"two\", ", "", "the start gives no squad")]
    [TestCase("\"start\": \"one\", ", "", "the start gives no berth")]
    [TestCase("\"schemaVersion\": 1", "\"schemaVersion\": 2", "schemaVersion 2")]
    [TestCase("\"sections\": [", "\"sections\": ", "Invalid base file")]
    public void Parse_ReportsWhatIsWrongBySectionAndEntry(string from, string to, string error)
    {
        BaseFixtures.File.Should().Contain(from);

        var file = BaseFile.Parse(BaseFixtures.File.Replace(from, to));

        file.Catalog.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain(error);
    }

    [TestCase("")]
    [TestCase("[]")]
    public void Parse_RejectsWhatIsntABaseFile(string json) => BaseFile.Parse(json).Errors.Should().ContainSingle();

    [Test]
    public void Effects_HaveALineForThePlayer()
    {
        new SquadEffect(3).Describe().Should().Be("Squad of 3");
        new BerthsEffect(1).Describe().Should().Be("1 berth");
        new BerthsEffect(2).Describe().Should().Be("2 berths");
        new MarketOffersEffect(2, 1, 0, 0).Describe().Should().Be("+3 market offers");
        new MarketOffersEffect(0, 0, 0, 1).Describe().Should().Be("+1 market offer");
        new MarketOffersEffect(1, 1, 0, 0, 1).Describe().Should().Be("+2 market offers, +1 pilot for hire");
        new MarketRestockEffect(20).Describe().Should().Be("Restock 20% sooner");
        new IntelEffect(1).Describe().Should().Be("Rough enemy strength");
        new IntelEffect(2).Describe().Should().Be("Enemy strength and heaviest unit");
        new IntelEffect(3).Describe().Should().Be("Enemy strength, heaviest unit and reinforcements");
    }
}
