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
///     once at startup) and the stat rows that carry keywords. A copy's keywords make one row, first among its own, of a
///     property type of the copy's own; a stat row whose name has a keyword is of a property type of that keyword's. The
///     card UI looks the texts up by the row's type (<see cref="LineOf" />, <see cref="NameOf" />). Without the UI, the
///     keyword row shows the keywords' names.
/// </summary>
internal static class CardKeywordLines
{
    /// <summary>The keyword file's name.</summary>
    public const string FileName = "keywords.json";

    private static readonly Dictionary<ItemPropertyTypeData, IReadOnlyList<KeywordText>> Lines = new();
    private static readonly Dictionary<ItemPropertyTypeData, KeywordText> Names = new();
    private static readonly Dictionary<string, ItemPropertyTypeData> NameTypes = new();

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

    /// <summary>The texts of the keywords of the row of <paramref name="type" />, or null for a row without.</summary>
    public static IReadOnlyList<KeywordText>? LineOf(ItemPropertyTypeData? type) => type != null && Lines.TryGetValue(type, out var line) ? line : null;

    /// <summary>The keyword of the name of the row of <paramref name="type" />, or null for a row without.</summary>
    public static KeywordText? NameOf(ItemPropertyTypeData? type) => type != null && Names.TryGetValue(type, out var name) ? name : null;

    /// <summary>
    ///     The stat rows of <paramref name="itemVariant" />'s copy: its keywords' row, if it has any keyword the file
    ///     defines, then its <see cref="ItemVariant.Rows" />, of <paramref name="statRow" /> or a keyword's type.
    /// </summary>
    public static IEnumerable<ItemData.EquipmentProperty> Properties(ItemVariant itemVariant, ItemPropertyTypeData statRow)
    {
        var keywords = itemVariant.Keywords.Select(Book.Resolve).Where(text => text != null).Select(text => text!).ToList();
        if (keywords.Count > 0)
        {
            var line = NewType($"MercHavoc keywords {itemVariant.Id}");
            Lines[line] = keywords;
            yield return new ItemData.EquipmentProperty { PropertyTypeData = line, Name = string.Join("  ", keywords.Select(k => k.Name)), Value = "" };
        }

        foreach (var row in itemVariant.Rows)
            yield return new ItemData.EquipmentProperty { PropertyTypeData = NameType(row.Keyword) ?? statRow, Name = row.Name, Value = row.Value };
    }

    // The property type of rows whose name has the keyword of id; null for no keyword or one the file doesn't define.
    private static ItemPropertyTypeData? NameType(string? id)
    {
        if (id == null || Book.Resolve(new CardKeyword(id)) is not { } text)
            return null;
        if (NameTypes.TryGetValue(id, out var type))
            return type;
        type = NewType($"MercHavoc keyword {id}");
        NameTypes[id] = type;
        Names[type] = text;
        return type;
    }

    /// <summary>A property type for the game's property row, of an item stat with its own name and value.</summary>
    public static ItemPropertyTypeData NewType(string name)
    {
        var type = ScriptableObject.CreateInstance<ItemPropertyTypeData>();
        type.name = name;
        type.hideFlags = HideFlags.DontUnloadUnusedAsset;
        type.PropertyType = ItemPropertyTypeData.Type.Property;
        return type;
    }
}
