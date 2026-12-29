using System.Diagnostics.CodeAnalysis;
using System.IO;
using APNestClient.ModLoader;
using HarmonyLib;

namespace APNestClient.Progression;

[HarmonyPatch(typeof(ProgressionManager), "ProgressionSaveRoot", MethodType.Getter)]
[SuppressMessage("ReSharper", "UnusedMember.Local")]
[SuppressMessage("ReSharper", "RedundantAssignment")]
[SuppressMessage("ReSharper", "InconsistentNaming")]
public class ProgressionSaveRedirect
{
    static bool Prefix(ref string __result)
    {
        __result = Path.Combine(ModLoaderPaths.DataDirectory, "APNestClient", "ProgressionSave");
        return false;
    }
}
