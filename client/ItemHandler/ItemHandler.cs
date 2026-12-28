using APNestClient.Data;
using APNestClient.Exception;
using APNestClient.Util;
using UnityEngine;
using Logger = APNestClient.ModLoader.Logger;

namespace APNestClient.ItemHandler;

public static class ItemHandler
{
    public static void HandleItem(ItemInfo item)
    {
        switch (item.Type)
        {
            case ItemType.Punchcard:
                PunchcardHandler.HandlePunchcard(item);
                break;
            case ItemType.Spawn:
                SpawnHandler.HandleSpawn(item);
                break;
            case ItemType.Trap:
                TrapHandler.HandleTrap(item);
                break;
            default:
                throw new UnknownItemTypeException("Item type not implemented: " + item.Type);
        }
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
            Il2CppSystem.Random spawnRand = new();
            Zone spawnZone = MissionUtil.RandomZone(entityFactionRole);
            GridReference gridRef = spawnZone.GetRandomGridPosition(spawnRand);
            Vector3 pos = gridRef.GetLocation(fireMission.GetGridBounds());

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