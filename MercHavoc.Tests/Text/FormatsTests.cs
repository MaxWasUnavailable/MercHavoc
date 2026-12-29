using FluentAssertions;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;

namespace MercHavoc.Tests.Text;

public class FormatsTests
{
    [TestCase(0, "0 Scrip")]
    [TestCase(21450, "21,450 Scrip")]
    [TestCase(-1250000, "-1,250,000 Scrip")]
    public void Scrip_SeparatesThousands(int amount, string expected) => Formats.Scrip(amount).Should().Be(expected);

    [TestCase(1250, "+1,250")]
    [TestCase(-300, "-300")]
    [TestCase(0, "0")]
    public void Signed_ShowsTheSignOfNonZeroAmounts(int amount, string expected) => Formats.Signed(amount).Should().Be(expected);

    [Test]
    public void Day_CountsOnOverTheMonths() => Formats.Day(new CalendarDate(37)).Should().Be("Day 37");

    [TestCase(1, "MG7")]
    [TestCase(2, "MG7 ×2")]
    [TestCase(0, "MG7 ×0")]
    public void Counted_ShowsTheCountAfterTheNameUnlessItIsOne(int count, string expected) => Formats.Counted("MG7", count).Should().Be(expected);

    [Test]
    public void Share_IsAPartOfASet() => Formats.Share(1, 3).Should().Be("1 of 3");

    [TestCase(0, "0:00")]
    [TestCase(65, "1:05")]
    [TestCase(754, "12:34")]
    public void Clock_ShowsMinutesAndSeconds(int seconds, string expected) => Formats.Clock(seconds).Should().Be(expected);

    [TestCase(1, "1 day")]
    [TestCase(3, "3 days")]
    public void Days_IsPluralised(int days, string expected) => Formats.Days(days).Should().Be(expected);

    [TestCase(5, "today")]
    [TestCase(6, "tomorrow")]
    [TestCase(8, "in 3 days")]
    public void DaysLeft_CountsFromToday(int day, string expected) =>
        Formats.DaysLeft(new CalendarDate(5), new CalendarDate(day)).Should().Be(expected);

    [TestCase(5, "today")]
    [TestCase(4, "yesterday")]
    [TestCase(2, "3 days ago")]
    public void DaysAgo_CountsBackFromToday(int day, string expected) =>
        Formats.DaysAgo(new CalendarDate(5), new CalendarDate(day)).Should().Be(expected);

    [TestCase("left arm destroyed", "Left arm destroyed")]
    [TestCase("", "")]
    public void Capitalised_UpperCasesTheFirstLetter(string text, string expected) => Formats.Capitalised(text).Should().Be(expected);

    [Test]
    public void UnitTitle_OfAPlainUnit_IsItsNumberAndName() =>
        Formats.UnitTitle(Unit("Creaker"), null).Should().Be("#3 Creaker");

    [Test]
    public void UnitTitle_OfAVariantUnit_AddsTheDesignationAndNickname() =>
        Formats.UnitTitle(Unit("Creaker"), Scrapheap).Should().Be("#3 Creaker - Badger S-1 \"Scrapheap\"");

    [Test]
    public void UnitTitle_OfAUnitNamedAfterItsVariant_NamesTheVariantOnce() =>
        Formats.UnitTitle(Unit("Badger S-1 \"Scrapheap\""), Scrapheap).Should().Be("#3 Badger S-1 \"Scrapheap\"");

    [Test]
    public void UnitTitle_OfARenamedUnit_IsItsNicknameAndVariant()
    {
        var unit = Unit("Badger S-1 \"Scrapheap\"");
        unit.Rename("Rust Bucket");
        Formats.UnitTitle(unit, Scrapheap).Should().Be("#3 Rust Bucket - Badger S-1 \"Scrapheap\"");
    }

    [Test]
    public void UnitTileName_IsTheDesignationUntilTheUnitIsRenamed()
    {
        var unit = Unit("Badger S-1 \"Scrapheap\"");
        Formats.UnitTileName(unit, Scrapheap).Should().Be("Badger S-1");
        Formats.UnitTileName(unit, null).Should().Be("Badger S-1 \"Scrapheap\"", "its variant isn't known");

        unit.Rename("Rust Bucket");
        Formats.UnitTileName(unit, Scrapheap).Should().Be("Rust Bucket");
    }

    [Test]
    public void UnitTileName_OfAUnitWithANameOfItsOwn_IsThatName() => Formats.UnitTileName(Unit("Creaker"), Scrapheap).Should().Be("Creaker");

    [TestCase("#1 Creaker", 10, "#1 Creaker")]
    [TestCase("#1 Rust Bucket", 11, "#1 Rust...")]
    [TestCase("#1 Rust Bucket", 2, "...")]
    public void Cut_KeepsTheStartThatFits(string text, int length, string cut) => Formats.Cut(text, part => part.Length <= length).Should().Be(cut);

    [TestCase(11, "#12 Rust...")]
    [TestCase(4, "#12")]
    [TestCase(0, "#12")]
    public void Cut_NeverCutsWhatIsKept(int length, string cut) => Formats.Cut("#12 Rust Bucket", part => part.Length <= length, "#12").Should().Be(cut);

    private static readonly Variant Scrapheap =new("badger-s1", "Badger S-1", "Scrapheap", "chassis", UnitLoadout.Empty, [VariantAvailability.Market]);

    private static UnitInstance Unit(string name) => new(3, name, "chassis", 1, UnitLoadout.Empty, variant: Scrapheap.Id);
}
