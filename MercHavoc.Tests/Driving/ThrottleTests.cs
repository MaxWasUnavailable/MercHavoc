using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class ThrottleTests
{
    [TestCase(0.25f, false, 0.25f)]
    [TestCase(0.25f, true, 0.5f)]
    [TestCase(1.5f, false, 1f)]
    [TestCase(1.5f, true, 1f)]
    [TestCase(0f, true, 0f)]
    [TestCase(-1f, false, 0f)]
    public void Input_DrivesAtTheSpeed_WhateverTheEngineMakesOfIt(float speed, bool squared, float input)
    {
        Throttle.Input(speed, squared).Should().Be(input);
    }
}
