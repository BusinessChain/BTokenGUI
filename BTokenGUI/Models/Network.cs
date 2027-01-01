using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.Models;

public partial class Network : ObservableObject
{
  public string Name { get; }
  public ObservableCollection<Peer> Peers { get; } = [];
  public ObservableCollection<Peer> PeersOutbound { get; } = [];
  public ObservableCollection<Peer> ConnectionsInbound { get; } = [];

  [ObservableProperty]
  public partial bool IsInboundAllowed { get; set; }

  [ObservableProperty]
  public partial bool IsInboundEnabled { get; set; }

  [ObservableProperty]
  public partial bool IsInboundEnabledNextStart { get; set; }

  [ObservableProperty]
  public partial int CountBoxes { get; set; }

  [ObservableProperty]
  public partial int CountBoxesNextStart { get; set; }

  [ObservableProperty]
  public partial bool IsFormOutboundOpen { get; set; }

  [ObservableProperty]
  public partial bool IsFormInboundOpen { get; set; }

  [ObservableProperty]
  public partial long? PricePerDay { get; set; }

  [ObservableProperty]
  public partial bool IsPriceAnnounced { get; set; }

  [ObservableProperty]
  public partial Func<string> TextPriceAnnounced { get; set; }

  [ObservableProperty]
  public partial Func<string> TextPricesOthers { get; set; }

  [ObservableProperty]
  public partial WalletKeys WalletService { get; set; }

  [ObservableProperty]
  public partial string ErrorPrice { get; set; }

  [ObservableProperty]
  public partial long? BudgetPerDay { get; set; }

  [ObservableProperty]
  public partial bool IsPaying { get; set; }

  [ObservableProperty]
  public partial WalletKeys WalletPaying { get; set; }

  [ObservableProperty]
  public partial string ReasonPaymentFailed { get; set; }

  [ObservableProperty]
  public partial string ErrorPaying { get; set; }

  public bool IsPayable { get; init; }

  internal Wallet Wallet { get; init; }

  const int COUNT_BLOCKS_PER_DAY = 144;
  const int MINUTES_PER_BLOCK = 10;
  const string CONNECTION_OUTBOUND = "OUTBOUND";
  public const int COUNT_CELLS = 250;
  public const int COUNT_SLOTS = 8;
  const int SECONDS_TIMEOUT_HANDSHAKE = 60;

  long PriceLast;
  long PriceNext;
  long BudgetNode;
  Dictionary<string, List<string>> IPsPartsBlocks = [];
  Dictionary<string, List<string>> IPsPartsBlocksRejected = [];
  Dictionary<string, List<string>> IPsTXsSent = [];
  HashSet<(string Hash, string IP)> PairsTXSentShown = [];
  Dictionary<string, List<string>> IPsBlocksServed = [];
  HashSet<(string Hash, string IP)> PairsBlockServedShown = [];

  public Network(string name)
  {
    Name = name;
  }

  [RelayCommand]
  void OpenFormOutbound()
  {
    ErrorPaying = null;

    if (BudgetNode > 0)
      BudgetPerDay = BudgetNode;

    IsFormOutboundOpen = true;
  }

  [RelayCommand]
  void CloseFormOutbound()
  {
    IsFormOutboundOpen = false;
  }

  [RelayCommand]
  void OpenFormInbound()
  {
    ErrorPrice = null;
    PricePerDay = PriceNext * COUNT_BLOCKS_PER_DAY;
    IsFormInboundOpen = true;
  }

  [RelayCommand]
  void CloseFormInbound()
  {
    IsFormInboundOpen = false;
  }

  [RelayCommand]
  async Task ToggleInbound()
  {
    await SendRequestInbound(!IsInboundEnabledNextStart, CountBoxesNextStart);
  }

  [RelayCommand]
  async Task SetCountBoxes(int countBoxes)
  {
    await SendRequestInbound(IsInboundEnabledNextStart, countBoxes);
  }

  [RelayCommand]
  async Task SetPrice()
  {
    ErrorPrice = null;

    if (PricePerDay is not long pricePerDay)
      return;

    if (pricePerDay > 0 && PriceNext == 0 && Wallet.Active == null)
    {
      ErrorPrice = Wallet.REASON_WALLET_MISSING;
      return;
    }

    Dictionary<string, object> parameters = new() { ["price"] = (pricePerDay + COUNT_BLOCKS_PER_DAY - 1) / COUNT_BLOCKS_PER_DAY };

    if (PriceNext == 0 && Wallet.Active != null)
      parameters["address"] = Wallet.GetAddressMain();

    try
    {
      await Node.SendRequest("setPriceInbound", parameters);
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
    {
      ErrorPrice = exception.Message;
    }
  }

  [RelayCommand]
  async Task TogglePaying()
  {
    ErrorPaying = null;

    if (IsPaying)
    {
      Wallet.ForgetWallet(Wallet.ID_WALLET_CONNECTIONS);
      await TrySendRequestPaying("stopPaying", null);
    }
    else if (Wallet.Active is not WalletKeys wallet)
      ErrorPaying = Wallet.REASON_WALLET_MISSING;
    else if (BudgetPerDay is long budgetPerDay
      && await Wallet.AskPassword()
      && await TrySendRequestPaying("startPaying", Wallet.CreateParametersPaying(budgetPerDay, wallet)))
      Wallet.StoreWallet(Wallet.ID_WALLET_CONNECTIONS, wallet);
  }

  async Task<bool> TrySendRequestPaying(string method, object parameters)
  {
    try
    {
      await Node.SendRequest(method, parameters);
      return true;
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
    {
      ErrorPaying = exception.Message;
      return false;
    }
  }

  static async Task SendRequestInbound(bool isEnabled, int countBoxes)
  {
    try
    {
      await Node.SendRequest("setInbound", new Dictionary<string, object> { ["isEnabled"] = isEnabled, ["countBoxes"] = countBoxes });
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
    {
      Trace.WriteLine($"setInbound failed with {exception.GetType().Name}: {exception.Message}");
    }
  }

  public void UpdateSettingsInbound(JsonElement settingsInbound)
  {
    IsInboundAllowed = settingsInbound.GetProperty("isInboundAllowed").GetBoolean();
    IsInboundEnabled = settingsInbound.GetProperty("isEnabled").GetBoolean();
    IsInboundEnabledNextStart = settingsInbound.GetProperty("isEnabledNextStart").GetBoolean();
    CountBoxes = settingsInbound.GetProperty("countBoxes").GetInt32();
    CountBoxesNextStart = settingsInbound.GetProperty("countBoxesNextStart").GetInt32();
  }

  public void UpdatePrice(JsonElement settingsInbound, JsonElement prices, int heightTipBitcoin)
  {
    List<long> pricesOthers = prices.EnumerateObject().Select(price => price.Value.GetInt64() * COUNT_BLOCKS_PER_DAY).Order().ToList();

    TextPricesOthers = pricesOthers.Count == 0
      ? null
      : () => $"Other nodes charge {UnitBToken.Chosen.Format(pricesOthers[0])} to {UnitBToken.Chosen.Format(pricesOthers[^1])} per day and connection, half of them at most {UnitBToken.Chosen.Format(pricesOthers[(pricesOthers.Count - 1) / 2])}.";

    if (settingsInbound.GetProperty("price").ValueKind == JsonValueKind.Null)
      return;

    PriceLast = settingsInbound.GetProperty("price").GetInt64();
    PriceNext = settingsInbound.GetProperty("priceNext").GetInt64();

    int countBlocksPriceNext = settingsInbound.GetProperty("heightPriceNext").GetInt32() - heightTipBitcoin;

    if (!IsPriceAnnounced && countBlocksPriceNext > 0)
      PricePerDay = PriceNext * COUNT_BLOCKS_PER_DAY;

    IsPriceAnnounced = countBlocksPriceNext > 0;

    int hoursPriceNext = (countBlocksPriceNext * MINUTES_PER_BLOCK + 59) / 60;

    TextPriceAnnounced = IsPriceAnnounced
      ? () => $"Your new price of {UnitBToken.Chosen.Format(PriceNext * COUNT_BLOCKS_PER_DAY)} per day and connection applies in about {hoursPriceNext} h. Until then, it cannot be changed."
      : null;

    string addressService = settingsInbound.GetProperty("addressService").GetString();

    WalletService = PriceNext > 0 || IsPriceAnnounced && PriceLast > 0
      ? Wallet.Wallets.FirstOrDefault(wallet => wallet.OwnsAddress(addressService))
      : Wallet.Active;
  }

  public void UpdatePaying(JsonElement outbound)
  {
    IsPaying = outbound.GetProperty("isPaying").GetBoolean();
    BudgetNode = outbound.GetProperty("budget").GetInt64();
    ReasonPaymentFailed = IsPaying ? outbound.GetProperty("reasonPaymentFailed").GetString() : null;
    WalletPaying = IsPaying ? Wallet.FindWallet(Wallet.ID_WALLET_CONNECTIONS) : Wallet.Active;
  }

  public void Update(JsonElement peers)
  {
    HashSet<string> iPs = peers.EnumerateArray().Select(peer => peer.GetProperty("ip").GetString()).ToHashSet();

    foreach (Peer peer in Peers.Where(peer => !iPs.Contains(peer.IP)).ToList())
    {
      Peers.Remove(peer);
      PeersOutbound.Remove(peer);
    }

    foreach (JsonElement peerJSON in peers.EnumerateArray())
    {
      string iP = peerJSON.GetProperty("ip").GetString();
      Peer peer = Peers.FirstOrDefault(p => p.IP == iP);

      if (peer == null)
      {
        if (peerJSON.GetProperty("connection").GetString() == CONNECTION_OUTBOUND)
          peer = new Peer(iP);
        else
          peer = ConnectionsInbound.FirstOrDefault(c => c.IP == iP && !c.IsLeaving) ?? new Peer(iP);

        Peers.Add(peer);
      }

      peer.Update(peerJSON);
    }

    foreach (Peer peer in Peers.Where(peer => peer.Connection == CONNECTION_OUTBOUND).Except(PeersOutbound).ToList())
      PeersOutbound.Add(peer);
  }

  public void UpdateInbound(JsonElement inbound)
  {
    foreach (Peer connection in ConnectionsInbound.Where(c => c.IsLeaving).ToList())
      ConnectionsInbound.Remove(connection);

    List<string> queue = ReadIPs(inbound, "queue");
    List<string> slotsSegments = ReadIPs(inbound, "slotsSegments");
    List<string> slotsBlocks = ReadIPs(inbound, "slotsBlocks");

    foreach (string iP in queue.Where(iP => !ConnectionsInbound.Any(c => c.IP == iP && c.IndexQueue >= 0)).ToList())
      ConnectionsInbound.Add(new Peer(iP) { IndexQueue = queue.IndexOf(iP) });

    foreach (Peer peer in Peers.Except(PeersOutbound).Except(ConnectionsInbound).ToList())
      ConnectionsInbound.Add(peer);

    foreach (Peer connection in ConnectionsInbound)
    {
      bool isPeer = Peers.Contains(connection);

      if (connection.IndexQueue >= 0)
      {
        connection.IndexQueue = isPeer ? -1 : queue.IndexOf(connection.IP);
        connection.TimeQueued = DateTime.UtcNow;
      }

      if (connection.IndexQueue >= 0)
        continue;

      if (connection.IndexCell < 0)
        connection.IndexCell = Enumerable.Range(0, COUNT_CELLS).Except(ConnectionsInbound.Select(c => c.IndexCell)).DefaultIfEmpty(-1).First();

      connection.IsLeaving = !isPeer
        && (connection.Connection != null || queue.Contains(connection.IP) || DateTime.UtcNow - connection.TimeQueued > TimeSpan.FromSeconds(SECONDS_TIMEOUT_HANDSHAKE));
    }

    List<Peer> peersInbound = ConnectionsInbound.Where(c => !c.IsLeaving && Peers.Contains(c)).ToList();

    AssignSlots(peersInbound, slotsSegments, peer => peer.IndexSlotSegments, (peer, index) => peer.IndexSlotSegments = index);
    AssignSlots(peersInbound, slotsBlocks, peer => peer.IndexSlotBlocks, (peer, index) => peer.IndexSlotBlocks = index);
  }

  public void UpdateBlocks(JsonElement blocksAssembled, JsonElement blocksRejected = default)
  {
    IPsPartsBlocks = ReadIPsPartsBlocks(blocksAssembled);
    IPsPartsBlocksRejected = ReadIPsPartsBlocks(blocksRejected);
  }

  static Dictionary<string, List<string>> ReadIPsPartsBlocks(JsonElement blocks)
  {
    Dictionary<string, List<string>> iPsPartsBlocks = [];

    if (blocks.ValueKind == JsonValueKind.Array)
      foreach (JsonElement block in blocks.EnumerateArray())
        iPsPartsBlocks[block.GetProperty("hash").GetString()] = block.GetProperty("parts").EnumerateArray().Select(part => part.GetProperty("ip").GetString()).ToList();

    return iPsPartsBlocks;
  }

  public void UpdateTXsSent(JsonElement tXsSent)
  {
    IPsTXsSent = ReadIPsSent(tXsSent, PairsTXSentShown);
  }

  public List<(string Hash, List<string> IPs)> TakeTXsSentNew(Func<string, bool> isReady)
  {
    return TakeSentNew(IPsTXsSent, PairsTXSentShown, isReady);
  }

  public void UpdateBlocksServed(JsonElement blocksServed)
  {
    IPsBlocksServed = ReadIPsSent(blocksServed, PairsBlockServedShown);
  }

  public List<(string Hash, List<string> IPs)> TakeBlocksServedNew(Func<string, bool> isReady)
  {
    return TakeSentNew(IPsBlocksServed, PairsBlockServedShown, isReady);
  }

  static Dictionary<string, List<string>> ReadIPsSent(JsonElement records, HashSet<(string Hash, string IP)> pairsShown)
  {
    Dictionary<string, List<string>> iPsSent = records.EnumerateArray()
      .GroupBy(record => record.GetProperty("hash").GetString())
      .ToDictionary(group => group.Key, group => group.SelectMany(record => record.GetProperty("ips").EnumerateArray().Select(iP => iP.GetString())).ToList());

    pairsShown.RemoveWhere(pair => !iPsSent.ContainsKey(pair.Hash));

    return iPsSent;
  }

  static List<(string Hash, List<string> IPs)> TakeSentNew(Dictionary<string, List<string>> iPsSent, HashSet<(string Hash, string IP)> pairsShown, Func<string, bool> isReady)
  {
    List<(string Hash, List<string> IPs)> sentNew = iPsSent
      .Where(record => isReady(record.Key))
      .Select(record => (Hash: record.Key, IPs: record.Value.Distinct().Where(iP => !pairsShown.Contains((record.Key, iP))).ToList()))
      .Where(record => record.IPs.Count > 0)
      .ToList();

    foreach ((string hash, List<string> iPs) in sentNew)
      pairsShown.UnionWith(iPs.Select(iP => (hash, iP)));

    return sentNew;
  }

  public List<string> GetIPsParts(string hashBlock)
  {
    return IPsPartsBlocks.GetValueOrDefault(hashBlock);
  }

  public IEnumerable<(string Hash, List<string> IPsParts)> GetBlocksRejected()
  {
    return IPsPartsBlocksRejected.Select(block => (block.Key, block.Value));
  }

  static List<string> ReadIPs(JsonElement inbound, string nameList)
  {
    return inbound.ValueKind == JsonValueKind.Object ? inbound.GetProperty(nameList).EnumerateArray().Select(iP => iP.GetString()).ToList() : [];
  }

  static void AssignSlots(List<Peer> peersInbound, List<string> iPsServed, Func<Peer, int> getIndexSlot, Action<Peer, int> setIndexSlot)
  {
    foreach (Peer peer in peersInbound.Where(peer => !iPsServed.Contains(peer.IP)))
      setIndexSlot(peer, -1);

    foreach (Peer peer in peersInbound.Where(peer => iPsServed.Contains(peer.IP) && getIndexSlot(peer) < 0))
      setIndexSlot(peer, Enumerable.Range(0, COUNT_SLOTS).Except(peersInbound.Select(getIndexSlot)).DefaultIfEmpty(-1).First());
  }
}
