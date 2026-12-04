#if BEPINEX
using BepInEx.Logging;
#else
using MelonLoader;
#endif

namespace APNestClient.ModLoader;

internal static class Logger
{
#if BEPINEX
    private static ManualLogSource _log;

    internal static void Init(ManualLogSource log) => _log = log;
    
    public static void Msg(string msg) => _log?.LogInfo(msg);
    public static void Warning(string msg) => _log?.LogWarning(msg);
    public static void Error(string msg) => _log?.LogError(msg);
#else
    private static MelonLogger.Instance _log;
    
    internal static void Init(MelonLogger.Instance log) => _log = log;
    
    public static void Msg(string msg) => _log.Msg(msg);
    public static void Warning(string msg) => _log.Warning(msg);
    public static void Error(string msg) => _log.Error(msg);
#endif
}