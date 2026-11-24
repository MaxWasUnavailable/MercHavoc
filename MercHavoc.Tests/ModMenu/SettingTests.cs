using System;
using System.IO;
using BepInEx.Configuration;
using FluentAssertions;
using MercHavoc.ModMenu.Model;

namespace MercHavoc.Tests.ModMenu;

public sealed class SettingTests
{
    private enum Mode
    {
        Slow,
        Fast
    }

    [Flags]
    private enum Sides
    {
        None = 0,
        Left = 1,
        Right = 2
    }

    private sealed class ConfigurationManagerAttributes
    {
        public bool? Browsable;
        public bool? IsAdvanced;
        public int? Order;
        public string? DispName;

        public bool? NotInGame { get; set; }

        public bool? ReadOnly => throw new InvalidOperationException();
    }

    private ErrorLog _log = null!;

    [SetUp]
    public void SetUp() => _log = new ErrorLog();

    private Setting Of<T>(T value, AcceptableValueBase? acceptable = null, params object[] tags) =>
        new(TestConfig.New().Bind("Section", "Key", value, new ConfigDescription("What it does", acceptable, tags)), _log);

    [Test]
    public void IsEditedByItsType()
    {
        Of(true).Kind.Should().Be(SettingKind.Toggle);
        Of(Mode.Fast).Kind.Should().Be(SettingKind.Choice);
        Of(Sides.Left).Kind.Should().Be(SettingKind.Field);
        Of("a", new AcceptableValueList<string>("a", "b")).Kind.Should().Be(SettingKind.Choice);
        Of(5, new AcceptableValueRange<int>(0, 10)).Kind.Should().Be(SettingKind.Slider);
        Of(5).Kind.Should().Be(SettingKind.Field);
        Of("text").Kind.Should().Be(SettingKind.Field);
    }

    [Test]
    public void ATextIsParsedSavedAndRaised()
    {
        var config = TestConfig.New();
        var entry = config.Bind("Section", "Speed", 1.5f);
        var raised = 0;
        entry.SettingChanged += (_, _) => raised++;

        new Setting(entry, _log).Set("2,25").Should().BeNull(string.Join("\n", _log.Errors));

        entry.Value.Should().Be(2.25f);
        raised.Should().Be(1);
        TestConfig.Open(config.ConfigFilePath).Bind("Section", "Speed", 1.5f).Value.Should().Be(2.25f);
    }

    [TestCase("fast", "Not a whole number")]
    [TestCase("1.5", "Not a whole number")]
    [TestCase("", "Not a whole number")]
    [TestCase("11", "0 to 10")]
    [TestCase("99999999999", "Too large")]
    public void AnInvalidNumberKeepsTheValue(string text, string problem)
    {
        var setting = Of(5, new AcceptableValueRange<int>(0, 10));

        setting.Set(text).Should().Be(problem);

        setting.Text.Should().Be("5");
    }

    [Test]
    public void AnInvalidFractionKeepsTheValue()
    {
        var setting = Of(0.5f);

        setting.Set("1,000.5").Should().Be("Not a number");
        setting.Set("NaN").Should().Be("Not a number");
        setting.Set("1e60").Should().Be("Too large");

        setting.Text.Should().Be("0.5");
    }

    [Test]
    public void OtherTypesAreSetByTheirSerializedText()
    {
        var setting = Of(Sides.Left);

        setting.Set("Left, Right").Should().BeNull();
        setting.Text.Should().Be("Left, Right");
        setting.Set("Up").Should().Be("Not a value");
        setting.Text.Should().Be("Left, Right");
    }

    [Test]
    public void ATextIsEditedAsItIsUnlessItHasControlCharacters()
    {
        var plain = Of("mods/one");
        plain.Text.Should().Be("mods/one");
        plain.Set("mods/two");
        plain.Text.Should().Be("mods/two");

        var lines = Of("one\ntwo");
        lines.Text.Should().Be(@"one\ntwo");
        lines.Set(@"one\nthree");
        lines.Text.Should().Be(@"one\nthree");
    }

    [TestCase(@"mods\two")]
    [TestCase(" spaced ")]
    public void ATextTheFileWouldNotGiveBackIsRefused(string text)
    {
        var setting = Of("hello");

        setting.Set(text).Should().Be("Can't be saved");

        setting.Text.Should().Be("hello");
    }

    [Test]
    public void AnEnumValueWithoutANameIsOneMoreChoice()
    {
        var setting = Of((Mode)7);

        setting.ChoiceLabels.Should().Equal("Slow", "Fast", "7");
        setting.Choice.Should().Be(2);
    }

    [Test]
    public void AcceptableValuesThatThrowRefuseTheValue()
    {
        var list = new EmptiedList();
        var setting = Of("b", list);
        list.Emptied = true;

        setting.IsDefault.Should().BeTrue();
        setting.Set("a").Should().Be("Not allowed");
        setting.SetChoice(0).Should().Be("Couldn't set; see the log");
        setting.Text.Should().Be("b");
    }

    [Test]
    public void AChoiceIsPickedByItsPlace()
    {
        var setting = Of(Mode.Slow);
        setting.ChoiceLabels.Should().Equal("Slow", "Fast");

        setting.SetChoice(1);

        setting.Choice.Should().Be(1);
        setting.Text.Should().Be("Fast");
        Of("", new AcceptableValueList<string>("", "b")).ChoiceLabels.Should().Equal("(empty)", "b");
    }

    [Test]
    public void ResetsToTheDefault()
    {
        var setting = Of(true);
        setting.SetOn(false);
        setting.IsDefault.Should().BeFalse();

        setting.Reset().Should().BeNull();

        setting.IsOn.Should().BeTrue();
        setting.IsDefault.Should().BeTrue();
        setting.DefaultLabel.Should().Be("On");
    }

    [Test]
    public void AValueThatCannotBeSavedIsReported()
    {
        var config = TestConfig.New();
        var setting = new Setting(config.Bind("Section", "Key", 1), _log);
        using (File.Open(config.ConfigFilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            setting.Set("2").Should().Be("Couldn't save; see the log");

        setting.Text.Should().Be("1");
        _log.Errors.Should().ContainSingle();
    }

    [Test]
    public void ReadsItsTags()
    {
        var plain = Of(1);
        plain.Tags.Should().BeEquivalentTo(new { IsHidden = false, IsAdvanced = false, IsReadOnly = false, NotInGame = false, Order = 0 });
        plain.Name.Should().Be("Key");

        Of(1, null, "Advanced", "NotInGame").Tags.Should().BeEquivalentTo(new { IsAdvanced = true, NotInGame = true });
        Of(1, null, "Hidden").Tags.IsHidden.Should().BeTrue();

        var convention = Of(1, null, new ConfigurationManagerAttributes { Browsable = false, IsAdvanced = true, Order = 3, DispName = "Shown", NotInGame = true });
        convention.Tags.Should().BeEquivalentTo(new { IsHidden = true, IsAdvanced = true, NotInGame = true, Order = 3 });
        convention.Name.Should().Be("Shown");
    }

    [Test]
    public void CanBeLimitedToTheTitleScreenOrToReading()
    {
        var limited = Of(1, null, "NotInGame");
        limited.CanChange(false).Should().BeTrue();
        limited.CanChange(true).Should().BeFalse();
        Of(1, null, "ReadOnly").CanChange(false).Should().BeFalse();
    }

    [Test]
    public void ASliderStopsAtRoundNumbersInItsRange()
    {
        var fraction = new SettingRange(0.1f, 0.7f, false);
        fraction.Snap(0.4567).Should().Be("0.457");
        fraction.Snap(5).Should().Be("0.7");
        fraction.Snap(0.1f).Should().Be("0.1");
        var exact = new SettingRange(0.1234561, 0.9876549, false);
        exact.Snap((float)0.1234561).Should().Be("0.1234561");
        exact.Snap((float)0.9876549).Should().Be("0.9876549");
        new SettingRange(0d, 1e-7, false).Snap(5e-8).Should().Be("0.00000005");
        new SettingRange(0L, long.MaxValue, true).Snap(long.MaxValue).Should().Be("9223372036854775807");
        new SettingRange(-10, 10, true).Snap(-0.2).Should().Be("0");
        new SettingRange(0, 250, true).Snap(12.6).Should().Be("13");
        new SettingRange(int.MinValue, int.MaxValue, true).Snap(1e12).Should().Be("2147483647");
    }
}
