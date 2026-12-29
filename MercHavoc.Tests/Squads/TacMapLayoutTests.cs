using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Squads;

namespace MercHavoc.Tests.Squads;

public class TacMapLayoutTests
{
    private const double Legend = 202;

    [Test]
    public void Fit_KeepsEveryMapBetweenTheSquadStripAndTheRadar(
        [Values(350, 550, 700)] double width, [Values(200, 250, 700)] double height, [Values(1728, 1920, 2520)] double screen)
    {
        var fit = TacMapLayout.Fit(width, height, Legend, screen);

        fit.X.Should().BeGreaterThanOrEqualTo(SquadStripLayout.Margin + SquadStripLayout.Width);
        (fit.X + Legend + width * fit.Scale).Should().BeLessThanOrEqualTo(screen - TacMapLayout.RadarSide);
        (fit.Y + TacMapLayout.HeaderHeight + height * fit.Scale).Should().BeLessThanOrEqualTo(TacMapLayout.Bottom);
        fit.Scale.Should().BeInRange(1, TacMapLayout.MostScale);
    }

    [Test]
    public void Fit_DrawsASmallMapNoLargerThanTheMostAndInTheMiddle()
    {
        var fit = TacMapLayout.Fit(350, 200, Legend, 1920);

        fit.Scale.Should().Be(TacMapLayout.MostScale);
        var left = fit.X - (SquadStripLayout.Margin + SquadStripLayout.Width);
        var right = 1920 - TacMapLayout.RadarSide - (fit.X + Legend + 350 * fit.Scale);
        left.Should().BeApproximately(right, TacMapLayout.StripGap);
    }

    [Test]
    public void Fit_GoesAboveTheUsualTopOnlyForAMapTooTallForIt()
    {
        TacMapLayout.Fit(550, 200, Legend, 1920).Y.Should().Be(TacMapLayout.UsualTop);
        TacMapLayout.Fit(400, 400, Legend, 1920).Y.Should().BeApproximately(TacMapLayout.UsualTop, 0.01);
        TacMapLayout.Fit(700, 700, Legend, 1920).Y.Should().BeLessThan(TacMapLayout.UsualTop).And.BeGreaterThan(40, "the contract tab hangs from the top");
    }

    [Test]
    public void Fit_KeepsATallMapClearOfTheCommsBoxWhereTheStripLetsIt()
    {
        var narrow = TacMapLayout.Fit(400, 700, Legend, 1920);
        var wide = TacMapLayout.Fit(700, 700, Legend, 1920);

        (narrow.X + Legend + 400 * narrow.Scale).Should().BeLessThanOrEqualTo(1920 - TacMapLayout.CommsSide);
        wide.X.Should().Be(SquadStripLayout.Margin + SquadStripLayout.Width + TacMapLayout.StripGap);
    }

    [Test]
    public void Rows_AreInTheSectionAtTheLegendsFoot([Values(1, 2, 3)] int units)
    {
        var legend = new ScreenBox(400, 56, Legend, 585);

        var section = TacMapSquadSection.Of(legend, units);

        section.Box.Bottom.Should().Be(legend.Bottom);
        section.Rows.Should().HaveCount(units);
        section.Rows[0].Y.Should().BeGreaterThanOrEqualTo(section.Header.Bottom);
        section.Rows[^1].Bottom.Should().BeLessThanOrEqualTo(section.Box.Bottom);
        section.Rows.Zip(section.Rows.Skip(1)).Should().OnlyContain(pair => pair.First.Bottom <= pair.Second.Y);
    }
}
