using UnityEngine;
using UnityEngine.Events;
using Logger = APNestClient.ModLoader.Logger;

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

    // For components from assemblies we don't reference.
    public static void DestroyComponentByName(GameObject target, string typeName)
    {
        foreach (Component component in target.GetComponents<Component>())
        {
            if (component != null && component.GetIl2CppType().Name == typeName)
            {
                Object.Destroy(component);
                return;
            }
        }

        Logger.Warning("No component '" + typeName + "' found on " + target.name);
    }

    public static void DestroyComponent(Component component)
    {
        if (component != null)
        {
            Object.Destroy(component);
        }
    }
}