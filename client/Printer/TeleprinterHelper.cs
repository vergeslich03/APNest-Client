using System.Linq;
using APNestClient.ModLoader;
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
        Il2Cpp.Teleprinter teleprinter;
        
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
        
        teleprinter.SignalAlarm(alarmState);
        teleprinter.SubmitLines(
            Guid.NewGuid().ToString(),
            linesList.Cast<IEnumerable<string>>()
        );
    }
}