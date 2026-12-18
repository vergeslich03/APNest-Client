using Object = UnityEngine.Object;

namespace APNestClient.Util;

public static class GeneralUtil
{
    public static void RefreshMapCards()
    {
        MapCardManager mapCardManager = Object.FindObjectOfType<MapCardManager>();
        if (mapCardManager == null)
        {
            return;
        }

        mapCardManager.UpdateMapCards();
    }
}