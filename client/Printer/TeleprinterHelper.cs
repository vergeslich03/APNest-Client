using APNestClient.ModLoader;
using APNestClient.Util;
using Il2CppSystem;
using Il2CppSystem.Collections.Generic;

namespace APNestClient.Printer;

public enum TeleprinterType
{
    Primary,
    Secondary,
    Archipelago,
}

public static class TeleprinterHelper
{
    public static void Print(
        TeleprinterType target,
        Teleprinter.TeleprinterAlarmState alarmState,
        params string[] lines
    )
    {
        Teleprinter teleprinter;
        
        switch (target)
        {
            case TeleprinterType.Primary:
                teleprinter = Teleprinter.GetTeleprinter(Teleprinter.Teleprinters.Primary);
                break;
            case TeleprinterType.Secondary:
                teleprinter = Teleprinter.GetTeleprinter(Teleprinter.Teleprinters.Secondary);
                break;
            case TeleprinterType.Archipelago:
                teleprinter = TertiaryTeleprinter.Printer;
                break;
            default:
                Logger.Warning($"TeleprinterType {target} not supported");
                return;
        }

        List<string> linesList = new();

        foreach (string line in lines)
        {
            linesList.Add(line);
        }
        
        Submit(teleprinter, linesList, alarmState);
    }
    
    public static void PrintCardReport(PunchcardDefinitionV2 card, string entityId)
    {
        State_TeleprinterText node = GraphUtil.FindFirstNode<State_TeleprinterText>(card);
        if (node == null)
        {
            Logger.Warning($"No teleprinter node on card '{card.name}'");
            return;
        }

        PrintNode(node, entityId);
    }

    public static void PrintNode(State_TeleprinterText node, string entityId)
    {
        string text = ResolveText(node, entityId);
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        List<string> lines = FireMissionTokenProcessor.ProcessBlock(text, new());
        Submit(Teleprinter.GetTeleprinter(node.Printer), lines, node.AlarmState, node.OnlyQueue);
    }

    private static string ResolveText(State_TeleprinterText node, string entityId)
    {
        string text = node.Text?.Get();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        foreach (State_TeleprinterText.StringReplacement placeholder in node.EntityIDToReplace)
        {
            text = text.Replace(placeholder.Text, entityId);
        }

        return text;
    }

    private static void Submit(
        Teleprinter printer,
        List<string> lines,
        Teleprinter.TeleprinterAlarmState alarmState,
        bool waitForTrigger = false)
    {
        printer.SubmitLines(Guid.NewGuid().ToString(), lines.Cast<IEnumerable<string>>(), null, waitForTrigger);

        if (alarmState != Teleprinter.TeleprinterAlarmState.None)
        {
            printer.SignalAlarm(alarmState);
        }
    }
}