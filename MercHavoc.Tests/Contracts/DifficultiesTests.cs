using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Tests.Contracts;

public class DifficultiesTests
{
    [TestCase(1, "D1", StatusTone.Good)]
    [TestCase(2, "D2", StatusTone.Good)]
    [TestCase(3, "D3", StatusTone.Normal)]
    [TestCase(4, "D4", StatusTone.Normal)]
    [TestCase(5, "D5", StatusTone.Warning)]
    [TestCase(6, "D6", StatusTone.Warning)]
    [TestCase(7, "D7", StatusTone.Alert)]
    public void LabelAndTone_FollowTheDifficulty(int difficulty, string label, StatusTone tone)
    {
        Difficulties.Label(difficulty).Should().Be(label);
        Difficulties.Tone(difficulty).Should().Be(tone);
    }
}
