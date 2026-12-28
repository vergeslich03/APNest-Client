using Il2CppInterop.Runtime.InteropTypes;
using Il2CppSystem;
using Il2CppSystem.Collections.Generic;

namespace APNestClient.Util;

public static class GraphUtil
{
    public static PunchcardDefinitionV2 GetPunchcardDefinitionById(string id)
    {
        Dictionary<string, PunchcardDefinitionV2> allDefinitions = RequisitionConsoleManager.Instance.AllDefinitions;

        if (allDefinitions.TryGetValue(id, out PunchcardDefinitionV2 exactMatch))
        {
            return exactMatch;
        }

        foreach (KeyValuePair<string, PunchcardDefinitionV2> entry in allDefinitions)
        {
            if (entry.Key.Trim() == id)
            {
                return entry.Value;
            }
        }

        throw new System.Collections.Generic.KeyNotFoundException("No PunchcardDefinitionV2 found for '" + id);
    }
    
    public static T FindFirstNode<T>(PunchcardDefinitionV2 punchcard) where T : Il2CppObjectBase
    {
        foreach (Node node in punchcard.Graph.nodes)
        {
            T match = node.TryCast<T>();
            if (match != null)  return match;
        }
        
        return null;
    }
}