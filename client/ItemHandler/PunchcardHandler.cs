using APNestClient.AP;
using APNestClient.Data;
using APNestClient.ModLoader;
using APNestClient.Progression;
using APNestClient.Util;
using Il2CppSystem.Collections.Generic;

namespace APNestClient.ItemHandler;

public static class PunchcardHandler
{
    public static void HandlePunchcard(ItemInfo item)
    {
        Logger.Msg("Processing Punchcard: " + item.GameId);
        
        ProgressionManager progressionManager = ItemReceiver.RequireInstance(ProgressionManager.Instance, "Progression Manager");
        RequisitionConsoleManager requisitionManager = ItemReceiver.RequireInstance(RequisitionConsoleManager.Instance, "Requisition Console Manager");

        // guard against duplicate punchcards
        if (progressionManager.IsCardUnlocked(item.GameId))
        {
            Logger.Msg("Punchcard already unlocked");
            return;
        }

        PunchcardDefinitionV2 punchcard = GraphUtil.GetPunchcardDefinitionById(item.GameId);
        List<PunchcardDefinitionV2> punchcardList = new();
        punchcardList.Add(punchcard);

        PunchcardUnlockGuard.AllowNextUnlock = true;
        try
        {
            progressionManager.UnlockPunchcards(punchcardList.Cast<IEnumerable<PunchcardDefinitionV2>>());
        }
        finally
        {
            PunchcardUnlockGuard.AllowNextUnlock = false;
        }
        progressionManager.SaveProgression();
        requisitionManager.AddNewCardsToDeck(punchcardList);

        Logger.Msg("Added Punchcard: " + item.GameId);

        GeneralUtil.RefreshMapCards();
    }
}