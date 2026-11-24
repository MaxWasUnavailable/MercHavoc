using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using MercHavoc.Common.Logging;

namespace MercHavoc.Tests.ModMenu;

/// <summary>BepInEx config files in a folder of their own, removed after the tests.</summary>
[SetUpFixture]
public sealed class TestConfig
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "MercHavoc.Tests", Guid.NewGuid().ToString("N"));
    private static int _files;

    [OneTimeSetUp]
    public void SetUp()
    {
        // BepInEx makes its own config file as the config system is first used; outside the game its folder isn't set.
        typeof(Paths).GetMethod("SetExecutablePath", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [Path.Combine(Root, "Game.exe"), null, null, null]);
    }

    [OneTimeTearDown]
    public void TearDown()
    {
        if (Directory.Exists(Root))
            Directory.Delete(Root, true);
    }

    /// <summary>A new, empty config file.</summary>
    public static ConfigFile New() => Open(Path.Combine(Root, $"mod{++_files}.cfg"));

    /// <summary>The config file at <paramref name="path" />, as it is read at a start of the game.</summary>
    public static ConfigFile Open(string path) => new(path, false);
}

/// <summary>A mod's own list of values, which can be emptied; then it throws when it clamps.</summary>
internal sealed class EmptiedList() : AcceptableValueList<string>("a", "b")
{
    public bool Emptied { get; set; }

    public override string[] AcceptableValues => Emptied ? [] : base.AcceptableValues;
}

/// <summary>A log that keeps its errors.</summary>
internal sealed class ErrorLog : ILogger
{
    public List<string> Errors { get; } = [];

    public void Debug(string message) { }

    public void Info(string message) { }

    public void Warn(string message) { }

    public void Error(string message) => Errors.Add(message);

    public void Error(string message, Exception exception) => Errors.Add($"{message}: {exception}");
}
