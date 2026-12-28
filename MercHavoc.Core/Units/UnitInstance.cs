using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using MercHavoc.Damage.Core;

namespace MercHavoc.Core.Units;

/// <summary>
///     A unit the outfit owns: one chassis with its own name, condition, section damage and loadout. Its name is the
///     nickname the player gave it, else its default name.
/// </summary>
public sealed class UnitInstance
{
    /// <summary>The condition below which a unit is reported as badly damaged.</summary>
    public const double LowCondition = 0.5;

    /// <summary>
    ///     Restores a unit from its parts; without <paramref name="sections" /> its weapon sections are intact, and
    ///     without <paramref name="variant" /> and <paramref name="changes" /> it is a plain stock chassis.
    ///     <paramref name="name" /> is its default name, which <paramref name="nickname" /> replaces (<see cref="UnitNickname" />).
    /// </summary>
    public UnitInstance(int id, string name, string chassis, double condition, UnitLoadout loadout, IReadOnlyList<SectionCondition>? sections = null,
        bool wrecked = false, string? variant = null, ChassisChanges? changes = null, string? nickname = null)
    {
        DefaultName = name;
        Nickname = UnitNickname.Normalize(nickname, name);
        Variant = variant;
        Changes = changes ?? ChassisChanges.None;
        Id = id;
        Chassis = chassis;
        Condition = condition;
        Loadout = loadout;
        Sections = sections ?? [];
        Wrecked = wrecked;
    }

    /// <summary>The unit's number in its outfit, unique there.</summary>
    public int Id { get; }

    /// <summary>The unit's shown name: its nickname, else its default name.</summary>
    public string Name => Nickname ?? DefaultName;

    /// <summary>The name the unit was given when the outfit got it: its variant's or chassis's, or a starting scenario's.</summary>
    public string DefaultName { get; }

    /// <summary>The name the player gave the unit, or null for none.</summary>
    public string? Nickname { get; private set; }

    /// <summary>Identifier of the chassis.</summary>
    public string Chassis { get; }

    /// <summary>Id of the variant the unit was built as, or null for a plain chassis.</summary>
    public string? Variant { get; }

    /// <summary>How the unit's chassis differs from the stock chassis: its mounts and locked items.</summary>
    public ChassisChanges Changes { get; }

    /// <summary>Structural integrity as a fraction of full, above 0 and at most 1.</summary>
    public double Condition { get; internal set; }

    /// <summary>The condition in whole percent, rounded down, so a hull below full condition never shows as 100.</summary>
    public int ConditionPercent => Percentages.WholeOf(Condition);

    /// <summary>True if the condition is below <see cref="LowCondition" />.</summary>
    public bool HasLowCondition => Condition < LowCondition;

    /// <summary>
    ///     True for a recovered wreck or a chassis assembled from salvage pieces: it can't deploy until it is repaired.
    /// </summary>
    public bool Wrecked { get; internal set; }

    /// <summary>The condition of the unit's damaged or destroyed weapon sections; a section not listed is intact.</summary>
    public IReadOnlyList<SectionCondition> Sections { get; internal set; }

    /// <summary>The names of the destroyed weapon sections, whose weapons are out until the unit is repaired.</summary>
    public IEnumerable<string> DestroyedSections => Sections.Where(s => s.Destroyed).Select(s => s.Section);

    /// <summary>
    ///     The unit's locked items that work, once per item: those not on a destroyed section, which are out until the
    ///     section is repaired.
    /// </summary>
    public IEnumerable<string> WorkingLockedItems
    {
        get
        {
            var destroyed = Sections
                .SelectMany(s => s.LockedItems.Concat(s.MountedItems.Where(i => s.Destroyed && Changes.LocksWeapon(i.Item, i.Mount)).Select(i => i.Item)))
                .ToList();
            foreach (var item in Changes.Locked.Items)
            {
                var index = destroyed.FindIndex(d => string.Equals(d, item, StringComparison.OrdinalIgnoreCase));
                if (index >= 0)
                    destroyed.RemoveAt(index);
                else
                    yield return item;
            }
        }
    }

    /// <summary>What the unit has fitted. Fitted items belong to the unit, not to the outfit's stock.</summary>
    public UnitLoadout Loadout { get; internal set; }

    /// <summary>Gives the unit the nickname <paramref name="text" /> by the <see cref="UnitNickname" /> rules; an empty one restores its default name.</summary>
    internal void Rename(string? text) => Nickname = UnitNickname.Normalize(text, DefaultName);

    /// <summary>The unit numbered <paramref name="id" /> built from a starter unit.</summary>
    public static UnitInstance FromSpec(int id, UnitSpec spec) =>
        new(id, spec.Name, spec.Chassis, spec.Condition, spec.Loadout, variant: spec.Variant, changes: spec.Changes);

    /// <inheritdoc />
    public override string ToString() => $"#{Id} {Name}";
}
