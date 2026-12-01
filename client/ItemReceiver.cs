using System;
using System.Collections.Concurrent;
using System.IO;
using APNestClient.Data;
using APNestClient.Exception;
using APNestClient.ItemHandler;
using APNestClient.Util;
using Il2CppInterop.Runtime;
using Il2CppSystem.Collections.Generic;
using UnityEngine;
using KeyNotFoundException = System.Collections.Generic.KeyNotFoundException;
using Logger = APNestClient.ModLoader.Logger;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace APNestClient;

public class ItemReceiver
{
    // only keeps a few entries for traps, that can only be triggered once per mission
    // originally debugging for Issue #22, but good nonetheless as to not make it too repetitive
    // I imagine starting every mission with closing valves and starting the engine gets old fast
    private const int ONCE_PER_MISSION_TRAP_QUEUE_LIMIT = 3;
    private static readonly System.Collections.Generic.HashSet<string> OncePerMissionTraps = new() { "TrapSabotage" };
    
    
    private string _itemQueueFile;
    private object _itemQueueLock = new();

    private IReadOnlyDictionary<string, ItemInfo> _items;

    private ConcurrentQueue<string> _itemQueue = new();
    private int _drainedMissionGeneration;

    private bool _sabotageThisMission = false;

    // while draining, re-queued items are only written to disk once at the end of the drain to conserve resources
    private bool _draining;
    private int _droppedDuringDrain;

    public ItemReceiver()
    {
        _itemQueueFile = Path.Combine(APSession.DataDirectory, "ItemQueue.txt");

        System.Collections.Generic.IReadOnlyDictionary<string, ItemInfo> _items = DataHolders.ItemsByApName;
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
        if (_items.ContainsKey(apItemName))
        {
            string gameId = _items[apItemName].GameId;

            if (OncePerMissionTraps.Contains(gameId))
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
            string itemName = _items[apItemName].GameId;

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

    private void HandlePunchcardItem(string punchcardName)
    {
        Logger.Msg("Processing Punchcard: " + punchcardName);

        // guard against duplicate punchcards
        if (ProgressionManager.Instance.IsCardUnlocked(punchcardName))
        {
            Logger.Msg("Punchcard already unlocked");
            return;
        }

        PunchcardDefinitionV2 punchcard = GraphUtil.GetPunchcardDefinitionById(punchcardName);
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
                PunchcardDefinitionV2 spotterCard = GraphUtil.GetPunchcardDefinitionById("Spotter");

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

                Il2CppSystem.Random spawnRand = new();
                Zone spawnZone = MissionUtil.RandomZone(spotterRole);
                GridReference gridRef = spawnZone.GetRandomGridPosition(spawnRand);
                Vector3 pos = gridRef.GetLocation(FireMission.Instance.GetGridBounds());

                MapEntity spotterEntity = FireMission.Instance.CreateMapEntity(spotterId, spotterDisplayName, 0, pos, spotterRole, spotterHealth, spotterArmour, 0, spotterState, spotterIconID);
                FireMission.Instance.RegisterMapEntity(spotterEntity);

                GraphUtil.SubmitTeleprinterReport(spotterCard, spotterEntity.ID);

                break;
            }
            case "SpawnLocationReport":
            {
                PunchcardDefinitionV2 convoyCard = GraphUtil.GetPunchcardDefinitionById("LocationReport");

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

                Il2CppSystem.Random spawnRand = new();
                Zone spawnZone = MissionUtil.RandomZone(convoyRole);
                GridReference gridRef = spawnZone.GetRandomGridPosition(spawnRand);
                Vector3 pos = gridRef.GetLocation(FireMission.Instance.GetGridBounds());

                MapEntity convoyEntity = FireMission.Instance.CreateMapEntity(convoyId, convoyDisplayName, 0, pos, convoyRole, convoyHealth, convoyArmour, 0, convoyState, convoyIconID);
                FireMission.Instance.RegisterMapEntity(convoyEntity);

                GraphUtil.SubmitTeleprinterReport(convoyCard, convoyEntity.ID);

                break;
            }
        }
    }

    private void HandleTrapItem(string trapName)
    {
        // most of the traps either don't work in or break mission 1 and 2, so skip traps for those 
        if (TutorialGuard.IsTutorial())
        {
            throw new ItemDeferredException("Mission 1 or 2 are not intended for traps.");
        }
        
        // traps touch a lot of live scene state (engine, valves, shell pool, map entities, etc.),
        // so they must only fire in a fully initialized, still running mission.
        if (!MissionReadyGuard.IsReady())
        {
            throw new ItemDeferredException("Mission not ready for traps");
        }

        switch (trapName)
        {
            case "TrapFillMagazine":
            {
                TrapHandler.HandleMagazineTrap();
                break;
            }
            case "TrapEmergencyMove":
            {
                TrapHandler.HandleEmergencyMoveTrap();
                break;
            }
            case "TrapCounterBattery":
            {
               TrapHandler.HandleCounterBatteryTrap();
                break;
            }
            case "TrapSabotage":
            {
                if (_sabotageThisMission)
                {
                    throw new ItemDeferredException("Sabotaged already");
                }
                
                TrapHandler.HandleSabotageTrap();
                _sabotageThisMission = true;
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
}
