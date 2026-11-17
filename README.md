# MercHavoc

A mercenary-company total conversion for MechHavoc, built as a BepInEx 5 mod.

Run a company of mech pilots: take contracts, keep your units patched up between missions, lose them for good when they're totaled, rebuild from salvage and trade on regional markets.

> **Status:** early development, not playable yet. See [docs/plan](docs/plan/index.html) for the roadmap.

## Features (planned)
- Replaces the campaign: the title screen's Continue, New Game and Load Game run your mercenary outfits, in multiple save slots. The vanilla campaign isn't reachable while the mod is installed, and your regular MechHavoc save is never touched.
- Procedurally generated contracts across the strategic map's regions.
- Owned units with per-section damage, repair time and costs.
- Permadeath for totaled units, recovery from salvage pieces.
- Regional markets, employers and reputation.
- AI squadmates and pilots.

## Compatibility
MechHavoc build `3750163f58d0481eb12aa4bc14787a7f` (Unity 6000.0.59), BepInEx 5.4.23.6.

## Installation
With a release zip (`MercHavoc-x.y.z.zip`): install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64) into the MechHavoc folder, then extract the zip into the MechHavoc folder so `BepInEx/plugins/` merges. `just package` builds the zip from a checkout.

From a build, or by hand:
1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64) into the MechHavoc folder.
2. Copy the plugin folders into `BepInEx/plugins/`:
   - `MaxWasUnavailable.MercHavoc.Common`: shared library, required by the others.
   - `MaxWasUnavailable.MercHavoc.Allies`: AI-driven vehicles on either side, required by the game mode.
   - `MaxWasUnavailable.MercHavoc.Damage`: per-section damage for player vehicles, required by the game mode.
   - `MaxWasUnavailable.MercHavoc`: the game mode.
   - `MaxWasUnavailable.MercHavoc.DevTools`: optional developer tools.

## Building
1. Copy `Directory.Build.user.props.example` to `Directory.Build.user.props` and set `MECHHAVOC_DIR`.
2. `just build` (or `dotnet build`; `just --list` shows the other commands). If BepInEx is installed in that game folder, each plugin is deployed into its own folder automatically.

## License
LGPL-3.0-or-later. See [LICENSE](LICENSE).
