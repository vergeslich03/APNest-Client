using System.Collections.Generic;
using APNestClient.AP;
using UnityEngine;
using Logger = APNestClient.ModLoader.Logger;
using Random = Il2CppSystem.Random;

namespace APNestClient.Util;

public static class MissionUtil
{
    public static Zone RandomZone(EntityRoles role)
    {
        Random rand = new();
        
        List<Zone> zones = new();
        foreach (Zone zone in MissionManager.Instance.CurrentMission.Zones)
        {
            if (zone.Role == role)
            {
                zones.Add(zone);
            }
        }

        if (zones.Count == 0)
        {
            Logger.Warning("Could not  find any zones for role " + role + ". Using fallback zone.");
            zones.Add(MissionManager.Instance.CurrentMission.Zones[0]);
        }

        return zones[rand.Next(zones.Count)];
    }

    public static (GridReference, Vector3) GetRandomPositionInZone(FireMission fireMission, Zone zone)
    {
        Random rand = new();
        
        GridReference gridRef = zone.GetRandomGridPosition(rand);
        Vector3 pos = gridRef.GetLocation(fireMission.GetGridBounds());
        
        return (gridRef, pos);
    }
    
    public static GridReference SpawnEntity(
        string entityId,
        string entityName,
        EntityRoles entityFactionRole,
        EntityRoles entityTypeRole,
        string entityIcon,
        int entityPriority
    )
    {
            FireMission fireMission = ItemReceiver.RequireInstance(FireMission.Instance, "Fire Mission");
            Zone spawnZone = RandomZone(entityFactionRole);
            (GridReference gridRef, Vector3 pos) = GetRandomPositionInZone(fireMission, spawnZone);

            MapEntity entity = fireMission.CreateMapEntity(
                entityId,
                new(entityName),
                0,
                pos,
                entityFactionRole | entityTypeRole,
                1,
                0,
                entityPriority,
                MapEntityStates.None,
                entityIcon
            );
            fireMission.RegisterMapEntity(entity);

            return gridRef;
    }

    public static string SpawnEntity(PunchcardDefinitionV2 entityCard)
    {
        string entityId = null;
        EntityRoles entityRoles = EntityRoles.Ally;
        TextIdentifier entityName = null;
        string entityIcon = null;

        foreach (Node node in entityCard.Graph.nodes)
        {
            State_SpawnMapEntity candidate = node.TryCast<State_SpawnMapEntity>();
            if (candidate != null)
            {
                entityId = candidate.ID;
                entityRoles = candidate.Role;
                entityName = candidate.DisplayName;
                entityIcon = candidate.Icon.ID;
                break;
            }
        }

        if (entityId == null)
        {
            Logger.Warning("Could not find " + entityCard.name + " Node");
            return null;
        }

        _ = SpawnEntity(
            entityId,
            entityName.Raw,
            entityRoles,
            EntityRoles.Spotter,
            entityIcon,
            0
        );
        
        return entityId;
    }
}