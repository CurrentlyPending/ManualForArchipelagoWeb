using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Helpers;
using Archipelago.MultiClient.Net.Models;
using System.Collections.ObjectModel;

public class ArchipelagoService
{
    private ArchipelagoSession? _session;

    public bool IsConnected { get; private set; }

    public LoginSuccessful? LoginResult { get; private set; }
    public bool ItemsInitialized { get; private set; } = false;
    public event Action? OnConnected;
    public event Action? OnDisconnected;

    private readonly List<ItemInfo> _receivedItems = new();
    public IReadOnlyList<ItemInfo> ReceivedItems =>
    _session?.Items.AllItemsReceived
    ?? (IReadOnlyList<ItemInfo>)Array.Empty<ItemInfo>();

    public IReadOnlyCollection<long> AllLocations;
    public HashSet<long> AllLocationsChecked { get; private set; } = new();
    public Dictionary<long, string> LocationIdToName = new Dictionary<long, string?>();

    public event Action? OnItemsUpdated;
    public event Action? OnLocationsUpdated;


    public async Task<bool> ConnectAsync(
        string address,
        int port,
        string slotName,
        string password,
        string game)
    {
        try
        {
            _session = ArchipelagoSessionFactory.CreateSession(
                address,
                port
            );

            _session.Items.ItemReceived += HandleItemReceived;

            var result = await Task.Run(() =>
                _session.TryConnectAndLogin(
                    game,
                    slotName,
                    ItemsHandlingFlags.AllItems,
                    password: password
                )
            );

            if (!result.Successful)
            {
                var failure = (LoginFailure)result;

                throw new Exception(
                    string.Join(", ", failure.Errors)
                );
            }

            LoginResult = (LoginSuccessful)result;
            IsConnected = true;
            ItemsInitialized = false;

            AllLocations = _session?.Locations.AllLocations;

            AllLocationsChecked = new HashSet<long>(_session.Locations.AllLocationsChecked);


            foreach (long loc in AllLocations)
            {
                LocationIdToName[loc] = _session?.Locations.GetLocationNameFromId(loc, game);
                Console.WriteLine(LocationIdToName[loc]);
            }

            _session.Locations.CheckedLocationsUpdated += newChecked =>
            {
                foreach (var l in newChecked) AllLocationsChecked.Add(l);
                OnLocationsUpdated?.Invoke();
            };

            OnConnected?.Invoke();

            return true;
        }
        catch
        {
            IsConnected = false;
            _session = null;
            throw;
        }
    }

    public async Task Disconnect()
    {
        if (_session is not null)
        {
            _session?.Socket.DisconnectAsync();
            _session = null;
        }
        
        IsConnected = false;
        LoginResult = null;
        OnDisconnected?.Invoke();
    }

    private void HandleItemReceived(IReceivedItemsHelper items)
    {
        var item = items.DequeueItem();
        _receivedItems.Add(item);
        OnItemsUpdated?.Invoke();
        Console.WriteLine($"Received item: {item.ItemName}");
    }
    public async Task CheckLocations(long[] ids)
    {
        try 
        {
            await _session?.Locations.CompleteLocationChecksAsync(ids);
            foreach (long loc in ids)
            {
                Console.WriteLine($"Checked {LocationIdToName[loc]}\n");
                AllLocationsChecked.Add(loc);
            }
            OnLocationsUpdated?.Invoke();
        } catch (Exception ex)
        {
            Console.WriteLine($"Unsuccessful: {ex}");
        }
    }
}
