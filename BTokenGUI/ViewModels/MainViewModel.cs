using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Threading;
using BTokenGUI.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.ViewModels;

public partial class MainViewModel : ObservableObject
{
  [ObservableProperty]
  public partial string StatusConnection { get; set; } = "Connecting to node";

  public ObservableCollection<Network> Networks { get; } = [];

  [ObservableProperty]
  public partial Network NetworkBitcoin { get; set; }

  [ObservableProperty]
  public partial Network NetworkBToken { get; set; }

  [ObservableProperty]
  public partial bool IsClient { get; set; }

  [ObservableProperty]
  public partial bool IsClientNextStart { get; set; }

  [ObservableProperty]
  public partial bool IsMachineVisible { get; set; }

  public bool IsMachineLaidOut { get; set; }

  public Blockchain BlockchainBitcoin { get; }

  public Blockchain BlockchainBToken { get; }

  public Mining Mining { get; }

  public Wallet Wallet { get; }

  const int MILLISECONDS_INTERVAL_POLL_NODE = 1000;
  public const int SECONDS_AGE_MAX_BLOCKS = 3600;
  const int COUNT_TXS_POOL = 15;
  const int COUNT_MAX_ROLLBACKS_REPLAYED = 6;

  HashSet<string> HashesTipReorgShown = [];


  public MainViewModel()
  {
    Mining = new();
    BlockchainBitcoin = new("Bitcoin", blockchainParent: null, tank: Mining.AnchorerBitcoin, flights: Mining.Flights);
    BlockchainBToken = new("BToken", blockchainParent: BlockchainBitcoin, tank: Mining.TankBToken, flights: Mining.Flights);
    Wallet = new(Mining.TankBToken);

    _ = PollNode();
  }

  async Task PollNode()
  {
    while (true)
    {
      await Task.Delay(MILLISECONDS_INTERVAL_POLL_NODE).ConfigureAwait(false);

      try
      {
        JsonElement snapshotState = await Node.SendRequest("getSnapshotState", new Dictionary<string, object> { ["secondsAgeMax"] = SECONDS_AGE_MAX_BLOCKS, ["countTXsPool"] = COUNT_TXS_POOL }).ConfigureAwait(false);
        JsonElement networksJSON = snapshotState.GetProperty("networks");
        JsonElement blockchainsJSON = snapshotState.GetProperty("blockchains");
        JsonElement clientBTokenJSON = snapshotState.GetProperty("clientBToken");
        JsonElement inboundBTokenJSON = snapshotState.GetProperty("inboundBToken");
        JsonElement blocksDeliveredJSON = snapshotState.GetProperty("blocksDelivered");
        JsonElement blocksRejectedBTokenJSON = snapshotState.GetProperty("blocksRejectedNetworkBToken");
        JsonElement tXsSentBitcoinJSON = snapshotState.GetProperty("tXsSentBitcoin");
        JsonElement tXsSentBTokenJSON = snapshotState.GetProperty("tXsSentBToken");
        JsonElement blocksServedBTokenJSON = snapshotState.GetProperty("blocksServedBToken");

        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
          IsClient = clientBTokenJSON.GetProperty("isClient").GetBoolean();
          IsClientNextStart = clientBTokenJSON.GetProperty("isClientNextStart").GetBoolean();

          foreach (JsonProperty networkJSON in networksJSON.EnumerateObject())
          {
            Network network = Networks.FirstOrDefault(n => n.Name == networkJSON.Name);

            if (network == null)
            {
              network = new Network(networkJSON.Name);
              Networks.Add(network);

              if (network.Name == BlockchainBitcoin.Name)
              {
                NetworkBitcoin = network;
                BlockchainBitcoin.Network = network;
              }
              else if (network.Name == BlockchainBToken.Name)
              {
                NetworkBToken = network;
                BlockchainBToken.Network = network;
              }
            }

            network.Update(networkJSON.Value);
          }

          NetworkBToken?.UpdateInbound(inboundBTokenJSON);
          NetworkBToken?.UpdateBlocks(blocksDeliveredJSON.GetProperty(NetworkBToken.Name), blocksRejectedBTokenJSON);
          NetworkBitcoin?.UpdateBlocks(blocksDeliveredJSON.GetProperty(NetworkBitcoin.Name));
          NetworkBitcoin?.UpdateTXsSent(tXsSentBitcoinJSON);
          NetworkBToken?.UpdateTXsSent(tXsSentBTokenJSON);
          NetworkBToken?.UpdateBlocksServed(blocksServedBTokenJSON);

          JsonElement snapshotBitcoin = blockchainsJSON.GetProperty("Bitcoin");
          JsonElement snapshotBToken = blockchainsJSON.GetProperty("BToken");
          List<JsonElement> reorgs = [.. blockchainsJSON.GetProperty("reorgs").EnumerateArray()];
          List<JsonElement> reorgsNew = [.. reorgs.Where(reorg => BlockchainBToken.IsPlaced && !HashesTipReorgShown.Contains(reorg.GetProperty("hashTip").GetString()))];

          HashesTipReorgShown = [.. reorgs.Select(reorg => reorg.GetProperty("hashTip").GetString())];
          StatusConnection = "Connected to node";

          foreach (JsonElement reorg in reorgsNew)
          {
            JsonElement transitions = reorg.GetProperty("transitions");

            if (transitions.EnumerateArray()
              .Where(transition => transition.GetProperty("kind").GetString() == "blockRolledBack")
              .GroupBy(transition => transition.GetProperty("chain").GetString())
              .Any(rollbacks => rollbacks.Count() > COUNT_MAX_ROLLBACKS_REPLAYED))
            {
              BlockchainBitcoin.IsPlaced = false;
              BlockchainBToken.IsPlaced = false;
              break;
            }

            await ReplayTransitions(transitions, snapshotBitcoin, snapshotBToken);
          }

          Mining.Update(snapshotBitcoin.GetProperty("anchorer"), snapshotBToken.GetProperty("miner"));
          BlockchainBitcoin.Update(snapshotBitcoin);
          BlockchainBToken.Update(snapshotBToken);

          if (IsMachineLaidOut)
          {
            BlockchainBitcoin.IsPlaced = true;
            BlockchainBToken.IsPlaced = true;
          }

          IsMachineVisible = true;
        }).ConfigureAwait(false);

        JsonElement miner = blockchainsJSON.GetProperty("BToken").GetProperty("miner");

        Wallet.DeriveKeysPrivateChild(miner);

        await Wallet.UpdateBalance(miner).ConfigureAwait(false);

        JsonElement tipBToken = blockchainsJSON.GetProperty("BToken").GetProperty("tip");

        await Wallet.ProcessTip(tipBToken.GetProperty("hash").GetString(), tipBToken.GetProperty("height").GetInt32()).ConfigureAwait(false);
      }
      catch (Exception exception)
      {
        if (exception is not (HttpRequestException or TaskCanceledException or InvalidOperationException))
          Trace.WriteLine($"PollNode failed with {exception.GetType().Name}: {exception.Message}");

        string statusConnection = exception is TaskCanceledException ? "Node is busy…" : "Connecting to node";

        Dispatcher.UIThread.Post(() => StatusConnection = statusConnection);
      }
    }
  }

  async Task ReplayTransitions(JsonElement transitions, JsonElement snapshotBitcoin, JsonElement snapshotBToken)
  {
    Task landing = Task.CompletedTask;

    foreach (JsonElement transition in transitions.EnumerateArray())
    {
      (Blockchain blockchain, JsonElement snapshot) = transition.GetProperty("chain").GetString() == BlockchainBitcoin.Name
        ? (BlockchainBitcoin, snapshotBitcoin)
        : (BlockchainBToken, snapshotBToken);

      landing = Task.WhenAll(landing, await blockchain.ReplayTransition(transition, snapshot, landing));
    }

    await landing;
  }

  [RelayCommand]
  async Task ToggleClient()
  {
    try
    {
      await Node.SendRequest("setClient", new Dictionary<string, object> { ["isClient"] = !IsClientNextStart });
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
    {
      Trace.WriteLine($"ToggleClient failed with {exception.GetType().Name}: {exception.Message}");
    }
  }
}
