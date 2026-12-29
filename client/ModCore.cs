using APNestClient.AP;
using APNestClient.AP.DeathLinks;
using APNestClient.Debugging;
using APNestClient.Missions;
using APNestClient.ModLoader;
using APNestClient.Printer;
using APNestClient.UI;

namespace APNestClient
{
    public class ModCore
    {
        private ConnectUI _connectUI;
        private ItemReceiver _itemReceiver;
        private APSession _apSession;
        private MainMenuAPHook _mainMenuAPHook;

        private bool _initialized;
        private bool _debugMode;

        public void Initialize(ModConfig config)
        {
            Logger.Msg("APNest Client loaded.");

            _apSession = new APSession();
            
            _connectUI = new(config, _apSession);
            _itemReceiver = new();
            _mainMenuAPHook = new(_connectUI);
            _debugMode = config.DebugMode;
            if (_debugMode)
            {
                DebugTools.Init(_itemReceiver);
            }

            MissionCompleteChecks.LocationCompleted += name => _apSession.SendLocationChecks(new []{name});
            MedalAchievedChecks.LocationCompleted += name => _apSession.SendLocationChecks(new []{name});
            DeathLinkSendHook.MissionFailed += () => _apSession.SendDeathLink();

            _initialized = true;
        }

        public void Update()
        {
            if (!_initialized)
            {
                return;
            }

            _apSession.ProcessPendingItems();
            _apSession.ProcessPendingDeathLinks();
            _apSession.ProcessPendingAPMessages();
            MissionReadyGuard.RegisterMissionChangedEventHook();
            _itemReceiver.ProcessPendingMissionLoad();
            _mainMenuAPHook.RegisterMainMenuHooks();
            TertiaryTeleprinter.Tick();

            if (_debugMode)
            {
                DebugTools.PollHotkey();
            }
        }
    }
}
