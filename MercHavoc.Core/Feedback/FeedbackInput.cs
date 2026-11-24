using System;
using System.Collections.Generic;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Feedback;

/// <summary>What a player's feedback is about.</summary>
public enum FeedbackCategory
{
    /// <summary>Something doesn't work.</summary>
    Bug,

    /// <summary>Something is too easy, too hard, too cheap or too dear.</summary>
    Balance,

    /// <summary>Something the mod could have.</summary>
    Idea,

    /// <summary>Anything else.</summary>
    Other
}

/// <summary>What a <see cref="FeedbackReport" /> is written from.</summary>
/// <param name="Category">What it is about.</param>
/// <param name="Text">The player's own text.</param>
/// <param name="Written">When it was written, local time.</param>
/// <param name="Build">The mod and game it was written in.</param>
/// <param name="Outfit">The running outfit, or null without one or when the player leaves it out.</param>
/// <param name="Names">The display name of a chassis or an item by its identifier, or the identifier itself.</param>
/// <param name="Identities">Names of the player's account and machine, taken out of everything but the player's own words.</param>
public sealed record FeedbackInput(
    FeedbackCategory Category,
    string Text,
    DateTime Written,
    FeedbackBuild Build,
    FeedbackOutfit? Outfit,
    Func<string, string> Names,
    IReadOnlyList<string> Identities);

/// <summary>The mod and game a report was written in, and the mods installed.</summary>
/// <param name="Mod">The mod's version.</param>
/// <param name="Game">The game's version.</param>
/// <param name="GameBuild">The game's build id.</param>
/// <param name="Features">How many features the startup self-check checked.</param>
/// <param name="Disabled">The features it disabled.</param>
/// <param name="Plugins">The BepInEx plugins installed, or null when they can't be read.</param>
public sealed record FeedbackBuild(
    string Mod,
    string Game,
    string GameBuild,
    int Features,
    IReadOnlyList<DisabledFeature> Disabled,
    IReadOnlyList<ReportedPlugin>? Plugins);

/// <summary>An installed BepInEx plugin. Its texts are the plugin author's.</summary>
/// <param name="Id">Its GUID, or null when it isn't known.</param>
/// <param name="Name">Its name.</param>
/// <param name="Version">Its version, or empty when it isn't known.</param>
/// <param name="Loaded">True if BepInEx loaded it.</param>
/// <param name="Problems">BepInEx's messages about it, which name it as "[name version]".</param>
public sealed record ReportedPlugin(string? Id, string Name, string Version, bool Loaded, IReadOnlyList<string> Problems);

/// <summary>A feature the startup self-check disabled.</summary>
/// <param name="Name">The feature's name.</param>
/// <param name="Missing">The game members it lacks.</param>
public sealed record DisabledFeature(string Name, IReadOnlyList<string> Missing);

/// <summary>The outfit being played.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Company">Its company.</param>
/// <param name="Contracts">Its contracts and reputation, or null when they can't be read.</param>
/// <param name="Mission">The contract's mission being played, or null outside one.</param>
public sealed record FeedbackOutfit(string Name, Company Company, ContractBook? Contracts, FeedbackMission? Mission);

/// <summary>A contract's mission being played.</summary>
/// <param name="Contract">The contract.</param>
/// <param name="Snapshot">The mission as it stands, or null when it can't be read.</param>
/// <param name="Ending">How it ended, or null while it is open.</param>
/// <param name="SecondsLeft">The time limit's seconds left, or null without one.</param>
/// <param name="Kills">The enemies destroyed.</param>
/// <param name="MainUnitId">The player's unit.</param>
/// <param name="Squadmates">The squadmates deployed, by unit id.</param>
/// <param name="Arriving">What still brings in enemies, by name, or null when it can't be checked.</param>
public sealed record FeedbackMission(
    Contract Contract,
    MissionSnapshot? Snapshot,
    ContractEnding? Ending,
    double? SecondsLeft,
    int Kills,
    int? MainUnitId,
    IReadOnlyList<int> Squadmates,
    IReadOnlyList<string>? Arriving);
