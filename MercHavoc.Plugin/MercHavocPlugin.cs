using System.IO;
using BepInEx;
using HarmonyLib;
using MercHavoc.Allies;
using MercHavoc.Common;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Patching;
using MercHavoc.Core.Comms;
using MercHavoc.Core.Saves;
using MercHavoc.Damage;
using MercHavoc.Plugin.Comms;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.Feedback;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Items;
using MercHavoc.Plugin.Maps;
using MercHavoc.Plugin.Patches;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.UI;
using MercHavoc.Plugin.UI.Branding;
using MercHavoc.Plugin.UI.Native;
using MercHavoc.Plugin.UI.Native.AfterAction;
using MercHavoc.Plugin.UI.Native.Contracts;
using MercHavoc.Plugin.UI.Native.Deployment;
using MercHavoc.Plugin.UI.Native.Encounters;
using MercHavoc.Plugin.UI.Native.Feedback;
using MercHavoc.Plugin.UI.Native.Hub;
using MercHavoc.Plugin.UI.Native.MissionEnd;
using MercHavoc.Plugin.Units;
using MercHavoc.Plugin.Worlds;
using Application = UnityEngine.Application;

namespace MercHavoc.Plugin;

/// <summary>
///     BepInEx entry point for MercHavoc. Applies the Harmony patches once; patches stay applied for the
///     lifetime of the process, independent of this component's GameObject.
/// </summary>
[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInDependency(CommonPlugin.Guid)]
[BepInDependency(AlliesPlugin.Guid)]
[BepInDependency(DamagePlugin.Guid)]
[BepInProcess("MechHavoc.exe")]
public sealed class MercHavocPlugin : BaseUnityPlugin
{
    internal static Harmony Harmony { get; } = new(MyPluginInfo.PLUGIN_GUID);

    internal static ILogger Log { get; private set; } = null!;

    private void Awake()
    {
        Log = new BepInExLoggerAdapter(Logger);
        Log.Info($"Loading {MyPluginInfo.PLUGIN_NAME} v{MyPluginInfo.PLUGIN_VERSION}");

        var failures = Patcher.ApplyPatches(typeof(MercHavocPlugin).Assembly, Harmony, Log);
        CommandRegistry.RegisterAll(typeof(MercHavocPlugin).Assembly, Log);
        OutfitSession.Initialize(Log, DocumentSerializerPatch.IsApplied(Harmony));
        VanillaProgression.Initialize(Log);
        var contentFolder = Path.GetDirectoryName(Info.Location)!;
        TraitContent.Initialize(Log, Path.Combine(contentFolder, TraitContent.FolderName));
        ItemVariantContent.Initialize(Log, Path.Combine(contentFolder, ItemVariantContent.FolderName));
        CardKeywordLines.Initialize(Log, Path.Combine(contentFolder, CardKeywordLines.FileName));
        ItemVariants.Initialize(Log);
        SpawnedWeapons.Initialize();
        ModdedUnits.Initialize(Log, Config);
        UnitVariants.Initialize(Log, Path.Combine(contentFolder, UnitVariants.FolderName));
        StartingScenarios.Initialize(Log, Path.Combine(contentFolder, StartingScenarios.FileName));
        OutfitSettingsContent.Initialize(Log, Path.Combine(contentFolder, OutfitSettingsContent.FileName));
        EconomyRates.Initialize(Log, Path.Combine(contentFolder, EconomyRates.FileName));
        BaseContent.Initialize(Log, Path.Combine(contentFolder, BaseContent.FileName));
        PilotContent.Initialize(Log, Path.Combine(contentFolder, PilotContent.FolderName));
        BaseArt.Initialize(Log, Path.Combine(contentFolder, BaseArt.FolderName));
        OutfitMarket.Initialize(Log, Path.Combine(contentFolder, OutfitMarket.FileName));
        OutfitDebrief.Initialize(Log, Path.Combine(contentFolder, OutfitDebrief.FileName));
        var slots = new SlotStore(OutfitSessionState.SlotsRoot(Application.persistentDataPath), Log);
        ActiveOutfit.Initialize(Log, slots);
        OutfitSquad.Initialize(Log, slots);
        // Before the autosave, so a refit committed as a mission loads is saved with it.
        UnitBay.Initialize(Log);
        UnitSections.Initialize(Log);
        UnitHull.Initialize(Log);
        UnitSpeed.Initialize(Log);
        UnitAbilities.Initialize(Log);
        CompanyAutosave.Initialize(Log);
        // Before the contract run, so the squad report is out before a contract settles.
        SquadDeployment.Initialize(Log);
        // After the section damage and the squad, so a unit is set up before it is hidden in its pod.
        SquadDrop.Initialize(Log, Harmony);
        // Before the rules, which check the imports the content names, and before what changes the mission's scene as it loads.
        UnitImports.Initialize(Log, Path.Combine(contentFolder, UnitImports.FileName));
        MapLayouts.Initialize(Log, contentFolder);
        ContractRules.Initialize(Log, contentFolder);
        LoadingTips.Initialize(Log, Path.Combine(contentFolder, LoadingTips.FileName));
        CommsLibrary.Initialize(Log, Path.Combine(contentFolder, CommsFile.FolderName));
        OutfitWorld.Initialize(Log, slots);
        OutfitWar.Initialize(Log, slots);
        OutfitEncounters.Initialize(Log);
        OutfitContracts.Initialize(Log, slots);
        // Before what reads the mission's scene as it loads.
        BuiltMap.Initialize(Log);
        TurnedMap.Initialize(Log);
        ContractRun.Initialize(Log);
        FireSupport.Initialize(Log);
        ForceDirector.Initialize(Log);
        AllyGroup.Initialize(Log);
        EnemyVehicles.Initialize(Log);
        CorelessKills.Initialize(Log);
        MissionComms.Initialize(Log);
        HudNotices.Initialize();
        SupportRows.Initialize(Log);
        WeaponStrips.Initialize(Log);
        EnemySpawns.Initialize(Log);
        MapEnemies.Initialize(Log);
        ContractOnlyMissions.Initialize(Log);
        ContractBoardMap.Initialize(Log);
        MissionEndScreen.Initialize(Log);
        MissionAbandon.Initialize(Log);
        SessionFlow.Initialize(Log, slots);
        TitleMenu.Create(Log);
        Notices.Initialize();
        TabPages.RegisterAll(typeof(MercHavocPlugin).Assembly, Log);
        // After VanillaProgression, which hides the vanilla content of the tabs this fills.
        MenuTabs.Initialize(Log);
        HoverCard.Initialize(Log);
        AfterActionScreen.Initialize(Log);
        EndedOutfitScreen.Initialize(Log);
        EncounterScreen.Initialize(Log);
        SquadSelection.Initialize(Log);
        SquadSelectionScreen.Initialize(Log);
        UI.Native.UnitBay.RefitScreen.Initialize(Log);
        FeedbackScreen.Initialize(Log, Path.Combine(Paths.ConfigPath, "MercHavoc", FeedbackFolder.FolderName));
        StatusBar.Initialize();
        if (SquadDeployment.IsAvailable)
            SquadKeys.Initialize(Log, Path.Combine(Paths.ConfigPath, "MercHavoc", SquadKeys.FileName));
        SquadKeyRows.Initialize(Log, Harmony);
        OutfitSettingsPage.Initialize(Log);
        SquadPanel.Create(Log, Config);
        OrderWheel.Create(Log);
        MenuBranding.Create(Log, Path.Combine(contentFolder, ReleaseNotesScreen.FileName));
        SteamStatsManagerPatch.Initialize(Log, Harmony);
        DialogueHandlerPatch.Initialize(Harmony);

        if (failures == 0)
            Log.Info($"{MyPluginInfo.PLUGIN_NAME} loaded");
        else
            Log.Error($"{MyPluginInfo.PLUGIN_NAME} loaded with {failures} patching failure(s); affected features are unavailable");
    }
}
