using System;
using System.Collections.Concurrent;
using System.IO;
using Il2CppInterop.Runtime;
using Il2CppSystem.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using KeyNotFoundException = System.Collections.Generic.KeyNotFoundException;
using Logger = APNestClient.ModLoader.Logger;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace APNestClient;

public class ItemReceiver
{
    private const float CBT_DEFAULT_TIME = 300f;
    private const string CB_DEFAULT_ID = "APArtillery";
    private const int VALVE_SABOTAGE_MIN = 2;
    private const int VALVE_SABOTAGE_MAX = 5;

    // only keeps a few entries for traps, that can only be triggered once per mission
    // originally debugging for Issue #22, but good nonetheless as to not make it too repetetive
    // I imagine starting every mission with closing valves and starting the engine gets old fast
    private const int ONCE_PER_MISSION_TRAP_QUEUE_LIMIT = 3;
    private static readonly System.Collections.Generic.HashSet<string> OncePerMissionTraps = new() { "TrapSabotage" };
    
    
    private string _itemQueueFile;
    private object _itemQueueLock = new();

    private LookupTables _lookupTable;

    private ConcurrentQueue<string> _itemQueue = new();
    private int _drainedMissionGeneration;

    private bool _sabotageThisMission = false;

    // while draining, re-queued items are only written to disk once at the end of the drain to conserve resources
    private bool _draining;
    private int _droppedDuringDrain;

    private static UnityAction _pendingMoveFinished;

    public ItemReceiver()
    {
        _itemQueueFile = Path.Combine(APSession.DataDirectory, "ItemQueue.txt");

        _lookupTable = new LookupTables(LookupTables.TableType.Items);
        APSession.ItemReceived += itemName => ProcessAPItem(itemName);
        APSession.SeedChanged += ClearQueue;

        if (!File.Exists(_itemQueueFile))
        {
            File.Create(_itemQueueFile).Close();
        }

        int dropped = 0;
        foreach (string queuedItem in File.ReadAllLines(_itemQueueFile))
        {
            if (!TryEnqueue(queuedItem))
            {
                dropped++;
            }
        }

        if (dropped > 0)
        {
            Logger.Warning("Dropped " + dropped + " surplus once-per-mission traps from the Item Queue");
            File.WriteAllLines(_itemQueueFile, _itemQueue);
        }
    }

    // enqueues the item unless it is a once-per-mission trap that is already queued often enough
    private bool TryEnqueue(string apItemName)
    {
        if (_lookupTable.ApItemNameToGameIdTable.TryGetValue(apItemName, out string gameId)
            && OncePerMissionTraps.Contains(gameId))
        {
            int alreadyQueued = 0;
            foreach (string queuedItem in _itemQueue)
            {
                if (queuedItem == apItemName)
                {
                    alreadyQueued++;
                }
            }

            if (alreadyQueued >= ONCE_PER_MISSION_TRAP_QUEUE_LIMIT)
            {
                return false;
            }
        }

        _itemQueue.Enqueue(apItemName);
        return true;
    }

    private void ClearQueue()
    {
        lock (_itemQueueLock)
        {
            _itemQueue.Clear();
            File.WriteAllLines(_itemQueueFile, _itemQueue);
        }

        Logger.Msg("Item Queue cleared for new seed.");
    }

    private void DrainQueue()
    {
        // only process what was queued before this drain started. Items that cannot be handled yet
        // are re-enqueued by ProcessAPItem, and must wait for the next mission instead of being dequeued again in the same loop.
        int itemsToProcess = _itemQueue.Count;
        _draining = true;
        _droppedDuringDrain = 0;
        try
        {
            for (int i = 0; i < itemsToProcess && _itemQueue.TryDequeue(out string itemName); i++)
            {
                ProcessAPItem(itemName);
            }
        }
        finally
        {
            _draining = false;
        }

        if (_droppedDuringDrain > 0)
        {
            Logger.Warning("Dropped " + _droppedDuringDrain + " surplus once-per-mission traps from the Item Queue");
        }

        lock (_itemQueueLock)
        {
            File.WriteAllLines(_itemQueueFile, _itemQueue);
        }
    }

    public void ProcessAPItem(string apItemName)
    {
        try
        {
            string itemName = _lookupTable.ApItemNameToGameIdTable[apItemName];

            Logger.Msg("Received Item: " + apItemName);

            
            if (itemName.StartsWith("Spawn"))
            {
                HandleSpawnItem(itemName);
                return;
            }

            if (itemName.StartsWith("Trap"))
            {
                HandleTrapItem(itemName);
                return;
            }

            HandlePunchcardItem(itemName);
        }
        catch (KeyNotFoundException)
        {
            Logger.Error("Unknown Item '" + apItemName + "'");
            return;
        }
        catch (Il2CppException)
        {
            Logger.Error("Unknown Item '" + apItemName + "'");
            return;
        }
        catch (NullReferenceException)
        {
            if (!TryEnqueue(apItemName))
            {
                if (_draining)
                {
                    _droppedDuringDrain++;
                }
                else
                {
                    Logger.Warning("Dropped '" + apItemName + "', already queued " + ONCE_PER_MISSION_TRAP_QUEUE_LIMIT + " times");
                }
                return;
            }

            if (_draining)
            {
                return;
            }

            lock (_itemQueueLock)
            {
                File.WriteAllLines(_itemQueueFile, _itemQueue);
            }
        }
    }

    // Some vanilla IDs carry stray leading/trailing whitespaces
    // (like "CYANShell ", "WPShell ") - Since I use the trimmed version, getting the in-game Ids throws an error on dict lookup
    private static PunchcardDefinitionV2 GetPunchcardDefinition(string id)
    {
        Dictionary<string, PunchcardDefinitionV2> allDefinitions = RequisitionConsoleManager.Instance.AllDefinitions;

        if (allDefinitions.TryGetValue(id, out PunchcardDefinitionV2 exactMatch))
        {
            return exactMatch;
        }

        foreach (KeyValuePair<string, PunchcardDefinitionV2> entry in allDefinitions)
        {
            if (entry.Key.Trim() == id)
            {
                return entry.Value;
            }
        }

        throw new System.Collections.Generic.KeyNotFoundException("No PunchcardDefinitionV2 found for '" + id);
    }

    private void HandlePunchcardItem(string punchcardName)
    {
        Logger.Msg("Processing Punchcard: " + punchcardName);

        // guard against duplicate punchcards
        if (ProgressionManager.Instance.IsCardUnlocked(punchcardName))
        {
            Logger.Msg("Punchcard already unlocked");
            return;
        }

        PunchcardDefinitionV2 punchcard = GetPunchcardDefinition(punchcardName);
        List<PunchcardDefinitionV2> punchcardList = new();
        punchcardList.Add(punchcard);

        PunchcardUnlockGuard.AllowNextUnlock = true;
        try
        {
            ProgressionManager.Instance.UnlockPunchcards(punchcardList.Cast<IEnumerable<PunchcardDefinitionV2>>());
        }
        finally
        {
            PunchcardUnlockGuard.AllowNextUnlock = false;
        }
        ProgressionManager.Instance.SaveProgression();
        RequisitionConsoleManager.Instance.AddNewCardsToDeck(punchcardList);

        Logger.Msg("Added Punchcard: " + punchcardName);

        RefreshMapCards();
    }

    // refresh mission map, so unlocks may be visible on mission finish
    private static void RefreshMapCards()
    {
        MapCardManager mapCardManager = Object.FindObjectOfType<MapCardManager>();
        if (mapCardManager == null)
        {
            return;
        }

        mapCardManager.UpdateMapCards();
    }

    private void HandleSpawnItem(string spawnName)
    {
        switch (spawnName)
        {
            case "SpawnPowderCharges":
            {
                Random rand = new();
                PowderChargeInventory.Instance.AddCharges(rand.Next(5, 26));
                break;
            }
            case "SpawnRequisitionPoints":
            {
                Random rand = new();
                MissionStatsTracker.Instance.AddRequisitionPoints(rand.Next(10, 151));
                break;
            }
            case "SpawnSpotter":
            {
                PunchcardDefinitionV2 spotterCard = GetPunchcardDefinition("Spotter");

                string spotterId = null;
                EntityRoles spotterRole = EntityRoles.Ally;
                TextIdentifier spotterDisplayName = null;
                int spotterHealth = 0;
                int spotterArmour = 0;
                string spotterIconID = null;
                MapEntityStates spotterState = MapEntityStates.None;
                
                foreach (Node node in spotterCard.Graph.nodes)
                {
                    State_SpawnMapEntity mapEntityCandidate = node.TryCast<State_SpawnMapEntity>();
                    if (mapEntityCandidate != null)
                    {
                        bool isSpotter = mapEntityCandidate.Role == EntityRoles.Spotter;
                        spotterId = mapEntityCandidate.ID;
                        spotterRole = mapEntityCandidate.Role;
                        spotterDisplayName = mapEntityCandidate.DisplayName;
                        spotterHealth = mapEntityCandidate.Health;
                        spotterArmour = mapEntityCandidate.Armour;
                        spotterIconID = mapEntityCandidate.Icon.ID;
                        spotterState = mapEntityCandidate.StartingState;
                        break;
                    }
                }

                if (spotterId == null)
                {
                    Logger.Warning("Could not find Spotter Node");
                    break;
                }

                List<Zone> allyZones = new();
                foreach (Zone zone in MissionManager.Instance.CurrentMission.Zones)
                {
                    if (zone.Role == EntityRoles.Ally)
                    {
                        allyZones.Add(zone);
                    }
                }

                if (allyZones.Count == 0)
                {
                    Logger.Warning("No Ally zone found, falling back to Zones[0]");
                    allyZones.Add(MissionManager.Instance.CurrentMission.Zones[0]);
                }

                Il2CppSystem.Random spawnRand = new();
                Zone spawnZone = allyZones[spawnRand.Next(allyZones.Count)];
                GridReference gridRef = spawnZone.GetRandomGridPosition(spawnRand);
                Vector3 pos = gridRef.GetLocation(FireMission.Instance.GetGridBounds());

                MapEntity spotterEntity = FireMission.Instance.CreateMapEntity(spotterId, spotterDisplayName, 0, pos, spotterRole, spotterHealth, spotterArmour, 0, spotterState, spotterIconID);
                FireMission.Instance.RegisterMapEntity(spotterEntity);

                foreach (Node node in spotterCard.Graph.nodes)
                {
                    State_TeleprinterText teleprinterNode = node.TryCast<State_TeleprinterText>();
                    if (teleprinterNode != null)
                    {
                        SubmitTeleprinterReport(teleprinterNode, spotterEntity.ID);
                    }
                }

                break;
            }
            case "SpawnLocationReport":
            {
                PunchcardDefinitionV2 convoyCard = GetPunchcardDefinition("LocationReport");

                string convoyId = null;
                EntityRoles convoyRole = EntityRoles.Ally;
                TextIdentifier convoyDisplayName = null;
                int convoyHealth = 0;
                int convoyArmour = 0;
                string convoyIconID = null;
                MapEntityStates convoyState = MapEntityStates.None;
                
                foreach (Node node in convoyCard.Graph.nodes)
                {
                    State_SpawnMapEntity mapEntityCandidate = node.TryCast<State_SpawnMapEntity>();
                    if (mapEntityCandidate != null)
                    {
                        bool isConvoy = mapEntityCandidate.Role == EntityRoles.Spotter;
                        convoyId = mapEntityCandidate.ID;
                        convoyRole = mapEntityCandidate.Role;
                        convoyDisplayName = mapEntityCandidate.DisplayName;
                        convoyHealth = mapEntityCandidate.Health;
                        convoyArmour = mapEntityCandidate.Armour;
                        convoyIconID = mapEntityCandidate.Icon.ID;
                        convoyState = mapEntityCandidate.StartingState;
                        break;
                    }
                }

                if (convoyId == null)
                {
                    Logger.Warning("Could not find LocationReport Node");
                    break;
                }

                List<Zone> allyZones = new();
                foreach (Zone zone in MissionManager.Instance.CurrentMission.Zones)
                {
                    if (zone.Role == EntityRoles.Ally)
                    {
                        allyZones.Add(zone);
                    }
                }

                if (allyZones.Count == 0)
                {
                    Logger.Warning("No Ally zone found, falling back to Zones[0]");
                    allyZones.Add(MissionManager.Instance.CurrentMission.Zones[0]);
                }

                Il2CppSystem.Random spawnRand = new();
                Zone spawnZone = allyZones[spawnRand.Next(allyZones.Count)];
                GridReference gridRef = spawnZone.GetRandomGridPosition(spawnRand);
                Vector3 pos = gridRef.GetLocation(FireMission.Instance.GetGridBounds());

                MapEntity convoyEntity = FireMission.Instance.CreateMapEntity(convoyId, convoyDisplayName, 0, pos, convoyRole, convoyHealth, convoyArmour, 0, convoyState, convoyIconID);
                FireMission.Instance.RegisterMapEntity(convoyEntity);

                foreach (Node node in convoyCard.Graph.nodes)
                {
                    State_TeleprinterText teleprinterNode = node.TryCast<State_TeleprinterText>();
                    if (teleprinterNode != null)
                    {
                        SubmitTeleprinterReport(teleprinterNode, convoyEntity.ID);
                    }
                }

                break;
            }
        }
    }
    
    private static void SubmitTeleprinterReport(State_TeleprinterText node, string entityId)
    {
        string text = node.Text != null ? node.Text.Get() : null;
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        foreach (State_TeleprinterText.StringReplacement replacement in node.EntityIDToReplace)
        {
            text = text.Replace(replacement.Text, entityId);
        }

        List<string> lines = FireMissionTokenProcessor.ProcessBlock(text, new Dictionary<string, GridReference>());
        Teleprinter printer = Teleprinter.GetTeleprinter(node.Printer);
        printer.SubmitLines(Guid.NewGuid().ToString(), lines.Cast<IEnumerable<string>>(), null, node.WaitUntilComplete);

        if (node.AlarmState != Teleprinter.TeleprinterAlarmState.None)
        {
            printer.SignalAlarm(node.AlarmState);
        }
    }

    private void HandleTrapItem(string trapName)
    {
        // traps touch a lot of live scene state (engine, valves, shell pool, map entities, etc.),
        // so they must only fire in a fully initialized, still running mission.
        if (!MissionReadyGuard.IsReady())
        {
            throw new NullReferenceException("Mission not ready for traps");
        }

        switch (trapName)
        {
            case "TrapFillMagazine":
            {
                PunchcardDefinitionV2 starShellCard = GetPunchcardDefinition("STARShell");
                ShellDefinition shell = null;
                foreach (Node node in starShellCard.Graph.nodes)
                {
                    State_AddShell shellCandidate = node.TryCast<State_AddShell>();
                    if (shellCandidate != null)
                    {
                        shell = shellCandidate.Shell;
                        break;
                    }
                }

                if (shell == null)
                {
                    Logger.Warning("Shell configured for Trap not found (STARShell)");
                    break;
                }
                
                ShellSlotPool shellSlotPool = UnityEngine.Object.FindFirstObjectByType<ShellSlotPool>();
                try
                {
                    bool inserted = true;
                    while (inserted)
                    {
                        inserted = shellSlotPool.InsertShell(
                            shell,
                            ShellSlotPool.ShellInsertionMode.FillOneThenNext,
                            ShellSlotPool.ShellSource.Punchcard,
                            out _,
                            out _
                        );
                    }
                }
                catch (Il2CppInterop.Runtime.Il2CppException)
                {
                    // game throws Error if the whole magazine is full instead of returning false
                    // Not sure if this is a bug or simply forgotten and handled via try/catch in game
                    Logger.Msg("Trap Magazine Fill completed");
                }

                break;
            }
            case "TrapEmergencyMove":
            {
                PunchcardDefinitionV2 emergencyMoveCard = GetPunchcardDefinition("MoveZone");

                State_MoveTurret moveNode = null;
                foreach (Node node in emergencyMoveCard.Graph.nodes)
                {
                    moveNode = node.TryCast<State_MoveTurret>();
                    if (moveNode != null)
                    {
                        break;
                    }
                }

                if (moveNode == null || moveNode.LocationToMoveTo == null)
                {
                    Logger.Warning("Could not find Move Turret Node (MoveZone)");
                    break;
                }

                LocationSelection moveTarget = moveNode.LocationToMoveTo;
                Vector3[] gridBounds = FireMission.Instance.GetGridBounds();
                Vector3 targetPos;

                if (moveTarget.LocationType == LocationSelection.LocationTypes.Relative
                    && moveTarget.RelativeTo == LocationSelection.RelativeReferenceTypes.Self
                    && moveTarget.RelativeDirection == LocationSelection.RelativeDirections.RandomInRadius)
                {
                    MapEntity self = new MapEntity();
                    self.Position = TurretController.Instance.transform.localPosition;

                    GridReference target = moveTarget.Resolve(FireMission.Instance, self, null, MissionManager.Instance.CurrentMission, gridBounds);
                    targetPos = target.GetLocation(gridBounds, moveTarget.UseFuzzyLocation);
                }
                else if (moveTarget.LocationType == LocationSelection.LocationTypes.Zone)
                {
                    Zone targetZone = null;
                    foreach (Zone zone in MissionManager.Instance.CurrentMission.Zones)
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
                        break;
                    }

                    GridReference moveGridRef = targetZone.GetRandomGridPosition(new Il2CppSystem.Random());
                    targetPos = moveGridRef.GetLocation(gridBounds);
                }
                else
                {
                    Logger.Warning(
                        "Emergency Move card uses unsupported location config: LocationType=" + moveTarget.LocationType
                        + " RelativeTo=" + moveTarget.RelativeTo + " RelativeDirection=" + moveTarget.RelativeDirection);
                    break;
                }

                // the card's teleprinter text resolves the turret position at print time, so register callback,
                // that fires on arrival to print the new position 
                System.Collections.Generic.HashSet<IntPtr> finishReports = CollectFinishReports(moveNode);

                TurretController.Instance.MoveTurret(targetPos);
                CounterBatteryTimer.Instance?.PauseTimer();

                SubmitCardReports(emergencyMoveCard, finishReports, false);

                RunOnceOnTurretFinishMove(() =>
                {
                    CounterBatteryTimer.Instance?.UnpauseTimer();
                    SubmitCardReports(emergencyMoveCard, finishReports, true);
                });

                break;
            }
            case "TrapCounterBattery":
            {
                // bail out on those two missions, since they are not built for CB and do not have the ordnance for it.
                if (TutorialGuard.IsTutorial())
                {
                    throw new NullReferenceException("Mission 1 or 2 are not completable with CBT");
                }
                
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

                List<Zone> enemyZones = new();
                foreach (Zone zone in MissionManager.Instance.CurrentMission.Zones)
                {
                    if (zone.Role == EntityRoles.Enemy)
                    {
                        enemyZones.Add(zone);
                    }
                }

                if (enemyZones.Count == 0)
                {
                    Logger.Warning("No Enemy zone found, falling back to Zones[0]");
                    enemyZones.Add(MissionManager.Instance.CurrentMission.Zones[0]);
                }
                
                Il2CppSystem.Random spawnRand = new();
                Zone spawnZone = enemyZones[spawnRand.Next(enemyZones.Count)];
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

                List<string> cbtLinesPrimary = new List<string>();
                List<string> cbtLinesSecondary = new List<string>();
                
                cbtLinesPrimary.Add("COUNTER BATTERY");
                cbtLinesPrimary.Add("COUNTER BATTERY");
                cbtLinesPrimary.Add("COUNTER BATTERY");
                
                cbtLinesSecondary.Add("------------------------------------");
                cbtLinesSecondary.Add("ENEMY ARTILLERY SPOTTED IN SECTOR " + gridRef.Location);
                cbtLinesSecondary.Add("------------------------------------");

                TeleprinterHelper.printTextOnPrimary(cbtLinesPrimary, Teleprinter.TeleprinterAlarmState.High);
                TeleprinterHelper.printTextOnSecondary(cbtLinesPrimary, Teleprinter.TeleprinterAlarmState.High);
                
                cbtInstance.StartTimer();

                break;
            }
            case "TrapSabotage":
            {
                // bail out on those two missions, since the right gun valves cannot be repaired.
                if (TutorialGuard.IsTutorial())
                {
                    throw new NullReferenceException("valves on right gun cannot be repaired in Mission 1 or 2");
                }
                
                DieselEngineController engine = Object.FindFirstObjectByType<DieselEngineController>();

                if (!engine.EnginesRunning)
                {
                    throw new NullReferenceException("Engine is off already");
                }

                if (_sabotageThisMission)
                {
                    throw new NullReferenceException("Sabotaged already");
                }
                
                DieselEngineStateRelay relay = Object.FindFirstObjectByType<DieselEngineStateRelay>();
                if (relay == null)
                {
                    throw new NullReferenceException("DieselEngineStateRelay not found");
                }

                // pick the valves before changing any state, so a failure doesn't leave a half-applied sabotage
                Random rand = new();
                int numOfSabotagedValves = rand.Next(VALVE_SABOTAGE_MIN, VALVE_SABOTAGE_MAX + 1);// + 1 because it's excluding
                System.Collections.Generic.List<ValveController> valves = new();
                for (int i = 0; i < numOfSabotagedValves; i++)
                {
                    ValveController valve = HighPressureSystemManager.GetRandomRegisteredValveAcrossAllSystems();
                    if (valve == null)
                    {
                        throw new NullReferenceException("No valid registered valve found");
                    }
                    valves.Add(valve);
                }

                _sabotageThisMission = true;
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
                
                TeleprinterHelper.printTextOnPrimary(sabotageLinesPrimary, Teleprinter.TeleprinterAlarmState.High);
                TeleprinterHelper.printTextOnSecondary(sabotageLinesSecondary, Teleprinter.TeleprinterAlarmState.High);
                
                break;
            }
        }
    }

    // drains the item queue once per mission, as soon as that mission is fully initialized
    public void ProcessPendingMissionLoad()
    {
        int generation = MissionReadyGuard.MissionGeneration;
        if (generation == _drainedMissionGeneration || !MissionReadyGuard.IsReady())
        {
            return;
        }

        _drainedMissionGeneration = generation;
        _sabotageThisMission = false;
        DrainQueue();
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
                SubmitTeleprinterReport(teleprinterNode, "");
            }
        }
    }

    private static void RunOnceOnTurretFinishMove(System.Action callback)
    {
        UnityEvent moveFinished = TurretController.Instance.OnTurretFinishMove;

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
