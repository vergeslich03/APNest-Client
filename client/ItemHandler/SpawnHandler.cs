using APNestClient.Data;
using APNestClient.Util;
using UnityEngine;
using Logger = APNestClient.ModLoader.Logger;

namespace APNestClient.ItemHandler;

public static class SpawnHandler
{
    private const int PowderChargesMin = 5;
    private const int PowderChargesMax = 25;
    private const int RequisitionSlipsMin = 10;
    private const int RequisitionSlipsMax= 150;
    
    public static void HandleSpawn(ItemInfo item)
    {
        FireMission fireMission = ItemReceiver.RequireInstance(FireMission.Instance, "Fire Mission");
        
        switch (item.GameId)
        {
            case "SpawnSpotter":
            {
                HandleSpotter(fireMission);
                break;
            }
            case "SpawnLocationReport":
            {
                HandleLocationReport(fireMission);
                break;
            }
            case "SpawnPowderCharges":
            {
                HandlePowderChargeSpawn();
                break;
            }
            case "SpawnRequisitionPoints":
            {
                HandleRequisitionPointSpawn();
                break;
            }
        }
    }

    private static void HandleSpotter(FireMission fireMission)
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
            return;
        }

        Il2CppSystem.Random spawnRand = new();
        Zone spawnZone = MissionUtil.RandomZone(spotterRole);
        GridReference gridRef = spawnZone.GetRandomGridPosition(spawnRand);
        Vector3 pos = gridRef.GetLocation(fireMission.GetGridBounds());

        MapEntity spotterEntity = fireMission.CreateMapEntity(spotterId, spotterDisplayName, 0, pos, spotterRole, spotterHealth, spotterArmour, 0, spotterState, spotterIconID);
        fireMission.RegisterMapEntity(spotterEntity);

        GraphUtil.SubmitTeleprinterReport(spotterCard, spotterEntity.ID);
    }

    private static void HandleLocationReport(FireMission fireMission)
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
            return;
        }
        
        Il2CppSystem.Random spawnRand = new();
        Zone spawnZone = MissionUtil.RandomZone(convoyRole);
        GridReference gridRef = spawnZone.GetRandomGridPosition(spawnRand);
        Vector3 pos = gridRef.GetLocation(fireMission.GetGridBounds());

        MapEntity convoyEntity = fireMission.CreateMapEntity(convoyId, convoyDisplayName, 0, pos, convoyRole, convoyHealth, convoyArmour, 0, convoyState, convoyIconID);
        fireMission.RegisterMapEntity(convoyEntity);

        GraphUtil.SubmitTeleprinterReport(convoyCard, convoyEntity.ID);
    }

    private static void HandlePowderChargeSpawn()
    {
        PowderChargeInventory powderInventory = ItemReceiver.RequireInstance(PowderChargeInventory.Instance, "Powder Charge Inventory");
                
        System.Random rand = new();
        powderInventory.AddCharges(rand.Next(PowderChargesMin, PowderChargesMax + 1));
    }

    private static void HandleRequisitionPointSpawn()
    {
        MissionStatsTracker statsTracker = ItemReceiver.RequireInstance(MissionStatsTracker.Instance, "Mission Stats Tracker");
                
        System.Random rand = new();
        statsTracker.AddRequisitionPoints(rand.Next(RequisitionSlipsMin, RequisitionSlipsMax + 1));
    }
}