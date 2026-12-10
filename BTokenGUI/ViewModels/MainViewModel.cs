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

  public Blockchain BlockchainBitcoin { get; }

  public Blockchain BlockchainBToken { get; }

  public Mining Mining { get; }

  public Wallet Wallet { get; } = new();

  const int MILLISECONDS_INTERVAL_POLL_NODE = 1000;
  public const int SECONDS_AGE_MAX_BLOCKS = 3600;
  const int COUNT_TXS_POOL = 15;


  public MainViewModel()
  {
    Mining = new();
    BlockchainBitcoin = new("Bitcoin", blockchainParent: null, tank: Mining.AnchorerBitcoin, flights: Mining.Flights);
    BlockchainBToken = new("BToken", blockchainParent: BlockchainBitcoin, tank: Mining.TankBToken, flights: Mining.Flights);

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
        JsonElement blocksServedBTokenJSON = snapshotState.GetProperty("blocksServedBToken");

        Dispatcher.UIThread.Post(() =>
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
          NetworkBToken?.UpdateBlocksServed(blocksServedBTokenJSON);

          JsonElement snapshotBitcoin = blockchainsJSON.GetProperty("Bitcoin");
          JsonElement snapshotBToken = blockchainsJSON.GetProperty("BToken");

          Mining.Update(snapshotBitcoin.GetProperty("anchorer"), snapshotBToken.GetProperty("miner"));
          BlockchainBitcoin.Update(snapshotBitcoin);
          BlockchainBToken.Update(snapshotBToken);
          StatusConnection = "Connected to node";
        });

        Wallet.DeriveKeysPrivateChild(blockchainsJSON.GetProperty("BToken").GetProperty("miner"));

        await Wallet.UpdateBalance().ConfigureAwait(false);

        JsonElement tipBToken = blockchainsJSON.GetProperty("BToken").GetProperty("tip");

        await Wallet.ProcessTip(tipBToken.GetProperty("hash").GetString(), tipBToken.GetProperty("height").GetInt32()).ConfigureAwait(false);
      }
      catch (Exception exception)
      {
        if (exception is not (HttpRequestException or TaskCanceledException or InvalidOperationException))
          Trace.WriteLine($"PollNode failed with {exception.GetType().Name}: {exception.Message}");

        Dispatcher.UIThread.Post(() => StatusConnection = "Connecting to node");
      }
    }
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
