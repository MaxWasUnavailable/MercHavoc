# MercHavoc

A mercenary-company total conversion for MechHavoc, built as a BepInEx 5 mod.

Run a company of mech pilots: take contracts, keep your units patched up between missions, lose them for good when they're totaled, rebuild from salvage and trade on the market.

> **Status:** early development; playable, balance unfinished. See [docs/plan](docs/plan/index.html) for the roadmap.

## Features
- Replaces the campaign: the title screen's Continue, New Game and Load Game run your mercenary outfits, in multiple save slots. The vanilla campaign isn't reachable while the mod is installed, and your regular MechHavoc save is never touched.
- Contracts across the strategic map's sectors, generated from content files: employers, targets, objectives, pay and difficulty by your reputation and standing.
- A strategic map four factions fight over: the outfit's walker travels to its contracts, encounters come up on the way, contracts move the fronts, and the market depends on the sector.
- Owned units with per-section damage, repair time and costs, and refits that show their cost before you confirm.
- Permadeath for totaled units, and salvage whose chassis pieces you assemble into new units.
- Named chassis variants and weapon variants with traits, jams and heat.
- Factions with their own units, fighting ranges and grudges.
- AI squadmates with orders, and pilots to hire who get better by completing contracts and can be killed.
- Comms from your base and your employers.

Planned: a campaign layer.

## Compatibility
MechHavoc build `2b4ae374d3814488a43855089391f1f5` (Unity 6000.0.59), BepInEx 5.4.23.6.

## Installation
With a release zip (`MercHavoc-x.y.z.zip`, from the [releases](https://github.com/MaxWasUnavailable/MercHavoc/releases)): install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64) into the MechHavoc folder, then extract the zip into the MechHavoc folder so `BepInEx/plugins/` merges. `just package` builds the zip from a checkout.

From a build, or by hand:
1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64) into the MechHavoc folder.
2. Copy the plugin folders into `BepInEx/plugins/`:
   - `MaxWasUnavailable.MercHavoc.Common`: shared library, required by the others.
   - `MaxWasUnavailable.MercHavoc.Allies`: AI-driven vehicles on either side, required by the game mode.
   - `MaxWasUnavailable.MercHavoc.Damage`: per-section damage for player vehicles, required by the game mode.
   - `MaxWasUnavailable.MercHavoc.ModMenu`: the Mods button, for any BepInEx mod; needs only Common.
   - `MaxWasUnavailable.MercHavoc.Fixes`: fixes for issues of the base game, such as a crash while explosions throw debris and a fixed wait on the loading screen; needs only Common.
   - `MaxWasUnavailable.MercHavoc`: the game mode.
   - `MaxWasUnavailable.MercHavoc.DevTools`: optional developer tools.

## Feedback
The Feedback button in the escape menu saves a report as a text file in `BepInEx/config/MercHavoc/feedback/`, or copies it. Nothing is sent: hand the file or the text over yourself.

## Mods and their settings
The Mods button on the title screen and in the escape menu lists the installed BepInEx mods and changes their settings. [docs/modmenu.md](docs/modmenu.md) tells modders how to mark settings and how to give a mod a switch.

## Building
1. Copy `Directory.Build.user.props.example` to `Directory.Build.user.props` and set `MECHHAVOC_DIR`.
2. `just build` (or `dotnet build`; `just --list` shows the other commands). If BepInEx is installed in that game folder, each plugin is deployed into its own folder automatically.

## License
LGPL-3.0-or-later. See [LICENSE](LICENSE).
