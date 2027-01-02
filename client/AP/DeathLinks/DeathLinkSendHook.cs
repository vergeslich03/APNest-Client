using System;
using System.Diagnostics.CodeAnalysis;
using HarmonyLib;
using Logger = APNestClient.ModLoader.Logger;

namespace APNestClient.AP.DeathLinks;

[HarmonyPatch(typeof(MissionManager), nameof(MissionManager.MarkMissionFailed), typeof(bool), typeof(MapEntity))]
[SuppressMessage("ReSharper", "UnusedMember.Global")]
[SuppressMessage("ReSharper", "InconsistentNaming")]
[SuppressMessage("ReSharper", "UnusedParameter.Global")]
public class DeathLinkSendHook
{
    public static event Action MissionFailed;

    // MarkMissionFailed can be hit more than once for the same failure, so it needs to ignore the second onwards, so no DL echoes are created
    public static void Prefix(MissionManager __instance, out bool __state)
    {
        __state = __instance.CurrentMissionState != null && __instance.CurrentMissionState.Failed;
    }

    public static void Postfix(MissionManager __instance, bool __state)
    {
        // consume the remote flag first, so it can't get stuck if the mission was already failed
        if (APSession.PendingRemoteDeathLink)
        {
            APSession.PendingRemoteDeathLink = false;
            return;
        }

        if (__state)
        {
            Logger.Msg("[DeathLink] MarkMissionFailed called on an already failed mission, ignoring.");
            return;
        }

        MissionFailed?.Invoke();
    }
}
