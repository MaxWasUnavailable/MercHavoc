using FluentAssertions;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;

namespace MercHavoc.Tests.Reputations;

public class HostilitiesTests
{
    [TestCase(Hostility.None, null, StatusTone.Normal)]
    [TestCase(Hostility.Reinforcements, "Reinforced", StatusTone.Warning)]
    [TestCase(Hostility.KillSquad, "Kill squad", StatusTone.Alert)]
    public void LabelAndTone_FollowTheHostility(Hostility hostility, string? label, StatusTone tone)
    {
        Hostilities.Label(hostility).Should().Be(label);
        Hostilities.Tone(hostility).Should().Be(tone);
    }
}
