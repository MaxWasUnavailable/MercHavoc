using System;
using FluentAssertions;
using MercHavoc.Common.Gui;

namespace MercHavoc.Tests.Gui;

public class SyntheticClicksTests
{
    [SetUp]
    public void Enable()
    {
        SyntheticClicks.Reset();
        SyntheticClicks.Enabled = true;
    }

    [TearDown]
    public void Disable()
    {
        SyntheticClicks.Reset();
        SyntheticClicks.Enabled = false;
    }

    [Test]
    public void Draw_NeverPresses_WithoutAQueuedClick()
    {
        SyntheticClicks.Draw(1, "Accept", true).Should().BeFalse();
    }

    [Test]
    public void Draw_RecordsNothing_WhenDisabled()
    {
        SyntheticClicks.Enabled = false;

        SyntheticClicks.Draw(1, "Accept", true);

        SyntheticClicks.Snapshot(2).Should().BeEmpty();
    }

    [Test]
    public void Queue_PressesTheIndexedButtonOnce()
    {
        DrawFrame(1, "Accept", "Accept", "Accept");
        SyntheticClicks.Queue(2, "Accept", 2);

        var presses = DrawFrame(2, "Accept", "Accept", "Accept");
        var later = DrawFrame(3, "Accept", "Accept", "Accept");

        presses.Should().Equal(false, false, true);
        later.Should().OnlyContain(pressed => !pressed);
    }

    [Test]
    public void Queue_PrefersAnExactLabelOverAPrefix()
    {
        DrawFrame(1, "Close hub", "Close");
        SyntheticClicks.Queue(2, "close", 0);

        DrawFrame(2, "Close hub", "Close").Should().Equal(false, true);
    }

    [Test]
    public void Queue_FallsBackToAPrefix()
    {
        DrawFrame(1, "Buy 1 for 120 Scrip", "Buy 1 for 80 Scrip");
        SyntheticClicks.Queue(2, "Buy 1 for", 1).Should().Be("Buy 1 for 80 Scrip");

        DrawFrame(2, "Buy 1 for 120 Scrip", "Buy 1 for 80 Scrip").Should().Equal(false, true);
    }

    [Test]
    public void Queue_RefusesAMissingOrDisabledButton()
    {
        SyntheticClicks.Draw(1, "Buy", false);

        var missing = () => SyntheticClicks.Queue(2, "Sell", 0);
        var outOfRange = () => SyntheticClicks.Queue(2, "Buy", 1);
        var disabled = () => SyntheticClicks.Queue(2, "Buy", 0);

        missing.Should().Throw<InvalidOperationException>();
        outOfRange.Should().Throw<InvalidOperationException>();
        disabled.Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void Queue_RefusesWhenNothingWasDrawnRecently()
    {
        SyntheticClicks.Draw(1, "Accept", true);

        var act = () => SyntheticClicks.Queue(50, "Accept", 0);

        act.Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void Queue_ExpiresIfTheButtonNeverReappears()
    {
        DrawFrame(1, "Accept");
        SyntheticClicks.Queue(2, "Accept", 0);

        DrawFrame(40, "Other");

        DrawFrame(41, "Accept").Should().Equal(false);
    }

    private static bool[] DrawFrame(int frame, params string[] labels)
    {
        var pressed = new bool[labels.Length];
        for (var i = 0; i < labels.Length; i++)
            pressed[i] = SyntheticClicks.Draw(frame, labels[i], true);
        return pressed;
    }
}
