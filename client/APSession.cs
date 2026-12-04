using System;
using System.Collections.Concurrent;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using APNestClient.Data;
using APNestClient.ModLoader;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.BounceFeatures.DeathLink;
using Archipelago.MultiClient.Net.Enums;

namespace APNestClient;

public enum APConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Failed,
}

[SuppressMessage("ReSharper", "InconsistentlySynchronizedField")]
public class APSession
{
    public static readonly string DataDirectory = ModLoaderPaths.DataDirectory;
    private readonly string _locationsQueueFile;
    private readonly string _itemIndexFile;
    private readonly string _seedFile;

    private static readonly object LocationQueueLock = new object();
    private static readonly object ItemIndexLock = new object();
    
    private readonly ConcurrentQueue<string> _pendingLocations = new();
    private readonly ConcurrentQueue<string> _pendingItemNames = new();
    private readonly ConcurrentQueue<DeathLink> _pendingDeathLinks = new();

    private APConnectionState _connectionState = APConnectionState.Disconnected;
    private string _loginFailureReason;

    private ArchipelagoSession _session;
    private Dictionary<string, object> _slotData;
    
    private DeathLinkFactory _deathLinkFactory;
    private DeathLinkService _deathLinkService;
    private bool _deathLinkEnabled;
    public static bool PendingRemoteDeathLink;
    
    private APMessagePrinter _messagePrinter;

    private int _lastItemIndexHandled = -1;
    private string _goal;
    private string _medalTier;
    private List<string> _neededChecksForGoal = new();
    private bool _sentGoal;
    
    public static event Action<string> ItemReceived;
    // raised when connecting to a different seed than last time
    public static event Action SeedChanged;

    public APSession()
    {
        _locationsQueueFile = Path.Combine(DataDirectory, "LocationsQueue.txt");
        _itemIndexFile = Path.Combine(DataDirectory, "ItemIndex.txt");
        _seedFile = Path.Combine(DataDirectory, "Seed.txt");

        if (!Directory.Exists(DataDirectory))
        {
            Directory.CreateDirectory(DataDirectory);
        }

        if (!File.Exists(_locationsQueueFile))
        {
            File.Create(_locationsQueueFile).Close();
        }

        string[] persistedQueue = File.ReadAllLines(_locationsQueueFile);
        foreach (string persistedQueueItem in persistedQueue)
        {
            _pendingLocations.Enqueue(persistedQueueItem);
        }
    }

    public void Connect(string host, int port, string slotName, string password)
    {
        if (_connectionState == APConnectionState.Connected)
        {
            return;
        }
        
        _connectionState = APConnectionState.Connecting;
        try
        {
            _session = ArchipelagoSessionFactory.CreateSession(host, port);
            LoginResult connResult = _session.TryConnectAndLogin(
                "IRON NEST: Heavy Turret Simulator",
                slotName,
                ItemsHandlingFlags.IncludeOwnItems,
                new Version(0, 6, 7),
                ["AP", "APNest"],
                null,
                password
            );

            if (connResult is LoginFailure errorResult)
            {
                _connectionState = APConnectionState.Failed;
                _loginFailureReason = errorResult.Errors[0];
                Logger.Warning("Failed to connect to Archipelago: " + _loginFailureReason);
                return;
            }

            var login = (LoginSuccessful)connResult;
            _slotData = login.SlotData;
            
            _goal = _slotData.TryGetValue("goal",  out var goal) ? goal.ToString() : "mission_15";
            _medalTier = _slotData.TryGetValue("medal_tier", out var medalTier) ? medalTier.ToString() : "bronze";
            _deathLinkEnabled = _slotData.TryGetValue("death_link", out var enabled) && Convert.ToBoolean(enabled);
            
            _connectionState = APConnectionState.Connected;
            Logger.Msg("Successfully Connected to Archipelago, have fun!");

            BuildGoalChecklist();

            _messagePrinter = new();
            _session.MessageLog.OnMessageReceived += message => _messagePrinter.Enqueue(message);
            
            string currentSeed = _session.RoomState.Seed;
            if (!File.Exists(_seedFile))
            {
                File.Create(_seedFile).Close();
                List<string> tmpList = new();
                tmpList.Add(currentSeed);
                File.WriteAllLines(_seedFile, tmpList);
            }
            if (File.ReadAllLines(_seedFile)[0] != currentSeed)
            {
                Logger.Warning("New Seed detected");

                lock (LocationQueueLock)
                {
                    _pendingLocations.Clear();
                    File.WriteAllLines(_locationsQueueFile, _pendingLocations);
                }
                
                _pendingItemNames.Clear();
                SeedChanged?.Invoke();
                _sentGoal = false;

                List<string> tmpList = new();
                tmpList.Add(currentSeed);
                File.WriteAllLines(_seedFile, tmpList);
                File.Delete(_itemIndexFile);
                ProgressionManager.Instance.ResetAllUserProgress();
            }
            
            List<string> locationBatch = new List<string>();
            while (_pendingLocations.TryDequeue(out string location))
            {
                locationBatch.Add(location);
            }
            
            SendLocationChecks(locationBatch.ToArray());

            lock (LocationQueueLock)
            {
                File.WriteAllLines(_locationsQueueFile, _pendingLocations);
            }
            
            Logger.Msg("Location Check Queue flushed.");

            try
            {
                Int32.TryParse(File.ReadAllLines(_itemIndexFile)[0], out _lastItemIndexHandled);
            }
            catch (FileNotFoundException)
            {
            }
            

            int itemCounter = 0;
            while (_session.Items.Any())
            {
                if (itemCounter <= _lastItemIndexHandled)
                {
                    _session.Items.DequeueItem();
                    itemCounter++;
                    continue;
                }
                
                ReceiveItem();
                itemCounter++;
            }
            
            Logger.Msg("Pending Items flushed.");

            _session.Items.ItemReceived += _ => ReceiveItem();
            
            if (_deathLinkEnabled)
            {
                _deathLinkFactory = new(slotName);
                _deathLinkService = _session.CreateDeathLinkService();
                _deathLinkService.EnableDeathLink();

                _deathLinkService.OnDeathLinkReceived += deathLink => _pendingDeathLinks.Enqueue(deathLink);
                
                Logger.Msg("Death-Link enabled, watch for friendly fire.");
            }
        }
        catch (System.Exception e)
        {
            _connectionState = APConnectionState.Failed;
            _loginFailureReason = e.Message;
            Logger.Warning("Failed to open Archipelago Connection: " + e.Message);
        }
    }
    
    public void Disconnect()
    {
        _session.Socket.DisconnectAsync().GetAwaiter().GetResult();
        _connectionState = APConnectionState.Disconnected;
        PendingRemoteDeathLink = false;
        _pendingDeathLinks.Clear();
        _messagePrinter =  null;
    }

    public void SendLocationChecks(string[] locationNames)
    {
        if (_connectionState == APConnectionState.Connected)
        {
            Logger.Msg($"Trying to send {locationNames.Length} location checks to Archipelago");
            long[] locationIDs = APNamesToIDs(locationNames);
            
            _session.Locations.CompleteLocationChecksAsync(locationIDs).ContinueWith(t =>
                {
                    if (t.IsFaulted || t.IsCanceled)
                    {
                        foreach (var locationName in locationNames)
                        {
                            EnqueueLocation(locationName);
                        }
                        
                        Logger.Warning("Could not Send location checks.");
                        Logger.Warning("Reason: " + (t.Exception?.InnerExceptions[0].Message ?? "canceled"));
                    } else if (t.IsCompleted)
                    {
                        foreach (var locationName in locationNames)
                        {
                            Logger.Msg("Sent Location: " + locationName);
                        }
                    }
                    
                    CheckGoalCompletion();
                }
            );
            
            return;
        }
        
        Logger.Warning("Client Not Connected to Archipelago");
        foreach (var locationName in locationNames)
        {
            EnqueueLocation(locationName);
        }   
    }

    private void EnqueueLocation(string locationName)
    {
        lock (LocationQueueLock)
        {
            _pendingLocations.Enqueue(locationName);
            File.WriteAllLines(_locationsQueueFile, _pendingLocations);
        }
    }

    private long[] APNamesToIDs(string[] names)
    {
        List<long> foundIds = new();
        foreach (string name in names)
        {
            long id = _session.Locations.GetLocationIdFromName("IRON NEST: Heavy Turret Simulator", name);
            if (id == -1)
            {
                Logger.Warning("Could not find location ID for: " + name);
                continue;
            }
            
            foundIds.Add(id);
        }
        
        return foundIds.ToArray();
    }

    public void ReceiveItem()
    {
        string itemName = GetApItemName(_session.Items.DequeueItem().ItemId);
        IncreaseHandledItemIndex();
        _pendingItemNames.Enqueue(itemName);
    }

    // DEBUG ONLY - injects an item as if it had just arrived from the server
    public void DebugEnqueueItem(string apItemName)
    {
        _pendingItemNames.Enqueue(apItemName);
    }

    public void ProcessPendingItems()
    {
        while (_pendingItemNames.TryDequeue(out string itemName))
        {
            ItemReceived?.Invoke(itemName);
        }
    }

    private void BuildGoalChecklist()
    {
        _neededChecksForGoal.Clear();
        
        switch (_goal)
        {
            case "mission_15":
            {
                _neededChecksForGoal.Add("Mission 15: White Shells");
                break;
            }
            case "all_endings":
            {
                _neededChecksForGoal.Add("Mission 15: White Shells - E1 Bronze");
                _neededChecksForGoal.Add("Mission 15: White Shells - E2 Bronze");
                _neededChecksForGoal.Add("Mission 15: White Shells - E3 Bronze");
                _neededChecksForGoal.Add("Mission 15: White Shells - E4 Bronze");
                break;
            }
            case "all_medals":
            {
                IReadOnlyDictionary<string, string> medals = DataHolders.MedalLocationsByGameKey;
                foreach ((_, string check) in medals)
                {
                    string medalLower = check.ToLowerInvariant();
                    if (medalLower.EndsWith(_medalTier) && !medalLower.StartsWith("mission 15"))
                    {
                        _neededChecksForGoal.Add(check);
                    }
                }
                break;
            }
        }
    }

    private void CheckGoalCompletion()
    {
        if (_sentGoal || _connectionState != APConnectionState.Connected)
        {
            return;
        }

        HashSet<long> sentChecks = new HashSet<long>(_session.Locations.AllLocationsChecked);
        long[] required = APNamesToIDs(_neededChecksForGoal.ToArray());

        if (required.Length == 0 || required.Length != _neededChecksForGoal.Count)
        {
            return;
        }

        if (!required.All(sentChecks.Contains))
        {
            return;
        }
        _session.SetGoalAchieved();
        _sentGoal = true;
        Logger.Msg("Goal achieved, congratulations!");
    }

    private void IncreaseHandledItemIndex()
    {
        lock (ItemIndexLock)
        {
            _lastItemIndexHandled++;
            List<string> tmpList = new List<string>();
            tmpList.Add(_lastItemIndexHandled.ToString());
            File.WriteAllLines(_itemIndexFile, tmpList);
        }
    }

    public void ProcessPendingDeathLinks()
    {
        while (_pendingDeathLinks.TryDequeue(out DeathLink deathLink))
        {
            ReceiveDeathLink(deathLink);
        }
    }

    public void SendDeathLink()
    {
        if (!_deathLinkEnabled || PendingRemoteDeathLink) return;
        
        DeathLink deathLink = _deathLinkFactory.CreateDeathLink();
        _deathLinkFactory.AddOwnDLToHandledList(deathLink);
        _deathLinkService.SendDeathLink(deathLink);
        
        Logger.Msg("DeathLink sent: " + deathLink.Cause);
    }

    public void ReceiveDeathLink(DeathLink deathLink)
    {
        if (!_deathLinkEnabled) return;
        if (_deathLinkFactory.WasHandled(deathLink))
        {
            return;
        }
        
        PendingRemoteDeathLink =  true;

        if (
            TutorialGuard.IsTutorial()
        )
        {
            Logger.Msg("Saved from certain death by ... convenient timing. (DeathLink received while not in mission or doing mission 1 or 2)");
            PendingRemoteDeathLink = false;
            return;
        }

        Il2CppSystem.Collections.Generic.List<string> deathLinkLinesPrimary = new();
        deathLinkLinesPrimary.Add("----------------------------");
        deathLinkLinesPrimary.Add("Your Allies have failed you.");
        deathLinkLinesPrimary.Add("----------------------------");

        Il2CppSystem.Collections.Generic.List<string> deathLinkLinesSecondary = new();
        deathLinkLinesSecondary.Add("----------------------------");
        deathLinkLinesSecondary.Add(deathLink.Source + " sent Death-Link:");
        deathLinkLinesSecondary.Add(deathLink.Cause);
        deathLinkLinesSecondary.Add("----------------------------");
        
        try
        {
            TeleprinterHelper.printTextOnTeleprinter(deathLinkLinesPrimary, TeleprinterType.Primary, Teleprinter.TeleprinterAlarmState.High);
            TeleprinterHelper.printTextOnTeleprinter(deathLinkLinesSecondary, TeleprinterType.Secondary, Teleprinter.TeleprinterAlarmState.High);
            CounterBatteryTimer timer = CbHelper.GetOrSpawnCbtTimer();
            
            if (!timer.IsRunning)
            {
                timer.StartTimer();
            }
            timer.SetTime(5f);
            Logger.Msg("DeathLink received: " + deathLink.Cause);
        }
        catch (System.Exception e)
        {
            Logger.Error(e.Message);
            PendingRemoteDeathLink = false;
        }
    }

    public string GetApItemName(long itemId)
    {
        return _session.Items.GetItemName(itemId);
    }

    public APConnectionState GetConnectionState()
    {
        return _connectionState;
    }

    public string GetLoginFailureReason()
    {
        return _loginFailureReason;
    }

    public void ProcessPendingAPMessages() => _messagePrinter?.Print();
}