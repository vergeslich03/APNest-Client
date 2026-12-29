using System.Diagnostics.CodeAnalysis;
using HarmonyLib;

namespace APNestClient.Missions;

// Renders a gated mission's map card as locked, should the mission card for some reason be visible.
[HarmonyPatch(typeof(MapCard), "Init")]
[SuppressMessage("ReSharper", "UnusedMember.Local")]
[SuppressMessage("ReSharper", "InconsistentNaming")]
public class MapCardLockState
{
    static void Postfix(MapCard __instance, MissionGraph mission)
    {
        if (mission == null)
        {
            return;
        }

        if (MissionEntryGuard.MissingRequirements(mission.MissionID).Count == 0)
        {
            return;
        }

        if (__instance.OnState_NotUnlocked != null)
        {
            __instance.OnState_NotUnlocked.Invoke();
        }
    }
}
