# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Project scaffold: Core domain library, BepInEx plugin, test project, game reference props and decompile tooling.
- MercHavoc.Common plugin with per-class Harmony patching and logging, shared by the other plugins.
- MercHavoc.DevTools plugin skeleton.
- Debug command channel in DevTools (`help`, `dump-state`, `screenshot`, `goto`), with a command registry in Common that any plugin can add commands to.
- DevTools suppresses the game's Steam stat increments while the `[Steam] SuppressStats` config entry is on (default), so development sessions leave the player's stats untouched. DevTools also keeps the game running while its window is unfocused (`[Session] RunInBackground`, default on).
- Content dump commands in DevTools: `dump-items`, `dump-vehicles` and `dump-enemies` write loaded items, player vehicle prefab layouts and enemy unit groups with their component layout as JSON under `BepInEx/config/MercHavoc/dumps/`.
- Each plugin deploys into its own folder under `BepInEx/plugins/`.
- Merc-mode save root: while merc mode is active, the game's documents are read and written under `Saves/MercHavoc/<slot>/` instead of the vanilla save. The `Development.ForceMercModeSlot` config entry starts the game in merc mode for a slot (development aid; empty by default).
- Startup self-check: each plugin verifies the game members its features patch or use, logs a report with the game build, and disables only the features whose members are missing. Merc mode stays unavailable if the save root redirect fails the check. Services that use game members without a patch (event hooks, private fields) query their feature through `Features.IsEnabled` and stay off when it is disabled; the vanilla progression features (rewards, unlocks, UI) declare their requirements.
- Vanilla progression is off in merc mode: the vehicle builder lists every item, every mission is selectable, missions award no vanilla resources, and the Tech Tree and Engineering tabs and the resource bar are hidden. Debug commands `merc-progression` and `merc-mission` show this state and drive a mission through the game's flow.
- Merc-mode entry: a "Mercenaries" button on the title screen opens an outfit picker to found, continue or delete outfits. The main game menu gets a "Title screen" button that returns to the title, leaving merc mode, so you can switch between outfits and the regular game without restarting. The `merc` debug command drives the same flow.
- Merc-mode play doesn't count toward the player's Steam stats or the achievements built on them: the game mode skips the game's Steam stat writes while merc mode is active, independent of DevTools. `dump-state` shows the number of skipped writes as `merc-steam-stats-suppressed`.
- Starting scenarios: a new outfit begins from a data-defined scenario (starting Scrip, starter units with their loadouts and condition, gear in stock) read from `scenarios.json` next to the plugin at startup. The first, "Scraping By", starts an outfit with a worn Badger, a scout car, a couple of spare weapons and little Scrip. The picker shows the scenario; founding checks its item references against the game's items, records it in the slot, stores the outfit's starting funds, roster and gear in the slot's `Company.json`, and opens the vehicle builder with the first unit fitted. `merc scenarios` lists the scenarios. If the scenarios can't be loaded, or the self-check disables them after a game update, the picker says so and no outfit can be founded; an outfit whose `Company.json` has a format version this build can't read is refused instead of opened.
- Outfit company: each outfit keeps a calendar (a day count from its founding, in 30-day months), a ledger of dated income and expenses with its Scrip balance, and its roster and gear in the slot's `Company.json` (format version 2; outfits founded with version 1 are carried over as of day 1). Monthly upkeep, a base amount plus an amount per unit that can be set per chassis, is charged on each month rollover from `economy.json` next to the plugin (placeholder rates). An outfit that can't pay its upkeep goes bankrupt; losing units never ends an outfit. The picker shows each outfit's day and Scrip, lets the player retire an outfit, and lists bankrupt and retired outfits as ended, without Continue. An outfit with a missing or damaged `Company.json` is listed as such and refused. The company is saved on entering and leaving a mission, on returning to the title screen and on bankruptcy, and a new outfit's slot is written in full before it appears. `merc company` shows the active outfit's date, balance and recent ledger; `merc company wait <days>` lets days pass; `merc retire <slot>` retires an outfit.
- Outfit hub: in merc mode the main game menu's header shows the outfit's name, date and Scrip with a "Hub" button. The hub window has tabs; its Ledger tab shows the balance, today's date, the next upkeep charge with a warning when the funds don't cover it, and the latest ledger entries. An outfit that has ended keeps the hub open with how it ended and only a "Title screen" button. Features add hub tabs by implementing `IHubTab`; the outfit picker and the hub share one look. `merc hub [open [<tab>]|close]` drives the hub.

### Supported game build

- MechHavoc build `3750163f58d0481eb12aa4bc14787a7f` (Unity 6000.0.59), BepInEx 5.4.23.6.
