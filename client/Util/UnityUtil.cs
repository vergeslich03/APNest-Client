using UnityEngine;
using UnityEngine.Events;

namespace APNestClient.Util;

public static class UnityUtil
{
    public static void MutePersistentListeners(UnityEventBase evt)
    {
        for (int i = 0; i < evt.GetPersistentEventCount(); i++)
        {
            evt.SetPersistentListenerState(i, UnityEventCallState.Off);
        }
    }

    public static void StripLocalizedText(Component component)
    {
        if (component != null)
        {
            Object.Destroy(component);
        }
    }
}