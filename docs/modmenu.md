# MercHavoc.ModMenu for modders

The menu lists every BepInEx plugin and the settings of its `Config`. There is nothing to do to be listed. `Config` is the only config file it reads.

## Settings
A setting is edited by its type: `bool`, enums and `AcceptableValueList` from a list, `AcceptableValueRange` of numbers with a slider, `KeyCode` and `KeyboardShortcut` by pressing a key, everything else (flags enums included) as text. A change sets the entry's value, so BepInEx saves the file and raises `SettingChanged`. A value the entry doesn't accept is refused, and so is a text that BepInEx's config file wouldn't give back: spaces around it, and backslashes it reads as escapes (`mods\two`).

Tags on the description say more. They are plain strings, so they need no reference to the menu:

| Tag | Effect |
|---|---|
| `"Advanced"` | Listed only while Advanced is ticked |
| `"NotInGame"` | Changed on the title screen only; read-only in the escape menu |
| `"ReadOnly"` | Shown, not changed |
| `"Hidden"`, `"Unbrowsable"` | Not listed |

```csharp
Config.Bind("Combat", "SpawnRate", 1f,
    new ConfigDescription("Enemies per wave.", new AcceptableValueRange<float>(0.5f, 3f), "NotInGame"));
```

The configuration managers' `ConfigurationManagerAttributes` tag is read too, by the class's name: `Browsable`, `IsAdvanced`, `ReadOnly`, `Order` (highest first in its section), `DispName`, and `NotInGame` for this menu.

A setting without a `DispName` is named by its key, with spaces between the words: `UseModdedUnits` reads "Use Modded Units". Names and descriptions are shown as plain text, without rich text tags, and cut when they are long.

## Switching a mod on and off
A mod can give itself a switch in the menu. The menu keeps its state (in its own config file) and tells the mod at start whether it is on. The dependency is soft: without the menu the mod just loads.

```csharp
[BepInPlugin("you.yourmod", "Your Mod", "1.0.0")]
[BepInDependency(ModMenuGuid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class YourMod : BaseUnityPlugin
{
    private const string ModMenuGuid = "MaxWasUnavailable.MercHavoc.ModMenu";

    private void Awake()
    {
        if (!Chainloader.PluginInfos.ContainsKey(ModMenuGuid) || ModMenuSwitch.Register(this))
            Load();
    }

    internal void Load() { /* patch, subscribe, create objects */ }

    internal void Unload() { /* unpatch, unsubscribe, destroy objects */ }
}

// A method of its own that isn't inlined, so the menu's types are loaded only when it is called.
internal static class ModMenuSwitch
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Register(YourMod mod) => ModMenuApi.RegisterSwitch(mod, mod.Load, mod.Unload);
}
```

- `RegisterSwitch` calls neither action; it returns whether the mod is on. A second call replaces the switch, and its "restart to apply" with it. A mod whose `Awake` fails after the call keeps its switch.
- Switching calls `load` or `unload` at once, also from the escape menu during a mission. Pass `inGame: false` for a mod that can only be switched on the title screen.
- If `load` or `unload` throws, the error is logged, the player's choice is kept for the next start, the menu shows "restart to apply", and neither action is called again until then.
