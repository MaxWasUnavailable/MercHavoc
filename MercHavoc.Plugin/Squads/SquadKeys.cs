using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Common.Commands;
using UnityEngine;
using UnityEngine.InputSystem;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Squads;

/// <summary>
///     The squad order keys: Input System actions in the mod's own action map ("Squad"), bound to physical keys
///     (<c>&lt;Keyboard&gt;/z</c> names the key at the Z position of a US layout, so the defaults sit beside the movement
///     keys on any layout, as the game's own bindings do). The player rebinds them in the game's key rebinding page
///     (<see cref="UI.SquadKeyRows" />); the overrides are kept in <see cref="FileName" /> in the mod's config folder, never
///     in the game's settings or a save.
/// </summary>
internal static class SquadKeys
{
    /// <summary>The overrides file, in the mod's config folder.</summary>
    public const string FileName = "squad-keys.json";

    private static ILogger _logger = null!;
    private static string _path = "";

    /// <summary>The action asset holding the squad map, or null before <see cref="Initialize" />.</summary>
    public static InputActionAsset? Asset { get; private set; }

    /// <summary>Orders the addressed squadmates to follow.</summary>
    public static InputAction Follow { get; private set; } = null!;

    /// <summary>Orders the addressed squadmates to engage.</summary>
    public static InputAction Engage { get; private set; } = null!;

    /// <summary>Orders the addressed squadmates to hold.</summary>
    public static InputAction Hold { get; private set; } = null!;

    /// <summary>Addresses orders to the next squadmate, after the last one to the escort while a unit of it is on its way, then to all.</summary>
    public static InputAction AddressNext { get; private set; } = null!;

    /// <summary>Opens the order wheel while held.</summary>
    public static InputAction Wheel { get; private set; } = null!;

    /// <summary>The squad actions with the label of their row in the key rebinding page, in the page's order.</summary>
    public static IReadOnlyList<(InputAction Action, string Label)> Rows { get; private set; } = [];

    /// <summary>Builds and enables the squad map with the overrides saved in <paramref name="path" />.</summary>
    public static void Initialize(ILogger logger, string path)
    {
        _logger = logger;
        _path = path;
        var asset = ScriptableObject.CreateInstance<InputActionAsset>();
        asset.name = "MercHavoc.SquadKeys";
        asset.hideFlags = HideFlags.HideAndDontSave;
        var map = asset.AddActionMap("Squad");
        // Fixed binding ids: the saved overrides are matched to the bindings by id.
        Follow = Add(map, "Squad follow", "<Keyboard>/z", "f0f49419-539c-4d94-93a3-2f4393a3180c");
        Engage = Add(map, "Squad engage", "<Keyboard>/x", "98d00633-afef-461c-b6fd-775cabe76619");
        Hold = Add(map, "Squad hold", "<Keyboard>/c", "b4e509b5-ac35-4c77-9fef-18ac484f01d8");
        AddressNext = Add(map, "Squad address next", "<Keyboard>/v", "a97b5917-3e38-4846-96fa-15838620a9b0");
        Wheel = Add(map, "Squad order wheel", "<Keyboard>/f", "0d0c6b5e-6f0b-4b8e-9d5f-3b1a7c0f52e4");
        Rows = [(Follow, "Follow"), (Engage, "Engage"), (Hold, "Hold"), (AddressNext, "Address Next"), (Wheel, "Order Wheel")];
        Asset = asset;
        Load();
        asset.Enable();
        DebugState.Register("squad-keys", Describe);
    }

    /// <summary>True if <paramref name="action" /> is one of the squad actions.</summary>
    public static bool Owns(InputAction? action) => Asset != null && action?.actionMap?.asset == Asset;

    /// <summary>The key bound to <paramref name="action" /> as the active keyboard layout names it.</summary>
    public static string KeyOf(InputAction action) => action.GetBindingDisplayString();

    /// <summary>Writes the squad map's binding overrides to the overrides file, or removes it when there are none.</summary>
    public static void Save()
    {
        if (Asset == null)
            return;
        try
        {
            var json = Asset.SaveBindingOverridesAsJson();
            if (string.IsNullOrEmpty(json))
            {
                File.Delete(_path);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var written = _path + ".tmp";
            File.WriteAllText(written, json);
            if (File.Exists(_path))
                File.Replace(written, _path, null);
            else
                File.Move(written, _path);
        }
        catch (Exception e)
        {
            _logger.Error($"Could not save the squad keys to {_path}", e);
        }
    }

    private static InputAction Add(InputActionMap map, string name, string path, string bindingId)
    {
        var action = map.AddAction(name, InputActionType.Button);
        action.AddBinding(new InputBinding { path = path, id = new Guid(bindingId) });
        return action;
    }

    private static void Load()
    {
        if (!File.Exists(_path))
            return;
        try
        {
            Asset!.LoadBindingOverridesFromJson(File.ReadAllText(_path));
        }
        catch (Exception e)
        {
            Asset!.RemoveAllBindingOverrides();
            _logger.Warn($"Could not read the squad keys from {_path}; using the default keys: {e.Message}");
        }
    }

    private static string Describe() =>
        string.Join(", ", Rows.Select(r => $"{r.Label}={r.Action.bindings[0].effectivePath} ({KeyOf(r.Action)})"));
}
