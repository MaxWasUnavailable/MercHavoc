using FluentAssertions;
using MercHavoc.Core.Saves;

namespace MercHavoc.Tests.Saves;

public class OutfitNameTests
{
    [Test]
    public void TryParse_TrimsAndCollapsesWhitespace()
    {
        OutfitName.TryParse("  Iron   Wolves ", out var name).Should().BeTrue();
        name!.Value.Should().Be("Iron Wolves");
    }

    [TestCase(null)]
    [TestCase("   ")]
    [TestCase("A name that is far too long to fit in the slot picker list")]
    public void TryParse_RejectsEmptyOrOverlongNames(string? value)
    {
        OutfitName.TryParse(value, out var name).Should().BeFalse();
        name.Should().BeNull();
    }
}
