using APNestClient.Data;
using APNestClient.Exception;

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
}