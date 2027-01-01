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

namespace BTokenGUI.ViewModels;

public partial class MainViewModel : ObservableObject
{
  public ObservableCollection<Network> Networks { get; } = [];

  [ObservableProperty]
  public partial Network NetworkBitcoin { get; set; }

  [ObservableProperty]
  public partial Network NetworkBToken { get; set; }

  [ObservableProperty]
  public partial bool IsMachineVisible { get; set; }

  public bool IsMachineLaidOut { get; set; }

  public bool IsEnded { get; set; }

  public Blockchain BlockchainBitcoin { get; }

  public Blockchain BlockchainBToken { get; }

  public Mining Mining { get; }

  public Wallet Wallet { get; }

  public Locker Locker { get; }

  public Mint Mint { get; }

  const int MILLISECONDS_INTERVAL_POLL_NODE = 1000;
  const int SECONDS_AGE_MAX_BLOCKS = 7200;
  const int COUNT_TXS_POOL = 15;
  const int COUNT_MAX_ROLLBACKS_REPLAYED = 6;

  string HashTipReorgShown;
  WalletKeys WalletShown;


  public MainViewModel()
  {
    Mining = new();
    BlockchainBitcoin = new("Bitcoin", blockchainParent: null, tank: Mining.AnchorerBitcoin, flights: Mining.Flights);
    BlockchainBToken = new("BToken", blockchainParent: BlockchainBitcoin, tank: Mining.TankBToken, flights: Mining.Flights);
    Wallet = new(Mining);
    Locker = new(BlockchainBitcoin, BlockchainBToken, Wallet);
    Mint = new(Wallet);
    Wallet.LoadWallets();

    _ = PollNode();
  }

  async Task PollNode()
  {
    while (!IsEnded)
    {
      await Task.Delay(MILLISECONDS_INTERVAL_POLL_NODE).ConfigureAwait(false);

      try
      {
        await Wallet.TrackAddresses().ConfigureAwait(false);

        WalletKeys wallet = Wallet.Active;
        Dictionary<string, object> parametersSnapshot = new() { ["secondsAgeMax"] = SECONDS_AGE_MAX_BLOCKS, ["countTXsPool"] = COUNT_TXS_POOL };

        if (wallet != null)
          parametersSnapshot["addresses"] = wallet.Addresses;

        JsonElement snapshotState = await Node.SendRequest("getSnapshotState", parametersSnapshot).ConfigureAwait(false);
        JsonElement networksJSON = snapshotState.GetProperty("networks");
        JsonElement blockchainsJSON = snapshotState.GetProperty("blockchains");
        JsonElement settingsInboundBTokenJSON = snapshotState.GetProperty("settingsInboundBToken");
        JsonElement inboundBTokenJSON = snapshotState.GetProperty("inboundBToken");
        JsonElement outboundBTokenJSON = snapshotState.GetProperty("outboundBToken");
        JsonElement blocksDeliveredJSON = snapshotState.GetProperty("blocksDelivered");
        JsonElement blocksRejectedBTokenJSON = snapshotState.GetProperty("blocksRejectedNetworkBToken");
        JsonElement tXsSentBitcoinJSON = snapshotState.GetProperty("tXsSentBitcoin");
        JsonElement tXsSentBTokenJSON = snapshotState.GetProperty("tXsSentBToken");
        JsonElement blocksServedBTokenJSON = snapshotState.GetProperty("blocksServedBToken");
        JsonElement atomicSwapsJSON = await Node.SendRequest("getAtomicSwaps", null).ConfigureAwait(false);

        await Dispatcher.UIThread.InvokeAsync(async () =>
        {
          foreach (JsonProperty networkJSON in networksJSON.EnumerateObject())
          {
            Network network = Networks.FirstOrDefault(n => n.Name == networkJSON.Name);

            if (network == null)
            {
              network = new Network(networkJSON.Name) { Wallet = Wallet, IsPayable = networkJSON.Name == BlockchainBToken.Name };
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

          NetworkBToken?.UpdateSettingsInbound(settingsInboundBTokenJSON);
          NetworkBToken?.UpdatePrice(settingsInboundBTokenJSON, outboundBTokenJSON.GetProperty("prices"), blockchainsJSON.GetProperty("Bitcoin").GetProperty("tip").GetProperty("height").GetInt32());
          NetworkBToken?.UpdatePaying(outboundBTokenJSON);
          NetworkBToken?.UpdateInbound(inboundBTokenJSON);
          NetworkBToken?.UpdateBlocks(blocksDeliveredJSON.GetProperty(NetworkBToken.Name), blocksRejectedBTokenJSON);
          NetworkBitcoin?.UpdateBlocks(blocksDeliveredJSON.GetProperty(NetworkBitcoin.Name));
          NetworkBitcoin?.UpdateTXsSent(tXsSentBitcoinJSON);
          NetworkBToken?.UpdateTXsSent(tXsSentBTokenJSON);
          NetworkBToken?.UpdateBlocksServed(blocksServedBTokenJSON);

          Locker.Update(atomicSwapsJSON);

          JsonElement snapshotBitcoin = blockchainsJSON.GetProperty("Bitcoin");
          JsonElement snapshotBToken = blockchainsJSON.GetProperty("BToken");
          JsonElement reorg = blockchainsJSON.GetProperty("reorg");

          if (reorg.ValueKind != JsonValueKind.Null && reorg.GetProperty("hashTip").GetString() is string hashTipReorg && hashTipReorg != HashTipReorgShown)
          {
            HashTipReorgShown = hashTipReorg;

            if (BlockchainBToken.IsPlaced)
            {
              JsonElement transitions = reorg.GetProperty("transitions");

              if (transitions.EnumerateArray()
                .Where(transition => transition.GetProperty("kind").GetString() == "blockRolledBack")
                .GroupBy(transition => transition.GetProperty("chain").GetString())
                .Any(rollbacks => rollbacks.Count() > COUNT_MAX_ROLLBACKS_REPLAYED))
              {
                BlockchainBitcoin.IsPlaced = false;
                BlockchainBToken.IsPlaced = false;
              }
              else
                await ReplayTransitions(transitions, snapshotBitcoin, snapshotBToken);
            }
          }

          if (Wallet.Active != wallet)
            return;

          if (WalletShown != wallet)
          {
            WalletShown = wallet;
            BlockchainBitcoin.IsPlaced = false;
          }

          if (snapshotBitcoin.GetProperty("tip").GetProperty("height").GetInt32() < BlockchainBitcoin.Blocks.LastOrDefault()?.Height)
          {
            BlockchainBitcoin.IsPlaced = false;
            BlockchainBToken.IsPlaced = false;
          }

          Mining.Update(snapshotBitcoin.GetProperty("anchorer"), snapshotBToken.GetProperty("miner"));
          BlockchainBitcoin.Update(snapshotBitcoin);
          BlockchainBToken.Update(snapshotBToken);
          Locker.Show();

          if (IsMachineLaidOut)
          {
            BlockchainBitcoin.IsPlaced = true;
            BlockchainBToken.IsPlaced = true;
          }

          IsMachineVisible = true;
        }).ConfigureAwait(false);

        if (Wallet.Active == null)
          continue;

        await Wallet.ResumePayments(blockchainsJSON.GetProperty("Bitcoin").GetProperty("paymentsWithoutKey")).ConfigureAwait(false);

        await Wallet.ResumePaying(outboundBTokenJSON).ConfigureAwait(false);

        Wallet.UseAddressesRevenue(blockchainsJSON.GetProperty("BToken").GetProperty("miner").GetProperty("accountsRevenue"));

        if (blockchainsJSON.GetProperty("Bitcoin").GetProperty("headers")[0].GetProperty("unixTimeSeconds").GetInt64() > DateTimeOffset.UtcNow.ToUnixTimeSeconds() - SECONDS_AGE_MAX_BLOCKS
          && IsAtTip(blockchainsJSON.GetProperty("Bitcoin"))
          && IsAtTip(blockchainsJSON.GetProperty("BToken")))
          await Wallet.FindAddressesUsed().ConfigureAwait(false);

        JsonElement tipBToken = blockchainsJSON.GetProperty("BToken").GetProperty("tip");

        await Wallet.UpdateBalance(atomicSwapsJSON, tipBToken.GetProperty("height").GetInt32()).ConfigureAwait(false);

        await Wallet.ProcessTip(tipBToken.GetProperty("hash").GetString()).ConfigureAwait(false);
      }
      catch (Exception exception)
      {
        Wallet.ShowReasonForNotLoading(exception);

        if (exception is not (HttpRequestException or TaskCanceledException or InvalidOperationException))
          Trace.WriteLine($"PollNode failed with {exception.GetType().Name}: {exception.Message}");
      }
    }
  }

  static bool IsAtTip(JsonElement blockchain)
  {
    string hashTip = blockchain.GetProperty("tip").GetProperty("hash").GetString();

    return !blockchain.GetProperty("headersTree").EnumerateArray().Any(header => header.GetProperty("hashPrevious").GetString() == hashTip);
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
}
