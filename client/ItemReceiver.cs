using System.Collections.Concurrent;
using System.IO;
using APNestClient.Data;
using APNestClient.Exception;
using Il2CppInterop.Runtime;
using KeyNotFoundException = System.Collections.Generic.KeyNotFoundException;
using Logger = APNestClient.ModLoader.Logger;

namespace APNestClient;

public class ItemReceiver
{
    // only keeps a few entries for traps, that can only be triggered once per mission
    // originally debugging for Issue #22, but good nonetheless as to not make it too repetitive
    // I imagine starting every mission with closing valves and starting the engine gets old fast
    private const int OncePerMissionTrapQueueLimit = 3;
    private static readonly System.Collections.Generic.HashSet<string> OncePerMissionTraps = new() { "TrapSabotage" };
    
    
    private string _itemQueueFile;
    private readonly object _itemQueueLock = new();

    private readonly System.Collections.Generic.IReadOnlyDictionary<string, ItemInfo> _items;

    private ConcurrentQueue<string> _itemQueue = new();
    private int _drainedMissionGeneration;

    // while draining, re-queued items are only written to disk once at the end of the drain to conserve resources
    private bool _draining;
    private int _droppedDuringDrain;
    
    public ItemReceiver()
    {
        _itemQueueFile = Path.Combine(APSession.DataDirectory, "ItemQueue.txt");

        _items = DataHolders.ItemsByApName;
        
        APSession.ItemReceived += itemName => ProcessAPItem(itemName);
        APSession.SeedChanged += ClearQueue;

        if (!File.Exists(_itemQueueFile))
        {
            File.Create(_itemQueueFile).Close();
        }

        int dropped = 0;
        foreach (string queuedItem in File.ReadAllLines(_itemQueueFile))
        {
            if (!TryEnqueue(queuedItem))
            {
                dropped++;
            }
        }

        if (dropped > 0)
        {
            Logger.Warning("Dropped " + dropped + " surplus once-per-mission traps from the Item Queue");
            File.WriteAllLines(_itemQueueFile, _itemQueue);
        }
    }

    // enqueues the item unless it is a once-per-mission trap that is already queued often enough
    private bool TryEnqueue(string apItemName)
    {
        if (_items.ContainsKey(apItemName))
        {
            string gameId = _items[apItemName].GameId;

            if (OncePerMissionTraps.Contains(gameId))
            {
                int alreadyQueued = 0;
                // ReSharper disable once InconsistentlySynchronizedField
                foreach (string queuedItem in _itemQueue)
                {
                    if (queuedItem == apItemName)
                    {
                        alreadyQueued++;
                    }
                }

                if (alreadyQueued >= OncePerMissionTrapQueueLimit)
                {
                    return false;
                }   
            }
        }
        // ReSharper disable once InconsistentlySynchronizedField
        _itemQueue.Enqueue(apItemName);
        
        return true;
    }

    private void ClearQueue()
    {
        lock (_itemQueueLock)
        {
            _itemQueue.Clear();
            File.WriteAllLines(_itemQueueFile, _itemQueue);
        }

        Logger.Msg("Item Queue cleared for new seed.");
    }

    private void DrainQueue()
    {
        // only process what was queued before this drain started. Items that cannot be handled yet
        // are re-enqueued by ProcessAPItem, and must wait for the next mission instead of being dequeued again in the same loop.
        
        // ReSharper disable once InconsistentlySynchronizedField
        int itemsToProcess = _itemQueue.Count;
        
        _draining = true;
        _droppedDuringDrain = 0;
        try
        {
            // ReSharper disable once InconsistentlySynchronizedField
            for (int i = 0; i < itemsToProcess && _itemQueue.TryDequeue(out string itemName); i++)
            {
                ProcessAPItem(itemName);
            }
        }
        finally
        {
            _draining = false;
        }

        if (_droppedDuringDrain > 0)
        {
            Logger.Warning("Dropped " + _droppedDuringDrain + " surplus once-per-mission traps from the Item Queue");
        }

        lock (_itemQueueLock)
        {
            File.WriteAllLines(_itemQueueFile, _itemQueue);
        }
    }

    public void ProcessAPItem(string apItemName)
    {
        try
        {
            _items.TryGetValue(apItemName, out ItemInfo item);

            Logger.Msg("Received Item: " + apItemName);

            ItemHandler.ItemHandler.HandleItem(item);
        }
        catch (KeyNotFoundException)
        {
            Logger.Error("Unknown Item '" + apItemName + "'");
        }
        catch (Il2CppException e)
        {
            Logger.Error("Unhandled Exception from Game thread:");
            Logger.Error(e.Message);
        }
        catch (ItemDeferredException)
        {
            if (!TryEnqueue(apItemName))
            {
                if (_draining)
                {
                    _droppedDuringDrain++;
                }
                else
                {
                    Logger.Warning("Dropped '" + apItemName + "', already queued " + OncePerMissionTrapQueueLimit + " times");
                }
                return;
            }

            if (_draining)
            {
                return;
            }

            lock (_itemQueueLock)
            {
                File.WriteAllLines(_itemQueueFile, _itemQueue);
            }
        }
        catch (UnknownItemTypeException e)
        {
            Logger.Error(e.Message);
        }
        catch (System.Exception e)
        {
            Logger.Error("Unhandled Exception:");
            Logger.Error(e.Message);
        }
    }

    // drains the item queue once per mission, as soon as that mission is fully initialized
    public void ProcessPendingMissionLoad()
    {
        int generation = MissionReadyGuard.MissionGeneration;
        if (generation == _drainedMissionGeneration || !MissionReadyGuard.IsReady())
        {
            return;
        }

        _drainedMissionGeneration = generation;
        DrainQueue();
    }

    public static T RequireInstance<T>(T instance, string name)
    {
        if (instance == null)
        {
            throw new ItemDeferredException(name + "instance not ready yet.");
        }
        return instance;
    }
}
