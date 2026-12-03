using System;
using System.Collections.Generic;
using APNestClient.ModLoader;
using HarmonyLib;

namespace APNestClient;

[HarmonyPatch(typeof(MissionManager), nameof(MissionManager.MarkMissionComplete), new []{ typeof(bool), typeof(MapEntity) })]
public class MissionCompleteChecks
{
    public static event Action<string> LocationCompleted;
    private static Dictionary<string, string> _lookupTable = new LookupTables(LookupTables.TableType.MissionLocations).MissionNameToAPLocationNameTable;
    
    static void Postfix(MissionManager __instance)
    {
        var currentMission = __instance.CurrentMission.MissionID;
        Logger.Msg("MissionCompleteCheck: " + currentMission);
        LocationCompleted?.Invoke(_lookupTable[currentMission]);
    }
}