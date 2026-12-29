using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using APNestClient.Data;
using APNestClient.ModLoader;
using HarmonyLib;

namespace APNestClient.AP;

[HarmonyPatch(typeof(MissionManager), "FinishMission")]
[SuppressMessage("ReSharper", "UnusedMember.Local")]
[SuppressMessage("ReSharper", "InconsistentNaming")]
public class MedalAchievedChecks
{
    public static event Action<string> LocationCompleted;

    private static IReadOnlyDictionary<string, string> _medalLookupDict = DataHolders.MedalLocationsByGameKey;
    
    static void Prefix(MissionManager __instance,
        out (MissionGraph mission, MissionManager.MissionState state) __state)
    {
        __state = (__instance.CurrentMission, __instance.CurrentMissionState);
    }

    static void Postfix((MissionGraph mission, MissionManager.MissionState state) __state)
    {
        foreach (var medal in __state.state.Medals)
        {
            string displayName = "<unknown category>";
            foreach (var category in __state.mission.Medals)
            {
                if (category.id == medal.Key)
                {
                    displayName = category.displayNameV2.Get();
                    break;
                }
            }

            for (var type = 1; type <= medal.Value; type++)
            {
                MedalTier tier = (MedalTier)type;
                string medalTierId = __state.mission.MissionID + "-" + displayName + "-" + tier;

                if (!_medalLookupDict.ContainsKey(medalTierId))
                {
                    Logger.Warning(
                        "No AP location mapped for medal '" + medalTierId
                        + "' (raw category id: " + medal.Key + ") - skipping");
                    continue;
                }

                string apLocationName = _medalLookupDict[medalTierId];

                LocationCompleted?.Invoke(apLocationName);
            }
        }
    }
}