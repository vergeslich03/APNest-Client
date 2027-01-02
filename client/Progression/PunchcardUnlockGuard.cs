using System.Diagnostics.CodeAnalysis;
using HarmonyLib;

namespace APNestClient.Progression;

// make sure only the clients calls go through, so AP handles unlocks
[HarmonyPatch(typeof(ProgressionManager), "UnlockPunchcards")]
[SuppressMessage("ReSharper", "UnusedMember.Local")]
[SuppressMessage("ReSharper", "InconsistentNaming")]
public class PunchcardUnlockGuard
{
    public static bool AllowNextUnlock;

    static bool Prefix(ref Il2CppSystem.Collections.Generic.List<string> __result)
    {
        if (AllowNextUnlock)
        {
            return true;
        }

        __result = new();
        return false;
    }
}
