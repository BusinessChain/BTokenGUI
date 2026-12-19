using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.Models;

public partial class Locker
{
  public ObservableCollection<AtomicSwap> AtomicSwapsOpen { get; } = [];

  public ObservableCollection<AtomicSwap> Purchases { get; } = [];

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(ReserveCommand))]
  public partial AtomicSwap AtomicSwapSelected { get; set; }

  [ObservableProperty]
  public partial decimal? FeeReservation { get; set; }

  HashSet<string> IDsReservationSent = [];


  bool CanReserve()
  {
    return AtomicSwapSelected is { IsReservationSent: false, State: AtomicSwap.StateAtomicSwap.Open };
  }

  [RelayCommand(CanExecute = nameof(CanReserve))]
  async Task Reserve()
  {
    AtomicSwap atomicSwap = AtomicSwapSelected;

    atomicSwap.AddressReceive ??= Wallet.IssueInboundPayment(atomicSwap.Value)?.Address;

    if (atomicSwap.AddressReceive == null)
      atomicSwap.ErrorPurchase = Wallet.StateInboundPaymentLast;
    else if (await SendRequestPurchase(atomicSwap, "reserveAtomicSwap", new Dictionary<string, object>
    {
      ["iDAtomicSwap"] = atomicSwap.ID,
      ["addressReceive"] = atomicSwap.AddressReceive,
      ["fee"] = FeeReservation
    }))
    {
      IDsReservationSent.Add(atomicSwap.ID);
      atomicSwap.IsReservationSent = true;
      Show();
    }
  }

  [RelayCommand]
  async Task Pay(AtomicSwap atomicSwap)
  {
    if (await SendRequestPurchase(atomicSwap, "payAtomicSwap", new Dictionary<string, object>
    {
      ["iDAtomicSwap"] = atomicSwap.ID,
      ["addressReceive"] = atomicSwap.AddressReceive,
      ["address"] = atomicSwap.Address,
      ["amountBitcoin"] = atomicSwap.AmountBitcoin,
      ["feeMax"] = atomicSwap.FeeMax
    }))
    {
      atomicSwap.IsPaymentSent = true;
      Show();
    }
  }

  static async Task<bool> SendRequestPurchase(AtomicSwap atomicSwap, string method, object parameters)
  {
    atomicSwap.ErrorPurchase = null;

    try
    {
      await Node.SendRequest(method, parameters);
      return true;
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
    {
      atomicSwap.ErrorPurchase = exception.Message;
      return false;
    }
  }

  void ShowPurchases()
  {
    AtomicSwapsForeign.ForEach(atomicSwap => atomicSwap.Show(BlockchainBitcoin.Blocks, BlockchainBToken.Blocks));

    PlaceAtomicSwaps(AtomicSwapsLanded.Where(atomicSwap => atomicSwap.IsPurchase || atomicSwap.IsPaymentCancelled), Purchases);

    if (!BlockchainBitcoin.Blocks[^1].IsFlying)
      PlaceAtomicSwaps(AtomicSwapsForeign.Where(atomicSwap => atomicSwap.State == AtomicSwap.StateAtomicSwap.Open || atomicSwap.AddressReceive != null && !atomicSwap.IsReleased && !atomicSwap.IsRefunded), AtomicSwapsOpen);

    ReserveCommand.NotifyCanExecuteChanged();
  }

  static void PlaceAtomicSwaps(IEnumerable<AtomicSwap> atomicSwapsListed, ObservableCollection<AtomicSwap> atomicSwaps)
  {
    foreach (AtomicSwap atomicSwap in atomicSwaps.Except(atomicSwapsListed).ToList())
      atomicSwaps.Remove(atomicSwap);

    foreach (AtomicSwap atomicSwap in atomicSwapsListed.Except(atomicSwaps).ToList())
      atomicSwaps.Add(atomicSwap);
  }
}
