using System;
using APNestClient.Exception;
using APNestClient.Util;
using Il2CppInterop.Runtime;
using Il2CppSystem.Collections.Generic;
using UnityEngine;
using Logger = APNestClient.ModLoader.Logger;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace APNestClient.ItemHandler;

public static class TrapHandler
{
    private const float CBT_DEFAULT_TIME = 300f;
    private const string CB_DEFAULT_ID = "APArtillery";
    
    private const int VALVE_SABOTAGE_MIN = 2;
    private const int VALVE_SABOTAGE_MAX = 5;
    
    public static void HandleMagazineTrap()
    {
        PunchcardDefinitionV2 starShellCard = GraphUtil.GetPunchcardDefinitionById("STARShell");
        ShellDefinition starShell = GraphUtil.FindFirstNode<ShellDefinition>(starShellCard);
        if (starShell == null)
        {
            Logger.Warning("Could not resolve Shell 'STARShell' for magazine fill trap.");
            return;
        }
        
        ShellSlotPool shellSlotPool = UnityEngine.Object.FindFirstObjectByType<ShellSlotPool>();
        try
        {
            while (
                shellSlotPool.InsertShell(
                    starShell,
                    ShellSlotPool.ShellInsertionMode.FillOneThenNext,
                    ShellSlotPool.ShellSource.Punchcard,
                    out _,
                    out _
                )
            ) {}
        }
        catch (Il2CppException)
        {
            Logger.Msg(("Magazine fill trap complete."));
        }
    }

    public static void HandleEmergencyMoveTrap()
    {
        PunchcardDefinitionV2 emergencyMoveCard = GraphUtil.GetPunchcardDefinitionById("MoveZone");
        LocationSelection moveTarget = GraphUtil.FindFirstNode<State_MoveTurret>(emergencyMoveCard).LocationToMoveTo;

        if (moveTarget == null)
        {
            Logger.Warning("Could not resolve move target for emergency move trap.");
            return;
        }

        if (
            moveTarget.LocationType == LocationSelection.LocationTypes.Relative
            && moveTarget.RelativeTo == LocationSelection.RelativeReferenceTypes.Self
            && moveTarget.RelativeDirection == LocationSelection.RelativeDirections.RandomInRadius
        )
        {
            float minDistance = moveTarget.DistanceMin.Get(null);
            float maxDistance = moveTarget.DistanceMax.Get(null);
            float distance = Random.Range(minDistance, maxDistance);
            
            float direction = Random.Range(0f, 360f) * Mathf.Deg2Rad;

            Vector3 currentPos = TurretController.Instance.transform.position;
            Vector3 offset = new Vector3(Mathf.Cos(direction) * distance, 0f, Mathf.Sin(direction) * distance);
            Vector3 targetPos =
                GridReference.ClampToGridBounds(currentPos + offset, FireMission.Instance.GetGridBounds());
            
            TurretController.Instance.MoveTurret(targetPos);
            
            GraphUtil.SubmitTeleprinterReport(emergencyMoveCard, "");
            
            return;
        }
        
        Logger.Warning(
            "Could not resolve relative move target for emergency move trap. Moving to random allied position."
        );

        Zone targetZone = MissionUtil.RandomZone(EntityRoles.Ally);
        Il2CppSystem.Random moveRand = new();
        GridReference moveGridRef = targetZone.GetRandomGridPosition(moveRand);
        Vector3 movePos = moveGridRef.GetLocation(FireMission.Instance.GetGridBounds());

        TurretController.Instance.MoveTurret(movePos);

        GraphUtil.SubmitTeleprinterReport(emergencyMoveCard, "");
        Logger.Msg(("Move trap complete."));
    }

    public static void HandleCounterBatteryTrap()
    {
        // Not every mission has a CounterBatteryTimer instance, it's only instantiated by
        // the mission's own State_StartTimer node once that node's trigger fires.
        // Interestingly enough, mission 1 and 3 don't have the node at all, while mission 2 does for some reason
        // (maybe mission 2 was originally planned as the CB introduction? Who knows).
        // This method spawns it ourselves if the node exists but hasn't fired yet.
        // if the game's own trigger fires later in the same mission,
        // CBTimerDuplicationHandler (Harmony patch on State_StartTimer.OnEnter) destroys whichever instance
        // goes stale so only one timer survives.
        CounterBatteryTimer cbtInstance = CBHelper.GetOrSpawnCbtTimer();
        cbtInstance.AddTime(CBT_DEFAULT_TIME);
        
        Il2CppSystem.Random spawnRand = new();
        Zone spawnZone = MissionUtil.RandomZone(EntityRoles.Enemy);
        GridReference gridRef = spawnZone.GetRandomGridPosition(spawnRand);
        Vector3 pos = gridRef.GetLocation(FireMission.Instance.GetGridBounds());

        MapEntity artyEntity = FireMission.Instance.CreateMapEntity(
            CB_DEFAULT_ID,
            new TextIdentifier("APArtillery"),
            0,
            pos,
            EntityRoles.Artillery | EntityRoles.Enemy,
            1,
            0,
            1,
            MapEntityStates.None,
            "Enemy Field Artillery"
        );
        FireMission.Instance.RegisterMapEntity(artyEntity);
        
        // List<string> cbtLinesPrimary = new List<string>();
        List<string> cbtLinesSecondary = new List<string>();
        
        // Probably not needed
        // cbtLinesPrimary.Add("COUNTER BATTERY");
        // cbtLinesPrimary.Add("COUNTER BATTERY");
        // cbtLinesPrimary.Add("COUNTER BATTERY");
                
        cbtLinesSecondary.Add("------------------------------------");
        cbtLinesSecondary.Add("ENEMY ARTILLERY SPOTTED IN SECTOR " + gridRef.Location);
        cbtLinesSecondary.Add("------------------------------------");

        // TeleprinterHelper.printTextOnTeleprinter(
        //     cbtLinesPrimary,
        //     TeleprinterType.Primary,
        //     Teleprinter.TeleprinterAlarmState.High
        // );
        TeleprinterHelper.printTextOnTeleprinter(
            cbtLinesSecondary,
            TeleprinterType.Secondary,
            Teleprinter.TeleprinterAlarmState.High
        );
                
        cbtInstance.StartTimer();
    }

    public static void HandleSabotageTrap()
    {
        
                DieselEngineController engine = Object.FindFirstObjectByType<DieselEngineController>();

                if (!engine.EnginesRunning)
                {
                    throw new ItemDeferredException("Engine is off already");
                }

                
                
                DieselEngineStateRelay relay = Object.FindFirstObjectByType<DieselEngineStateRelay>();
                if (relay == null)
                {
                    throw new NullReferenceException("DieselEngineStateRelay not found");
                }

                // pick the valves before changing any state, so a failure doesn't leave a half-applied sabotage
                System.Random rand = new();
                int numOfSabotagedValves = rand.Next(VALVE_SABOTAGE_MIN, VALVE_SABOTAGE_MAX + 1);// + 1 because it's excluding
                System.Collections.Generic.List<ValveController> valves = new();
                for (int i = 0; i < numOfSabotagedValves; i++)
                {
                    ValveController valve = HighPressureSystemManager.GetRandomRegisteredValveAcrossAllSystems();
                    if (valve == null)
                    {
                        throw new ItemDeferredException("No valid registered valve found");
                    }
                    valves.Add(valve);
                }

                relay.ForceEngineOff();
                foreach (ValveController valve in valves)
                {
                    valve.DamageValve();
                }
                
                List<string> sabotageLinesPrimary = new();
                List<string> sabotageLinesSecondary = new();
                
                sabotageLinesPrimary.Add("SABOTAGE");
                sabotageLinesPrimary.Add("SABOTAGE");
                sabotageLinesPrimary.Add("SABOTAGE");
                
                sabotageLinesSecondary.Add("----------------------------------------------------");
                sabotageLinesSecondary.Add("ANTI-MONARCHISTS HAVE SABOTAGED YOUR IRON NEST");
                sabotageLinesSecondary.Add("ENGINES HAVE BEEN DISABLED");
                sabotageLinesSecondary.Add("PRESSURE DROPS IN SEVERAL CRITICAL SYSTEMS DETECTED");
                sabotageLinesSecondary.Add("----------------------------------------------------");
                
                TeleprinterHelper.printTextOnTeleprinter(
                    sabotageLinesPrimary,
                    TeleprinterType.Primary,
                    Teleprinter.TeleprinterAlarmState.High
                );
                TeleprinterHelper.printTextOnTeleprinter(
                    sabotageLinesSecondary,
                    TeleprinterType.Secondary,
                    Teleprinter.TeleprinterAlarmState.High
                );
                
    }
}