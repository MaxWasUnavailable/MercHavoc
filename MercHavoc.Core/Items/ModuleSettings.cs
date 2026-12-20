using System.Collections.Generic;
using MercHavoc.Core.Traits;

namespace MercHavoc.Core.Items;

/// <summary>Whether a module may be fitted more than once, as the game's builder places it.</summary>
public enum ModuleUniqueness
{
    /// <summary>Any number.</summary>
    None,

    /// <summary>One per vehicle.</summary>
    PerVehicle,

    /// <summary>One per module mount.</summary>
    PerMount
}

/// <summary>A game modifier a module item variant sets: the game's name of its type and its amount, as the game reads it.</summary>
/// <param name="Type">The game's name of the modifier type; one of <see cref="ModuleSettings.ModuleModifierTypes" /> or <see cref="TraitEffect.VehicleModifiers" />.</param>
/// <param name="Amount">The amount; a share for the percentage types and <c>ReloadSpeed</c> (0.1 is 10%).</param>
public sealed record ModuleModifierSetting(string Type, double Amount)
{
    /// <summary>True for a vehicle modifier, false for a module modifier.</summary>
    public bool IsVehicleModifier => !ModuleSettings.IsModuleModifier(Type);
}

/// <summary>
///     What a module item variant sets on its copy in place of its base module's values; each null keeps the base's.
///     <see cref="Modifiers" /> replace all of the base's modifiers, so an empty list leaves the module without any.
/// </summary>
/// <param name="Modifiers">The game modifiers of the module, or null for the base's.</param>
/// <param name="Weight">The module's weight, negative for one that lightens the vehicle, or null for the base's.</param>
/// <param name="Uniqueness">Whether it may be fitted more than once, or null for the base's rule.</param>
public sealed record ModuleSettings(IReadOnlyList<ModuleModifierSetting>? Modifiers, double? Weight, ModuleUniqueness? Uniqueness)
{
    /// <summary>
    ///     The module modifier types an item variant can set: those the game applies to every vehicle, the player's and
    ///     the AI's, through <c>ModifierHelperClass</c> (health, armor and shield, their regeneration) and the vehicle's
    ///     weight. <c>EngineForce</c> has no consumer.
    /// </summary>
    public static readonly IReadOnlyList<string> ModuleModifierTypes =
    [
        "HealthAmount", "HealthPercentage", "ArmorAmount", "ArmorPercentage", "ShieldAmount", "ShieldPercentage", "WeightPercentage",
        "HealthRegenerationRate", "ArmorRegenerationRate", "ShieldRegenerationRate"
    ];

    /// <summary>The settings of an item variant that keeps its base module's values, and of every weapon's.</summary>
    public static ModuleSettings None { get; } = new(null, null, null);

    /// <summary>True if it sets nothing.</summary>
    public bool IsNone => Modifiers == null && Weight == null && Uniqueness == null;

    /// <summary>
    ///     The card keywords: <see cref="CardKeywords.UniquePerVehicle" /> or <see cref="CardKeywords.UniquePerMount" /> for a
    ///     module it makes unique, none otherwise.
    /// </summary>
    public IReadOnlyList<CardKeyword> Keywords => Uniqueness switch
    {
        ModuleUniqueness.PerVehicle => [new CardKeyword(CardKeywords.UniquePerVehicle)],
        ModuleUniqueness.PerMount => [new CardKeyword(CardKeywords.UniquePerMount)],
        _ => []
    };

    /// <summary>True if <paramref name="type" /> is the game's name of a module modifier type an item variant can set.</summary>
    public static bool IsModuleModifier(string type) => ((IList<string>)ModuleModifierTypes).Contains(type);
}
