using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ContractClockTests
{
    [TestCase(892.7f, "14:52")]
    [TestCase(65f, "1:05")]
    [TestCase(0f, "0:00")]
    [TestCase(4500f, "75:00")]
    public void Read_ShowsMinutesAndSeconds(float seconds, string text)
    {
        ContractClock.Read(seconds).Text.Should().Be(text);
    }

    [TestCase(120f, TimeUrgency.Normal)]
    [TestCase(119.9f, TimeUrgency.Low)]
    [TestCase(30f, TimeUrgency.Low)]
    [TestCase(29.9f, TimeUrgency.Critical)]
    [TestCase(0f, TimeUrgency.Critical)]
    public void Read_RaisesTheUrgencyInTheLastMinutes(float seconds, TimeUrgency urgency)
    {
        ContractClock.Read(seconds).Urgency.Should().Be(urgency);
    }
}
