# MercHavoc

A mod that turns [MechHavoc](https://store.steampowered.com/app/3237920) into a mercenary-company game. Run an outfit of mechs and vehicles: take contracts from the factions, bring your units home, repair what's left of them, and spend the pay on better ones.

**[Download](https://github.com/MaxWasUnavailable/MercHavoc/releases/latest)** · **[Installation](INSTALL.md)** · [Changelog](CHANGELOG.md) · [Roadmap](docs/plan/index.html)

> **Early development.** It's playable, but the balance isn't finished and a new version may not load older outfits.

Disclaimer for those who care: This is built with heavy AI usage. I'm a professional developer, so I know what to review and check. But if this is something you oppose, please keep it respectful.

## What's in it
- **Contracts** for four factions and smaller employers: strikes, defences, escorts, assassinations, interceptions, duels and front lines. Your reputation decides who hires you and how hard it gets.
- **A strategic map** the factions fight over. Your outfit's walker travels to its contracts, has encounters on the way, and its contracts move the fronts.
- **Units you own.** Each weapon and turret takes damage of its own, repairs cost time and money, and a totaled unit is gone for good.
- **Salvage and a market.** Build units from the wrecks you bring back, or buy and sell what the sector you're in has on offer.
- **A squad.** Up to three AI squadmates follow your orders. Their pilots gain skills over time and can die.
- **A base** to repair and upgrade: more drop catapults, repair bays, artillery, sensors and comms.
- **Unit and weapon variants** with traits and drawbacks of their own.

It replaces the campaign while installed: Continue, New Game and Load Game run your outfits. Your regular MechHavoc save is never touched.

## Compatibility
MechHavoc 0.5.0.1 (build `2b4ae374d3814488a43855089391f1f5`, Unity 6000.0.59) and BepInEx 5.4.23.6.

## Installation
See [INSTALL.md](INSTALL.md). In short: extract [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64) and then the [MercHavoc zip](https://github.com/MaxWasUnavailable/MercHavoc/releases/latest) into the game folder.

## Feedback
The Feedback button in the escape menu saves a report as a text file in `BepInEx/config/MercHavoc/feedback/`, or copies it. Nothing is sent: hand the file or the text over yourself.

## Mods and their settings
The Mods button on the title screen and in the escape menu lists the installed BepInEx mods and changes their settings. [docs/modmenu.md](docs/modmenu.md) tells modders how to mark settings and how to give a mod a switch.

## Building
1. Install the .NET SDK `global.json` names (10.0.4xx), the game, and BepInEx 5 in the game folder.
2. Copy `Directory.Build.user.props.example` to `Directory.Build.user.props` and set `MECHHAVOC_DIR`.
3. `just build` (or `dotnet build`) builds everything and deploys each plugin into its own folder in the game. `just --list` shows the other commands.

The zip holds these plugins, each in `BepInEx/plugins/`:

| Plugin | What it does | Needs |
|---|---|---|
| `MaxWasUnavailable.MercHavoc` | The game mode | Common, Allies, Damage |
| `MaxWasUnavailable.MercHavoc.Common` | Shared library | |
| `MaxWasUnavailable.MercHavoc.Allies` | AI-driven vehicles on either side | Common |
| `MaxWasUnavailable.MercHavoc.Damage` | Damage per section for player vehicles | Common |
| `MaxWasUnavailable.MercHavoc.ModMenu` | The Mods button, for any BepInEx mod | Common |
| `MaxWasUnavailable.MercHavoc.Fixes` | Fixes for a crash and a fixed loading wait of the base game | Common |

`MaxWasUnavailable.MercHavoc.DevTools` has debug commands for development and isn't in the zip. [docs/release.md](docs/release.md) describes how a release is made, [docs/decisions.md](docs/decisions.md) why things are the way they are.

## License
LGPL-3.0-or-later. See [LICENSE](LICENSE).
