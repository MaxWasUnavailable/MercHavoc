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
    public void TryParse_RejectsIdsThatAreNotASingleSafeFolderName(string? value)
    {
        SlotId.TryParse(value, out var slot).Should().BeFalse();
        slot.Should().BeNull();
    }
}
