using APNestClient.AP;
using APNestClient.Data;
using APNestClient.Printer;
using APNestClient.Util;

namespace APNestClient.ItemHandler;

public static class SpawnHandler
{
    private const int PowderChargesMin = 5;
    private const int PowderChargesMax = 25;
    private const int RequisitionSlipsMin = 10;
    private const int RequisitionSlipsMax= 150;
    
    public static void HandleSpawn(ItemInfo item)
    {
        switch (item.GameId)
        {
            case "SpawnSpotter":
            {
                HandleSpotter();
                break;
            }
            case "SpawnLocationReport":
            {
                HandleLocationReport();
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

    private static void HandleSpotter()
    {
        PunchcardDefinitionV2 spotterCard = GraphUtil.GetPunchcardDefinitionById("Spotter");

        string spotterId = MissionUtil.SpawnEntity(spotterCard);

        TeleprinterHelper.PrintCardReport(spotterCard, spotterId);
    }

    private static void HandleLocationReport()
    {
        PunchcardDefinitionV2 convoyCard = GraphUtil.GetPunchcardDefinitionById("LocationReport");

        string convoyId = MissionUtil.SpawnEntity(convoyCard);

        if (convoyId == null)
        {
            return;
        }

        TeleprinterHelper.PrintCardReport(convoyCard, convoyId);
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