using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using APNestClient.Data;
using APNestClient.ModLoader;
using HarmonyLib;

namespace APNestClient;

[HarmonyPatch(typeof(MissionManager), nameof(MissionManager.MarkMissionComplete), new []{ typeof(bool), typeof(MapEntity) })]
[SuppressMessage("ReSharper", "UnusedMember.Local")]
[SuppressMessage("ReSharper", "InconsistentNaming")]
public class MissionCompleteChecks
{
    public static event Action<string> LocationCompleted;
    private static IReadOnlyDictionary<string, MissionInfo> _missions = DataHolders.MissionsByGameId;
    
    static void Postfix(MissionManager __instance)
    {
        var currentMission = __instance.CurrentMission.MissionID;
        Logger.Msg("MissionCompleteCheck: " + currentMission);
        LocationCompleted?.Invoke(_missions[currentMission].APName);
    }
}