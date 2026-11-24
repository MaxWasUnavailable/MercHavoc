using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using FluentAssertions;
using MercHavoc.Common.Plugins;
using MercHavoc.ModMenu.Model;

namespace MercHavoc.Tests.ModMenu;

public sealed class ModsTests
{
    private ErrorLog _log = null!;

    [SetUp]
    public void SetUp() => _log = new ErrorLog();

    [Test]
    public void ListsModsByNameAndFindsThemByNameOrGuid()
    {
        var mods = Mod.List([
            new InstalledPlugin("z.beta", "beta", "1.0.0", true, null),
            new InstalledPlugin("y.alpha", "Alpha", "2.0.0", true, null),
            new InstalledPlugin(null, "Gone", "0.1.0", false, "Could not load it")
        ]);

        mods.Select(mod => (mod.Name, mod.Failed)).Should().Equal(("Alpha", false), ("beta", false), ("Gone", true));
        mods.Where(mod => mod.Matches("Z.B")).Select(mod => mod.Name).Should().Equal("beta");
        mods.Where(mod => mod.Matches(" gon ")).Select(mod => mod.Name).Should().Equal("Gone");
        mods.Where(mod => mod.Matches("")).Should().HaveCount(3);
    }

    [Test]
    public void TextsOfModsAreCutToPlainLines()
    {
        PlainText.Line(" one\r\n\ttwo\u0007 ").Should().Be("one two");
        PlainText.Line(new string('a', 100), 10).Should().Be("aaaaaaa...");
        PlainText.Block("a\n\n b \nc\nd", 100, 3).Should().Be("a\nb\nc");
        PlainText.Line(null).Should().BeEmpty();
    }

    [Test]
    public void SettingsAreGroupedOrderedAndFiltered()
    {
        var config = TestConfig.New();
        config.Bind("B", "Second", 1);
        config.Bind("B", "First", 1, new ConfigDescription("", null, new { Unrelated = true }, new ConfigurationManagerAttributes { Order = 1 }));
        config.Bind("A", "Developer", 1, new ConfigDescription("", null, "Advanced"));
        config.Bind("A", "Internal", 1, new ConfigDescription("", null, "Hidden"));
        var settings = ModSettings.Of(config, _log);

        Names(settings, false).Should().Equal("B: First, Second");
        Names(settings, true).Should().Equal("B: First, Second", "A: Developer");
        ModSettings.Of(null, _log).Sections(true).Should().BeEmpty();
    }

    [Test]
    public void ResettingAModLeavesWhatIsNotShownOrCannotBeChanged()
    {
        var config = TestConfig.New();
        var plain = config.Bind("A", "Plain", 1);
        var advanced = config.Bind("A", "Developer", 1, new ConfigDescription("", null, "Advanced"));
        var limited = config.Bind("A", "Limited", 1, new ConfigDescription("", null, "NotInGame"));
        plain.Value = advanced.Value = limited.Value = 2;

        ModSettings.Of(config, _log).Reset(false, true).Should().BeNull();

        new[] { plain.Value, advanced.Value, limited.Value }.Should().Equal(1, 2, 2);
    }

    [Test]
    public void ASwitchLoadsUnloadsAndIsKeptForTheNextStart()
    {
        var config = TestConfig.New();
        var calls = new List<string>();
        var first = new ModSwitches(config, _log).Register("a.mod", () => calls.Add("load"), () => calls.Add("unload"), true);
        first.IsOn.Should().BeTrue();
        calls.Should().BeEmpty();

        first.Set(false).Should().BeNull();
        first.Set(false).Should().BeNull();

        calls.Should().Equal("unload");
        var next = new ModSwitches(TestConfig.Open(config.ConfigFilePath), _log);
        next.Register("a.mod", () => calls.Add("load"), () => { }, true).IsOn.Should().BeFalse();
        next.Find("a.mod")!.Set(true);
        calls.Should().Equal("unload", "load");
        next.Find("b.mod").Should().BeNull();
    }

    [Test]
    public void ASwitchWhoseModFailsKeepsTheChoiceForTheNextStartAndCallsNothingMore()
    {
        var loads = 0;
        var @switch = new ModSwitches(TestConfig.New(), _log).Register("a.mod", () => loads++, () => throw new InvalidOperationException(), true);

        @switch.Set(false);

        (@switch.IsOn, @switch.NeedsRestart).Should().Be((false, true));
        _log.Errors.Should().ContainSingle();
        @switch.Set(true);
        (@switch.IsOn, @switch.NeedsRestart, loads).Should().Be((true, true, 0));
    }

    [Test]
    public void ASwitchThatCannotBeSavedStaysAsItIs()
    {
        var calls = new List<string>();
        var config = TestConfig.New();
        config.Save();
        var file = new FileInfo(config.ConfigFilePath) { IsReadOnly = true };
        try
        {
            var @switch = new ModSwitches(config, _log).Register("a.mod", () => calls.Add("load"), () => calls.Add("unload"), true);
            @switch.IsOn.Should().BeTrue();

            @switch.Set(false).Should().Be("Couldn't save; see the log");

            @switch.IsOn.Should().BeTrue();
            file.IsReadOnly = false;
            @switch.Set(true);
            calls.Should().BeEmpty();
            @switch.Set(false).Should().BeNull();
            calls.Should().Equal("unload");
        }
        finally
        {
            file.IsReadOnly = false;
        }
    }

    [Test]
    public void ASwitchKeepsItsStateFromAFileThatCannotBeWritten()
    {
        var config = TestConfig.New();
        new ModSwitches(config, _log).Register("a.mod", () => { }, () => { }, true).Set(false);
        var file = new FileInfo(config.ConfigFilePath) { IsReadOnly = true };
        try
        {
            new ModSwitches(TestConfig.Open(config.ConfigFilePath), _log).Register("a.mod", () => { }, () => { }, true).IsOn.Should().BeFalse();
        }
        finally
        {
            file.IsReadOnly = false;
        }
    }

    [Test]
    public void ResettingAModGoesOnAfterASettingThatThrows()
    {
        var config = TestConfig.New();
        var list = new EmptiedList();
        var broken = config.Bind("A", "Broken", "a", new ConfigDescription("", list));
        var plain = config.Bind("A", "Plain", 1);
        broken.Value = "b";
        plain.Value = 2;
        list.Emptied = true;

        ModSettings.Of(config, _log).Reset(true, false).Should().Be("Couldn't set; see the log");

        (broken.Value, plain.Value).Should().Be(("b", 1));
    }

    [Test]
    public void ASwitchCanBeLimitedToTheTitleScreen()
    {
        var @switch = new ModSwitches(TestConfig.New(), _log).Register("a.mod", () => { }, () => { }, false);

        (@switch.CanChange(false), @switch.CanChange(true)).Should().Be((true, false));
    }

    [Test]
    public void AKeyIsTakenAsItIsPressed()
    {
        var capture = new KeyCapture(false);

        capture.Next([], [], []).Should().BeNull();
        capture.Next(["LeftShift"], ["LeftShift"], []).Should().Be("LeftShift");
    }

    [Test]
    public void AShortcutIsTakenWithItsModifiers()
    {
        var capture = new KeyCapture(true);

        capture.Next(["LeftControl"], ["LeftControl"], []).Should().BeNull();
        capture.Next([], ["LeftControl"], []).Should().BeNull();
        capture.Next(["K"], ["LeftControl", "K", "A"], []).Should().Be("K + LeftControl");
    }

    [Test]
    public void AModifierReleasedAloneIsAShortcut()
    {
        var capture = new KeyCapture(true);

        capture.Next([], [], ["RightAlt"]).Should().BeNull("it was held before");
        capture.Next(["LeftAlt"], ["LeftAlt"], []).Should().BeNull();
        capture.Next([], [], ["LeftAlt"]).Should().Be("LeftAlt");
    }

    private static IEnumerable<string> Names(ModSettings settings, bool advanced) =>
        settings.Sections(advanced).Select(section => $"{section.Name}: {string.Join(", ", section.Settings.Select(setting => setting.Name))}");

    private sealed class ConfigurationManagerAttributes
    {
        public int? Order;
    }
}
