using System.Diagnostics.CodeAnalysis;
using HarmonyLib;
using Il2CppSystem;
using Il2CppSystem.Collections.Generic;

namespace APNestClient.CounterBattery;

[HarmonyPatch(typeof(EntityLocation), "OnEntityStateChanged")]
[SuppressMessage("ReSharper", "UnusedMember.Global")]
[SuppressMessage("ReSharper", "InconsistentNaming")]
[SuppressMessage("ReSharper", "UnusedParameter.Global")]
public class CbTimerStopHandler
{
    public static void Postfix(EntityLocation __instance, MapEntityStates oldState, MapEntityStates newState)
    {
        if (!newState.Has(MapEntityStates.Destroyed))
        {
            return;
        }

        if (!__instance.Entity.Role.Has(EntityRoles.Artillery) || !__instance.Entity.Role.Has(EntityRoles.Enemy))
        {
            return;
        }

        bool remainingCB = false;
        
        foreach (MapEntity mapEntity in FireMission.Instance.Entities.Values)
        {
            if (mapEntity.Role.Has(EntityRoles.Artillery) && mapEntity.Role.Has(EntityRoles.Enemy))
            {
                if (mapEntity.IsAlive)
                {
                    // ReSharper disable once RedundantAssignment
                    remainingCB = true;
                    return;
                }
            }
        }

        // ReSharper disable once ConditionIsAlwaysTrueOrFalse
        if (!remainingCB)
        {
            CounterBatteryTimer.Instance?.PauseTimer();
            Teleprinter.GetTeleprinter(Teleprinter.Teleprinters.Secondary).ClearAlarm();
            Teleprinter primaryTp = Teleprinter.GetTeleprinter(Teleprinter.Teleprinters.Primary);
                
            List<string> cbtLines = new();
                
            cbtLines.Add("All Counter-Battery assets destroyed. Good Work Operator!");

            primaryTp.ClearAlarm();
            primaryTp.SignalAlarm(Teleprinter.TeleprinterAlarmState.Sucess);
            primaryTp
                .SubmitLines(
                    Guid.NewGuid().ToString(),
                    cbtLines.Cast<IEnumerable<string>>()
                );   
        }
    }
}