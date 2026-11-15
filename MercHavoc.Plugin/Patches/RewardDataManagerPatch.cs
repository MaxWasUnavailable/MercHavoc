using System;
using System.Collections.Generic;
using HarmonyLib;
using ManagerData;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using UnityEngine;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Strips vanilla resources from mission rewards in merc mode. Reward rows keep their type and count (the mission
///     end banner depends on the mission row), but carry no resources.
/// </summary>
[Feature(VanillaProgression.RewardsFeature)]
[HarmonyPatch(typeof(RewardDataManager), nameof(RewardDataManager.AddReward))]
internal static class RewardDataManagerPatch
{
    private static readonly Dictionary<RewardData, RewardData> WithoutResourcesByReward = new();

    [HarmonyPrefix]
    private static void AddRewardPrefix(ref RewardData rewardData)
    {
        if (!MercMode.State.IsActive || rewardData == null || rewardData.ResourceRewards == null ||
            rewardData.ResourceRewards.Count == 0)
            return;

        try
        {
            rewardData = WithoutResources(rewardData);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error($"Failed to strip resources from reward '{rewardData.name}'", e);
        }
    }

    private static RewardData WithoutResources(RewardData reward)
    {
        if (WithoutResourcesByReward.TryGetValue(reward, out var stripped) && stripped != null)
            return stripped;

        stripped = ScriptableObject.CreateInstance<RewardData>();
        stripped.name = reward.name;
        stripped.hideFlags = HideFlags.DontUnloadUnusedAsset;
        stripped.Type = reward.Type;
        stripped.IsRewardModifier = reward.IsRewardModifier;
        stripped.RewardModifier = reward.RewardModifier;
        stripped.ResourceRewards = new List<PlayerResource>();
        WithoutResourcesByReward[reward] = stripped;
        return stripped;
    }
}
