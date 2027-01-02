using System;
using System.Diagnostics.CodeAnalysis;
using HarmonyLib;

namespace APNestClient.CounterBattery;

// this is needed, because I spawn a new instance of the CBTimer, which means, if the game spawns one, there are two
// instances of the Timer now. So if that happens I destroy my version and run everything through the game's.
[HarmonyPatch(typeof(State_StartTimer), "OnEnter")]
[SuppressMessage("ReSharper", "UnusedMember.Global")]
[SuppressMessage("ReSharper", "UnusedParameter.Global")]
[SuppressMessage("ReSharper", "InconsistentNaming")]
public class CBTimerDuplicationHandler
{
    private static CounterBatteryTimer _cbTimer;
    
    public static bool Prefix(State_StartTimer __instance)
    {
        try
        {
            if (CounterBatteryTimer.Instance != null)
            {
                _cbTimer = CounterBatteryTimer.Instance;
            }
        }
        catch (NullReferenceException)
        {
            _cbTimer = null;
        }
       
        
        return true;
    }

    public static void Postfix(State_StartTimer __instance)
    {
        if (_cbTimer != null && _cbTimer != CounterBatteryTimer.Instance)
        {
            UnityEngine.Object.Destroy(_cbTimer.gameObject);
        }

        _cbTimer = null;
    }
}