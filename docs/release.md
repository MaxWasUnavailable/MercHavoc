# Release checklist

Every concluded epic ends in a release: its own version, changelog section, tag and package. Main stays playable between releases.

## Version
The one MercHavoc version is `<Version>` in `Directory.Build.props`. Every plugin's `MyPluginInfo.PLUGIN_VERSION` (BepInEx's `Loading [MercHavoc x.y.z]` lines, the game mode's `Loading MercHavoc vx.y.z`, the menu version line) and every assembly version come from it. Between releases it holds the version in development, and the newest entry of `MercHavoc.Plugin/Content/release-notes.json` carries the same version with `"date": "unreleased"`; a unit test keeps the two in step. When the first player-facing change of the next version lands, raise `<Version>` and add the release notes entry together.

## Before the release
1. `main` holds everything for the release and the working tree is clean.
2. `CHANGELOG.md` has the release's entries under `## [Unreleased]`.
3. The newest `release-notes.json` entry is unreleased and holds the player notes. The release script sets its version and date.
4. Tests are green: `just test`.
5. The profile passes: `just profile` (`pwsh tools/profile.ps1`) on the commit the release is cut from. See Profile.

## In-game smoke run
On `main`, through `tools/game.ps1` (it deploys the build, DevTools included, into a free copy of the game and holds its lock; `pwsh tools/game.ps1 path -Owner release` prints the copy's folder, `<game>` below):

1. Record the vanilla save hashes with the game stopped:
   ```
   $save1 = "$env:USERPROFILE\AppData\LocalLow\MidDevelopment\MechHavoc\Saves\Save1"
   function Get-Save1Hashes { Get-ChildItem $save1 -File -Recurse | Get-FileHash | ForEach-Object { "$($_.Hash) $($_.Path)" } }
   $before = Get-Save1Hashes
   ```
2. `just game-start release`.
3. From the title screen's New Game, found an outfit, buy a unit on the Hub's Market and fit it in the Unit Bay.
4. Accept a contract on the Strategic Map, travel to it, choose the squad and run it to the after-action report; confirm the report.
5. Return to the title screen through the escape menu's Exit to Title in the game menu and continue the outfit with the title screen's Continue: the date, Scrip, units and fits are as they were.
6. `just game-stop release`; `Compare-Object $before (Get-Save1Hashes)` prints nothing.
7. In `<game>\BepInEx\LogOutput.log`: no errors from a MercHavoc source, and each `Self-check on game build ...` line (Allies, Damage, ModMenu, Fixes, the game mode, DevTools) ends in `0 missing`.

The debug channel's `merc` and `gui` commands can drive steps 3 to 5 (`just cmd "help" release`).

## Profile
`just profile [owner]` (`pwsh tools/profile.ps1`) deploys the build, DevTools included, into a free copy of the game and plays six contracts from the debug channel, each with a full squad of four of an outfit of its own that it deletes afterwards: Door to door on Small Town as made and turned (human targets, difficulty 4), Road depot defence against HIVE Industrial (8), Fuel stop on the hand-made Weighbridge (8), Burn the stores on Frozen Wastes turned, against HIVE Industrial (8), and Compound Push with allied troops, against HIVE Industrial (8). Each contract is measured for 8 s at rest once its mission has loaded and 8 s in a fight: the player's side invulnerable, the player's unit 25 units from the nearest enemy, the squadmates ordered to engage and every weapon firing. A run takes 6 to 11 minutes.

The `profile` command times every `Update`, `LateUpdate`, `FixedUpdate` and `OnGUI` of the mod's and the game's MonoBehaviours and the mod's Harmony patch methods. Frames are timed by the real-time clock between frames, so a long frame counts in full in the mean frame time. A window fails when the mod's methods take over 30% of the mean frame time, one of them over 2.5 ms a frame, or one of them can't be timed (D90). The report is `artifacts/profile/<commit>.md`, with the frame times, the mod's and the game's time a frame, the slowest mod method and the contracts as posted, and `<commit>.json` with every timed method of every window. `just release` refuses unless the report of the commit it releases passed and was made without uncommitted changes; `-SkipProfile` releases without one, with a warning.

## Release
1. `just release x.y.z -DryRun`: shows every step, runs the tests and builds `artifacts/MercHavoc-x.y.z.zip` without changing, committing or tagging anything. The dry run also works off `main` and only warns there.
2. `just release x.y.z`, which in order:
   - refuses unless it is on a clean `main` with a passing profile report of its commit (see Profile), the tag `vx.y.z` is new and `x.y.z` is newer than the latest release;
   - runs the tests;
   - sets `<Version>` to `x.y.z`, turns `## [Unreleased]` into `## [x.y.z] - <date>` under a fresh empty Unreleased section (with the comparison links), and dates the newest release notes entry;
   - packages through `tools/package.ps1` (see The package); a failure here restores the stamped files;
   - commits `Release x.y.z` and creates the annotated tag `vx.y.z`.

   Nothing is pushed.
3. `git push origin main vx.y.z`. The tag starts the release workflow (see GitHub release).

## GitHub release
`.github/workflows/release.yml` runs for each pushed version tag, or by hand for an existing one (`gh workflow run release.yml -f tag=vx.y.z`). It checks that the tag and `<Version>` agree, runs the tests, builds the zip with `tools/package.ps1` and publishes it as the tag's release, with its changelog section as the text.

The runner has no game. It compiles against stripped copies of the game's assemblies (types and members without code) from a private repository, read with the deploy key in the secret `REFERENCES_DEPLOY_KEY`. They are never committed here. After a game update, or when `build/GameReferences.props` gains a reference, refresh them: `pwsh tools/reference-assemblies.ps1 -OutDir <checkout of the private repository>`, then commit and push there.

## The package
`just package [x.y.z]` (`pwsh tools/package.ps1`) writes `artifacts/MercHavoc-x.y.z.zip`; the version defaults to `<Version>` in `Directory.Build.props`. It cleans the Release outputs, builds Release (`--no-incremental`, without deploying) into a fresh staging folder, zips it and checks the layout, so it works on any checkout, a release tag included, and changes no tracked file. `just release` packages through the same script.

Release builds name source files from the repository root (`/_/`) or the NuGet package folder (`/_nuget/`), so stack traces keep file names and line numbers without a path of the machine. The check refuses a zip whose files, symbols or metadata hold such a path: the checkout's, a user folder's or a network share's.

The zip is what a release is shared as: the GitHub release's, or `artifacts/MercHavoc-x.y.z.zip` of a local build. Its root `README.txt` tells the recipient what MercHavoc is, the supported game and BepInEx builds (the Compatibility paragraph of `README.md`) and how to install it; the text is the template `tools/package-readme.txt`. The zip extracts into the game folder (BepInEx 5 installed):

```
README.txt
BepInEx/plugins/MaxWasUnavailable.MercHavoc.Common/
BepInEx/plugins/MaxWasUnavailable.MercHavoc.Allies/
BepInEx/plugins/MaxWasUnavailable.MercHavoc.Damage/    (with Damage.Core and the section content files)
BepInEx/plugins/MaxWasUnavailable.MercHavoc.ModMenu/
BepInEx/plugins/MaxWasUnavailable.MercHavoc.Fixes/
BepInEx/plugins/MaxWasUnavailable.MercHavoc/           (with Core and the game mode's content files)
BepInEx/plugins/MaxWasUnavailable.MercHavoc/<folder>/   (its content folders: traits, item-variants, variants, factions, contracts, comms, maps, base, pilots, encounters)
```

Each folder also holds `README.md`, `CHANGELOG.md` and `LICENSE`. DevTools is a developer plugin and is not packaged; the player plugins need nothing from it (Steam stats are guarded by the game mode itself).
