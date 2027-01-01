# Installing MercHavoc

## You need
- MechHavoc on Steam, in the build named under [Compatibility](README.md#compatibility).
- BepInEx 5, the mod loader: `BepInEx_win_x64_5.4.23.6.zip` from [BepInEx's releases on GitHub](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6). Take the `win_x64` zip of version 5; MercHavoc isn't made for version 6.
- `MercHavoc-x.y.z.zip` from the [MercHavoc releases](https://github.com/MaxWasUnavailable/MercHavoc/releases/latest), not the "Source code" downloads.

## Install
1. Open the game folder: in Steam, right-click MechHavoc, then Manage > Browse local files. It holds `MechHavoc.exe`.
2. Extract the BepInEx zip into it. `winhttp.dll` and the `BepInEx` folder are then next to `MechHavoc.exe`.
3. Extract the MercHavoc zip into it too, and let the `BepInEx` folders merge.
4. Start the game from Steam. The title screen shows the MercHavoc logo and version.

Your regular campaign save isn't touched. While MercHavoc is installed the campaign can't be played.

## Update
Delete the folders that start with `MaxWasUnavailable.MercHavoc` in `BepInEx/plugins`, then extract the new zip. Your outfits stay. During early development a new version may not load outfits of an older one; the [changelog](CHANGELOG.md) lists what changed.

## Remove
Delete the same folders. To remove BepInEx as well, delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version` and the `BepInEx` folder. Outfits stay in `%USERPROFILE%\AppData\LocalLow\MidDevelopment\MechHavoc\Saves\MercHavoc`.

## If it doesn't work
- **The title screen is unchanged:** BepInEx isn't loading. Check that `winhttp.dll` is next to `MechHavoc.exe`, and that `BepInEx/LogOutput.log` appears after a start.
- **BepInEx loads, MercHavoc doesn't:** check that the plugin folders are directly in `BepInEx/plugins`.
- **After a game update:** wait for a MercHavoc version for the new build. `BepInEx/LogOutput.log` lists what no longer fits.
- **Anything else:** open an [issue](https://github.com/MaxWasUnavailable/MercHavoc/issues) with `BepInEx/LogOutput.log` or the report the Feedback button in the escape menu saves. Logs can hold your Windows user name; look them over first.
