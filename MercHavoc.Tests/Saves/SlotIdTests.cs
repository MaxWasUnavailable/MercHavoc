using FluentAssertions;
using MercHavoc.Core.Saves;

namespace MercHavoc.Tests.Saves;

public class SlotIdTests
{
    [TestCase("slot-1")]
    [TestCase("Iron_Wolves2")]
    public void TryParse_AcceptsFolderSafeIds(string value)
    {
        SlotId.TryParse(value, out var slot).Should().BeTrue();
        slot!.Value.Should().Be(value);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("..")]
    [TestCase("a/b")]
    [TestCase(@"a\b")]
    [TestCase("my slot")]
    [TestCase("con")]
    [TestCase("LPT1")]
    public void TryParse_RejectsIdsThatAreNotASingleSafeFolderName(string? value)
    {
        SlotId.TryParse(value, out var slot).Should().BeFalse();
        slot.Should().BeNull();
    }

    [Test]
    public void ForName_DerivesAFolderSafeIdFromTheCompanyName()
    {
        SlotId.ForName(Name("Iron Wolves #2!"), []).Value.Should().Be("Iron-Wolves-2");
    }

    [Test]
    public void ForName_AddsASuffixWhenTheIdIsTakenIgnoringCase()
    {
        var taken = new[] { Id("iron-wolves"), Id("Iron-Wolves-2") };

        SlotId.ForName(Name("Iron Wolves"), taken).Value.Should().Be("Iron-Wolves-3");
    }

    [TestCase("ÆØÅ")]
    [TestCase("Con")]
    public void ForName_FallsBackToAValidIdWhenTheNameYieldsNone(string companyName)
    {
        SlotId.TryParse(SlotId.ForName(Name(companyName), []).Value, out _).Should().BeTrue();
    }

    private static CompanyName Name(string value)
    {
        CompanyName.TryParse(value, out var name).Should().BeTrue();
        return name!;
    }

    private static SlotId Id(string value)
    {
        SlotId.TryParse(value, out var slot).Should().BeTrue();
        return slot!;
    }
}
