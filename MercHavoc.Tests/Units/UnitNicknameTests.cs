using FluentAssertions;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Units;

public class UnitNicknameTests
{
    private const string Default = "Badger S-1 \"Scrapheap\"";

    [Test]
    public void Normalize_TrimsAndCollapsesWhitespace() =>
        UnitNickname.Normalize("  Old   Faithful ", Default).Should().Be("Old Faithful");

    [Test]
    public void Normalize_CutsALongNameToTheCap() =>
        UnitNickname.Normalize("Ironclad Bastion of the Southern Dunes", Default).Should().Be("Ironclad Bastion of");

    [Test]
    public void Normalize_DropsMarkupAndControlCharacters() =>
        UnitNickname.Normalize("<b>Rust\tBucket</b>\a", Default).Should().Be("bRust Bucket/b");

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("<>")]
    [TestCase(Default)]
    public void Normalize_EmptyOrTheDefaultNameIsNoNickname(string? text) =>
        UnitNickname.Normalize(text, Default).Should().BeNull();
}
