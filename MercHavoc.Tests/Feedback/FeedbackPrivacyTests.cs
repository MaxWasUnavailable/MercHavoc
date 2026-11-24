using System;
using FluentAssertions;
using MercHavoc.Core.Feedback;

namespace MercHavoc.Tests.Feedback;

/// <summary>What a report never holds, whatever text content or the game hands it.</summary>
public class FeedbackPrivacyTests
{
    // Each hostile text, made up, with the part that must not get through.
    [TestCase(@"C:\Users\jane\AppData\LocalLow\save.json", "jane")] // pii-scan: allow
    [TestCase(@"Mods in D:/Games/My Stuff/jane/Mods/x.json", "jane")] // pii-scan: allow
    [TestCase("C:/jane", "jane")] // pii-scan: allow
    [TestCase(@"\\nas\jane\mods", "jane")]
    [TestCase("file:///C:/Users/jane/mods", "jane")] // pii-scan: allow
    [TestCase("/home/jane/mods/x.json", "jane")] // pii-scan: allow
    [TestCase("~/jane", "jane")]
    [TestCase("%USERPROFILE%/jane", "jane")]
    [TestCase(@"plugins\jane\variants", "jane")]
    [TestCase("mod by jane.x+y@example.co.uk", "jane")] // pii-scan: allow
    [TestCase("mod by jane.x+y@example.co.uk", "example")] // pii-scan: allow
    [TestCase("owner jane@localhost", "jane")]
    [TestCase("owner 76561198012345678", "76561198012345678")]
    [TestCase("owner STEAM_0:1:26039975", "26039975")]
    [TestCase("owner [U:1:52079951]", "52079951")]
    [TestCase("made by JDoe on this machine", "JDoe")]
    [TestCase("made on desktop-42", "desktop-42")]
    [TestCase("ok\n[Error  :MercHavoc] NullReferenceException at Foo.Bar", "NullReferenceException")]
    [TestCase("ok\r[Info] Save1 loaded", "Save1")]
    [TestCase("ok\v[Info] Save1 loaded", "Save1")]
    [TestCase("ok\f[Info] Save1 loaded", "Save1")]
    [TestCase("ok\u0085[Info] Save1 loaded", "Save1")]
    [TestCase("ok\u2028[Info] Save1 loaded", "Save1")]
    public void Write_LeavesOutWhatContentAndTheGameLeak(string hostile, string secret)
    {
        var report = FeedbackReport.Write(FeedbackFixtures.Hostile(hostile));

        report.Should().NotContainEquivalentOf(secret);
        FeedbackFixtures.Data(report)["units"]!.Should().ContainSingle();
    }

    [TestCase("Janeway")]
    [TestCase("Trojane")]
    public void Write_KeepsAWordThatHoldsAnIdentity(string name) =>
        FeedbackReport.Write(FeedbackFixtures.Hostile(name) with { Identities = ["jane"] }).Should().Contain($"  1x {name}\n");

    [Test]
    public void Write_CutsTextOfContentShort() =>
        FeedbackReport.Write(FeedbackFixtures.Hostile(new string('x', 5000))).Should().NotContain(new string('x', 200));

    [Test]
    public void Write_KeepsWhatThePlayerWroteAndNamed()
    {
        var outfit = FeedbackFixtures.Outfit();
        var input = FeedbackFixtures.Input("I am jdoe,\r\nmail jdoe@example.com or see C:\\Users\\jdoe.\r\n", outfit with { Name = "jdoe's <b>Own</b>\n" }); // pii-scan: allow

        FeedbackReport.Write(input).Should()
            .Contain("\n\nI am jdoe,\nmail jdoe@example.com or see C:\\Users\\jdoe.\n\nVersion\n") // pii-scan: allow
            .And.Contain("  jdoe's <b>Own</b>, scenario sight-unseen\n");
    }

    [TestCase("Badger S-1 \"Scrapheap\"")]
    [TestCase("Reinf. Structure I (+10%)")]
    [TestCase("item:mg7-scrap-built")]
    [TestCase("4f2c19aa-83b1-4d2e-9f10-76561198aa01")]
    [TestCase("AC-20/HB 50/50")]
    [TestCase("0.4.1.0")]
    public void Write_KeepsTheNamesOfContent(string name) =>
        FeedbackReport.Write(FeedbackFixtures.Hostile(name)).Should().Contain($"  1x {name}\n");

    [Test]
    public void Write_LeavesAnIdentityUnderThreeLettersAlone()
    {
        var input = FeedbackFixtures.Hostile("MG 7 a") with { Identities = ["a", " "] };

        FeedbackReport.Write(input).Should().Contain("  1x MG 7 a\n");
    }

    [Test]
    public void Write_TakesNothingFromTheLedgersTextsAndTheBoard()
    {
        var report = FeedbackReport.Write(FeedbackFixtures.Input(outfit: FeedbackFixtures.Outfit()));

        report.Should().NotContain("Pothole").And.NotContain("Starting funds");
    }
}
