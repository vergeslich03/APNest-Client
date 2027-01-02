using System;
using System.Collections.Generic;
using APNestClient.AP;
using HarmonyLib;
using UnityEngine.InputSystem;
using Logger = APNestClient.ModLoader.Logger;

namespace APNestClient.Debugging;

// Debug hotkeys, only polled when DebugMode is enabled in the config.
// Every binding lives in Bindings, so adding a debug action is one line there.
public static class DebugTools
{
    private readonly record struct Binding(Key Key, bool Ctrl, string Label, Action Action);

    // AP item names as in DataHolders, routed through ItemReceiver.ProcessAPItem so the
    // debug spawn takes the exact same path (lookup, handler, logging) as a real AP item.
    private static readonly string[] SpawnableItems =
    {
        "Requisition - Spotter",
        "Requisition - Location Report",
        "Requisition - Powder Charges",
        "Requisition - Requisition Points",
        "Trap - Emergency Move",
        "Trap - Magazine Filler",
        "Trap - Sabotage",
        "Trap - Counter-Battery",
    };

    private static readonly Key[] DigitKeys =
    {
        Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8,
    };

    private static readonly List<Binding> Bindings = BuildBindings();

    private static ItemReceiver _itemReceiver;
    private static bool _forceAllMedals;

    public static bool ForceAllMedals => _forceAllMedals;

    public static void Init(ItemReceiver itemReceiver)
    {
        _itemReceiver = itemReceiver;

        Logger.Warning("Debug mode enabled, hotkeys:");
        foreach (Binding binding in Bindings)
        {
            Logger.Warning("  " + (binding.Ctrl ? "Ctrl+" : "") + binding.Key + ": " + binding.Label);
        }
    }

    private static List<Binding> BuildBindings()
    {
        List<Binding> bindings = new()
        {
            new Binding(Key.F10, false, "Finish mission with all Gold medals", FinishMissionGold),
            new Binding(Key.Digit9, true, "Log current mission zones", LogZones),
        };

        for (int i = 0; i < SpawnableItems.Length; i++)
        {
            string apItemName = SpawnableItems[i];
            bindings.Add(new Binding(DigitKeys[i], true, "Spawn '" + apItemName + "'", () => SpawnItem(apItemName)));
        }

        return bindings;
    }

    // must be called from the main thread
    public static void PollHotkey()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        bool ctrlHeld = keyboard.ctrlKey.isPressed;
        foreach (Binding binding in Bindings)
        {
            if (binding.Ctrl == ctrlHeld && keyboard[binding.Key].wasPressedThisFrame)
            {
                binding.Action();
            }
        }
    }

    private static bool IsMissionRunning(out MissionManager missionManager)
    {
        missionManager = MissionManager.Instance;
        return missionManager != null && missionManager.CurrentMission != null && missionManager.CurrentMissionState != null;
    }

    public static void FinishMissionGold()
    {
        if (!IsMissionRunning(out MissionManager missionManager))
        {
            Logger.Warning("[Debug] No mission running, nothing to finish.");
            return;
        }

        if (missionManager.CurrentMissionState.Failed)
        {
            Logger.Warning("[Debug] Current mission is already failed, not finishing it.");
            return;
        }

        Logger.Msg("[Debug] Finishing mission '" + missionManager.CurrentMission.MissionID + "' with all Gold medals.");

        _forceAllMedals = true;
        try
        {
            if (!missionManager.CurrentMissionState.Complete)
            {
                missionManager.MarkMissionComplete(true);
            }
            missionManager.FinishMission();
        }
        finally
        {
            _forceAllMedals = false;
        }
    }

    // Outside a mission the item handlers fail and ProcessAPItem would park the item in the
    // persistent ItemQueue.txt, firing it on the next real mission - so refuse instead.
    public static void SpawnItem(string apItemName)
    {
        if (!IsMissionRunning(out _))
        {
            Logger.Warning("[Debug] No mission running, not spawning '" + apItemName + "'.");
            return;
        }

        if (_itemReceiver == null)
        {
            Logger.Warning("[Debug] DebugTools not initialized, cannot spawn '" + apItemName + "'.");
            return;
        }

        Logger.Msg("[Debug] Spawning '" + apItemName + "'.");
        _itemReceiver.ProcessAPItem(apItemName);
    }

    public static void LogZones()
    {
        if (!IsMissionRunning(out MissionManager missionManager))
        {
            Logger.Warning("[Debug] No mission running, no zones to log.");
            return;
        }

        var zones = missionManager.CurrentMission.Zones;
        Logger.Msg("[Debug] Mission '" + missionManager.CurrentMission.MissionID + "' has " + zones.Count + " zone(s):");
        foreach (Zone zone in zones)
        {
            Logger.Msg("  id=" + zone.ID + " role=" + zone.Role + " shape=" + zone.ZoneShape);
        }
    }
}

[HarmonyPatch(typeof(MedalConditionSet), nameof(MedalConditionSet.Resolve))]
public static class DebugForceMedalConditionHook
{
    static bool Prefix(ref bool __result)
    {
        if (!DebugTools.ForceAllMedals)
        {
            return true;
        }

        __result = true;
        return false;
    }
}
