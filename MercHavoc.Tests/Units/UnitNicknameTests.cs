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

    [TestCase("Rust Bucket Prime X\U0001F525", "Rust Bucket Prime X")]
    [TestCase("Rust Bucket Primer \U0001F525", "Rust Bucket Primer")]
    [TestCase("Rust Bucket Primer\U0001F525", "Rust Bucket Primer\U0001F525")]
    public void Normalize_NeverSplitsASurrogatePair(string text, string expected) =>
        UnitNickname.Normalize(text, Default).Should().Be(expected);

    // A lone surrogate can't pass through an attribute, which stores its strings as UTF-8.
    [Test]
    public void Normalize_DropsALoneSurrogate() =>
        UnitNickname.Normalize("Rust Bucket Prime X\uD83D", Default).Should().Be("Rust Bucket Prime X");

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
