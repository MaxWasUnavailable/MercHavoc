using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using MercHavoc.Core.Items;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Items;

/// <summary>
///     The card keywords of the item variants' copies: the keyword file (<see cref="FileName" /> next to the plugin, read
///     once at startup) and the stat rows whose names have a keyword. Such a row is of a property type of its keyword's
///     texts, which the card UI looks up by the row's type (<see cref="NameOf" />) for the tooltip of the row's name.
/// </summary>
internal static class CardKeywordLines
{
    /// <summary>The keyword file's name.</summary>
    public const string FileName = "keywords.json";

    private static readonly Dictionary<ItemPropertyTypeData, KeywordText> Names = new();
    private static readonly Dictionary<string, ItemPropertyTypeData> NameTypes = new();
    private static readonly HashSet<ItemPropertyTypeData> RuleTypes = new();
    private static readonly HashSet<ItemPropertyTypeData> OwnTypes = new();

    /// <summary>The keywords; empty if the file couldn't be read.</summary>
    public static CardKeywordBook Book { get; private set; } = CardKeywordBook.Empty;

    internal static void Initialize(ILogger logger, string path)
    {
        try
        {
            Book = CardKeywordBook.Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the card keywords from {path}: {e.Message}; item cards show no keywords");
            return;
        }

        foreach (var error in Book.Errors)
            logger.Error($"{FileName}: {error}");
    }

    /// <summary>The keyword of the name of the row of <paramref name="type" />, or null for a row without.</summary>
    public static KeywordText? NameOf(ItemPropertyTypeData? type) => type != null && Names.TryGetValue(type, out var name) ? name : null;

    /// <summary>True if <paramref name="type" /> is of an item variant's own row (<see cref="NewType" />), not one of the game's.</summary>
    public static bool IsOwn(ItemPropertyTypeData type) => OwnTypes.Contains(type);

    /// <summary>True if the row of <paramref name="type" /> is a rule's keyword, not a stat row with a keyword.</summary>
    public static bool IsRule(ItemPropertyTypeData? type) => type != null && RuleTypes.Contains(type);

    /// <summary>
    ///     The stat rows of <paramref name="itemVariant" />'s copy (<see cref="ItemVariant.CardRows" />), of
    ///     <paramref name="statRow" /> or, for a row whose name has a keyword, of that keyword's type.
    /// </summary>
    public static IEnumerable<ItemData.EquipmentProperty> Properties(ItemVariant itemVariant, ItemPropertyTypeData statRow) =>
        itemVariant.CardRows(Book).Select(row => new ItemData.EquipmentProperty
        {
            PropertyTypeData = row.Keyword == null ? statRow : NameType(row.Keyword, row.IsRule), Name = row.Name, Value = row.Value
        });

    // The property type of rows whose name has the keyword of these texts, one per texts shown.
    private static ItemPropertyTypeData NameType(KeywordText text, bool isRule)
    {
        var key = string.Join("\n", new[] { isRule ? "rule" : "stat", text.Name, text.Tooltip }.Concat(text.Rows.Select(row => $"{row.Name}\t{row.Value}")));
        if (NameTypes.TryGetValue(key, out var type))
            return type;
        type = NewType($"MercHavoc keyword {text.Name}");
        NameTypes[key] = type;
        Names[type] = text;
        if (isRule)
            RuleTypes.Add(type);
        return type;
    }

    /// <summary>A property type for the game's property row, of an item stat with its own name and value.</summary>
    public static ItemPropertyTypeData NewType(string name)
    {
        var type = ScriptableObject.CreateInstance<ItemPropertyTypeData>();
        type.name = name;
        type.hideFlags = HideFlags.DontUnloadUnusedAsset;
        type.PropertyType = ItemPropertyTypeData.Type.Property;
        OwnTypes.Add(type);
        return type;
    }
}
