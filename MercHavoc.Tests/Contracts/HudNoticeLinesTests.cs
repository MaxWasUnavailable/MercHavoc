using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class HudNoticeLinesTests
{
    private HudNoticeLines _lines = null!;

    [SetUp]
    public void SetUp() => _lines = new HudNoticeLines();

    private string[] Texts() => _lines.Lines.Select(l => l.Text).ToArray();

    [Test]
    public void Show_ALine_GoesOnceItsSecondsArePast()
    {
        _lines.Show("Reinforcements inbound", 10);

        _lines.Expire(10 + HudNoticeLines.ShowSeconds - 0.1);
        Texts().Should().Equal("Reinforcements inbound");
        _lines.Expire(10 + HudNoticeLines.ShowSeconds);
        Texts().Should().BeEmpty();
    }

    [Test]
    public void Hold_ALine_StaysUntilWithdrawn()
    {
        _lines.Hold("Safe to exit mission");

        _lines.Expire(10_000);
        Texts().Should().Equal("Safe to exit mission");
        _lines.Withdraw("Safe to exit mission");
        Texts().Should().BeEmpty();
    }

    [Test]
    public void Show_PastTheMostLines_DropsTheOldestTimedLine()
    {
        _lines.Show("first", 0);
        _lines.Show("second", 1);
        _lines.Show("third", 2);
        _lines.Show("fourth", 3);

        Texts().Should().Equal("second", "third", "fourth");
    }

    [Test]
    public void Show_PastTheMostLines_KeepsAHeldLine()
    {
        _lines.Hold("Safe to exit mission");
        _lines.Show("first", 0);
        _lines.Show("second", 1);
        _lines.Show("third", 2);

        Texts().Should().Equal("Safe to exit mission", "second", "third");
    }

    [Test]
    public void Hold_WithThreeHeldLinesShown_ReplacesTheOldestHeldLine()
    {
        _lines.Hold("first");
        _lines.Hold("second");
        _lines.Hold("third");
        _lines.Hold("fourth");

        Texts().Should().Equal("second", "third", "fourth");
    }

    [Test]
    public void Show_WithThreeHeldLinesShown_ShowsNothingNew()
    {
        _lines.Hold("first");
        _lines.Hold("second");
        _lines.Hold("third");
        _lines.Show("fourth", 0);

        Texts().Should().Equal("first", "second", "third");
    }

    [Test]
    public void Withdraw_ALineNotShown_ChangesNothing()
    {
        _lines.Show("first", 0);

        _lines.Withdraw("Safe to exit mission");

        Texts().Should().Equal("first");
    }
}
