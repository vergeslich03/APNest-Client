using System;
using APNestClient.Data;
using APNestClient.Exception;
using APNestClient.Util;
using Il2CppInterop.Runtime;
using Il2CppSystem.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Logger = APNestClient.ModLoader.Logger;
using Object = UnityEngine.Object;

namespace APNestClient.ItemHandler;

public static class TrapHandler
{
    private const float CbtDefaultTime = 300f;
    private const string CbDefaultID = "APArtillery";
    
    private const int ValveSabotageMin = 2;
    private const int ValveSabotageMax = 5;

    private static UnityAction _pendingMoveFinished;

    private static int _lastSabotagedGeneration = -1;

    public static void HandleTrap(ItemInfo item)
    {
        switch (item.GameId)
        {
            case "TrapFillMagazine":
                HandleMagazineTrap();
                break;
            case "TrapEmergencyMove":
                HandleEmergencyMoveTrap();
                break;
            case "TrapCounterBattery":
                HandleCounterBatteryTrap();
                break;
            case "TrapSabotage":
                HandleSabotageTrap();
                break;
            default:
                throw new UnknownItemException("Trap not implemented: " + item.GameId + " | " + item.APName);
        }
    }
    
    private static void HandleMagazineTrap()
    {
        PunchcardDefinitionV2 starShellCard = GraphUtil.GetPunchcardDefinitionById("STARShell");
        ShellDefinition starShell = GraphUtil.FindFirstNode<State_AddShell>(starShellCard)?.Shell;
        if (starShell == null)
        {
            Logger.Warning("Could not resolve Shell 'STARShell' for magazine fill trap.");
            return;
        }
        
        ShellSlotPool shellSlotPool = Object.FindFirstObjectByType<ShellSlotPool>();

        if (shellSlotPool == null)
        {
            throw new ItemDeferredException("ShellSlotPool not found");
        }
        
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

    private static void HandleEmergencyMoveTrap()
    {
        PunchcardDefinitionV2 emergencyMoveCard = GraphUtil.GetPunchcardDefinitionById("MoveZone");
        State_MoveTurret moveNode = GraphUtil.FindFirstNode<State_MoveTurret>(emergencyMoveCard);
        FireMission fireMission = ItemReceiver.RequireInstance(FireMission.Instance, "Fire Mission");
        TurretController turretController = ItemReceiver.RequireInstance(TurretController.Instance, "Turret Controller");
        MissionManager missionManager = ItemReceiver.RequireInstance(MissionManager.Instance, "Mission Manager");

        if (moveNode == null || moveNode.LocationToMoveTo == null)
        {
            Logger.Warning("Could not find Move Turret Node (MoveZone)");
            return;
        }

        LocationSelection moveTarget = moveNode.LocationToMoveTo;
        Vector3[] gridBounds = fireMission.GetGridBounds();
        Vector3 targetPos;

        if (moveTarget.LocationType == LocationSelection.LocationTypes.Relative
            && moveTarget.RelativeTo == LocationSelection.RelativeReferenceTypes.Self
            && moveTarget.RelativeDirection == LocationSelection.RelativeDirections.RandomInRadius)
        {
            MapEntity self = new();
            self.Position = turretController.transform.localPosition;

            GridReference target = moveTarget.Resolve(fireMission, self, null, missionManager.CurrentMission, gridBounds);
            targetPos = target.GetLocation(gridBounds, moveTarget.UseFuzzyLocation);
        }
        else if (moveTarget.LocationType == LocationSelection.LocationTypes.Zone)
        {
            Zone targetZone = null;
            foreach (Zone zone in missionManager.CurrentMission.Zones)
            {
                if (zone.ID == moveTarget.ZoneID)
                {
                    targetZone = zone;
                    break;
                }
            }

            if (targetZone == null)
            {
                Logger.Warning("Could not find Zone '" + moveTarget.ZoneID + "' for Emergency Move");
                return;
            }

            GridReference moveGridRef = targetZone.GetRandomGridPosition(new());
            targetPos = moveGridRef.GetLocation(gridBounds);
        }
        else
        {
            Logger.Warning(
                "Emergency Move card uses unsupported location config: LocationType=" + moveTarget.LocationType
                + " RelativeTo=" + moveTarget.RelativeTo + " RelativeDirection=" + moveTarget.RelativeDirection);
            return;
        }

        // the card's teleprinter text resolves the turret position at print time, so register callback,
        // that fires on arrival to print the new position 
        System.Collections.Generic.HashSet<IntPtr> finishReports = CollectFinishReports(moveNode);

        turretController.MoveTurret(targetPos);
        CounterBatteryTimer.Instance?.PauseTimer(); // no need for the RequireInstance wrap, since we don't need to pause a timer that does not exist

        SubmitCardReports(emergencyMoveCard, finishReports, false);

        RunOnceOnTurretFinishMove(() =>
        {
            SubmitCardReports(emergencyMoveCard, finishReports, true);
        });

        Logger.Msg("Move trap complete.");
    }

    private static void HandleCounterBatteryTrap()
    {
        // Not every mission has a CounterBatteryTimer instance, it's only instantiated by
        // the mission's own State_StartTimer node once that node's trigger fires.
        // Interestingly enough, mission 1 and 3 don't have the node at all, while mission 2 does for some reason
        // (maybe mission 2 was originally planned as the CB introduction? Who knows).
        // This method spawns it ourselves if the node exists but hasn't fired yet.
        // if the game's own trigger fires later in the same mission,
        // CBTimerDuplicationHandler (Harmony patch on State_StartTimer.OnEnter) destroys whichever instance
        // goes stale so only one timer survives.
        CounterBatteryTimer cbtInstance = CbHelper.GetOrSpawnCbtTimer();
        cbtInstance.AddTime(CbtDefaultTime);
        
        FireMission fireMission = ItemReceiver.RequireInstance(FireMission.Instance, "Fire Mission");
        
        Il2CppSystem.Random spawnRand = new();
        Zone spawnZone = MissionUtil.RandomZone(EntityRoles.Enemy);
        GridReference gridRef = spawnZone.GetRandomGridPosition(spawnRand);
        Vector3 pos = gridRef.GetLocation(fireMission.GetGridBounds());

        MapEntity artyEntity = fireMission.CreateMapEntity(
            CbDefaultID,
            new("APArtillery"),
            0,
            pos,
            EntityRoles.Artillery | EntityRoles.Enemy,
            1,
            0,
            1,
            MapEntityStates.None,
            "Enemy Field Artillery"
        );
        fireMission.RegisterMapEntity(artyEntity);
        
        List<string> cbtLinesPrimary = new();
        List<string> cbtLinesSecondary = new();
        
        cbtLinesPrimary.Add("COUNTER BATTERY");
        cbtLinesPrimary.Add("COUNTER BATTERY");
        cbtLinesPrimary.Add("COUNTER BATTERY");
                
        cbtLinesSecondary.Add("------------------------------------");
        cbtLinesSecondary.Add("ENEMY ARTILLERY SPOTTED IN SECTOR " + gridRef.Location);
        cbtLinesSecondary.Add("------------------------------------");

        TeleprinterHelper.printTextOnTeleprinter(
            cbtLinesPrimary,
            TeleprinterType.Primary,
            Teleprinter.TeleprinterAlarmState.High
        );
        TeleprinterHelper.printTextOnTeleprinter(
            cbtLinesSecondary,
            TeleprinterType.Secondary,
            Teleprinter.TeleprinterAlarmState.High
        );
                
        cbtInstance.StartTimer();
    }

    private static void HandleSabotageTrap()
    {
        if (_lastSabotagedGeneration == MissionReadyGuard.MissionGeneration)
        {
            throw new ItemDeferredException("Mission already sabotaged");
        }
        
        DieselEngineController engine = Object.FindFirstObjectByType<DieselEngineController>();

        if (engine == null)
        {
            throw new ItemDeferredException("DieselEngineController not found");
        }
        
        if (!engine.EnginesRunning)
        {
            throw new ItemDeferredException("Engine is off already");
        }

        
        
        DieselEngineStateRelay relay = Object.FindFirstObjectByType<DieselEngineStateRelay>();
        if (relay == null)
        {
            throw new ItemDeferredException("DieselEngineStateRelay not found");
        }

        // pick the valves before changing any state, so a failure doesn't leave a half-applied sabotage
        System.Random rand = new();
        int numOfSabotagedValves = rand.Next(ValveSabotageMin, ValveSabotageMax + 1);// + 1 because it's excluding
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
        
        _lastSabotagedGeneration =  MissionReadyGuard.MissionGeneration;
        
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

    // Teleprinter nodes reachable from the move node's OnFinishedMoving exit (following their To chain).
    private static System.Collections.Generic.HashSet<IntPtr> CollectFinishReports(State_MoveTurret moveNode)
    {
        System.Collections.Generic.HashSet<IntPtr> finishReports = new();
        StateNode current = moveNode.GetConnectedNode<StateNode>("OnFinishedMoving");
        while (current != null && finishReports.Add(current.Pointer))
        {
            State_TeleprinterText teleprinterNode = current.TryCast<State_TeleprinterText>();
            current = teleprinterNode?.GetConnectedNode<StateNode>("To");
        }

        if (finishReports.Count == 0)
        {
            Logger.Warning("Emergency Move: no OnFinishedMoving connection found, printing all reports immediately");
        }

        return finishReports;
    }

    private static void SubmitCardReports(PunchcardDefinitionV2 card, System.Collections.Generic.HashSet<IntPtr> finishReports, bool onFinish)
    {
        foreach (Node node in card.Graph.nodes)
        {
            State_TeleprinterText teleprinterNode = node.TryCast<State_TeleprinterText>();
            if (teleprinterNode != null && finishReports.Contains(teleprinterNode.Pointer) == onFinish)
            {
                GraphUtil.SubmitTeleprinterReport(teleprinterNode, "");
            }
        }
    }

    private static void RunOnceOnTurretFinishMove(Action callback)
    {
        TurretController turretController = ItemReceiver.RequireInstance(TurretController.Instance, "Turret Controller");
        
        UnityEvent moveFinished = turretController.OnTurretFinishMove;

        if (_pendingMoveFinished != null)
        {
            moveFinished.RemoveListener(_pendingMoveFinished);
        }

        _pendingMoveFinished = (UnityAction)(() =>
        {
            moveFinished.RemoveListener(_pendingMoveFinished);
            _pendingMoveFinished = null;
            if (!MissionReadyGuard.IsReady())
            {
                return;
            }

            callback();
        });
        moveFinished.AddListener(_pendingMoveFinished);
    }
}