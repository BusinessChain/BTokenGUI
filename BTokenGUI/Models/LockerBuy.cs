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

  public ObservableCollection<AtomicSwap> PurchasesRemoved { get; } = [];

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(ReserveCommand))]
  public partial AtomicSwap AtomicSwapSelected { get; set; }

  [ObservableProperty]
  public partial decimal? FeeReservation { get; set; }

  [ObservableProperty]
  public partial string WarningFeeReservation { get; private set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(ReserveCommand))]
  public partial bool IsAcceptanceMissing { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(ReserveCommand))]
  public partial bool IsAcceptanceWaiting { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
  public partial long? FeeAcceptance { get; set; }

  [ObservableProperty]
  public partial string StateAcceptanceLast { get; set; }

  HashSet<string> IDsReservationSent = [];
  List<AtomicSwap> PurchasesUnlisted = [];


  partial void OnAtomicSwapSelectedChanged(AtomicSwap value)
  {
    StateAcceptanceLast = null;
    ShowHintsReservation();
  }

  partial void OnFeeReservationChanged(decimal? value)
  {
    ShowHintsReservation();
  }

  void ShowHintsReservation()
  {
    bool isNeeded = Wallet.Active != null && AtomicSwapSelected is { State: AtomicSwap.StateAtomicSwap.Open, IDCustomToken: not null };
    CustomTokens.CustomToken customToken = Wallet.CustomTokens.Accepted.FirstOrDefault(customToken => customToken.ID == AtomicSwapSelected?.IDCustomToken);

    IsAcceptanceMissing = isNeeded && customToken == null;
    IsAcceptanceWaiting = isNeeded && customToken is { IsConfirmed: false };
    WarningFeeReservation = AtomicSwapSelected?.CreateWarningFeeHigh(FeeReservation, "feeReservationHigh");
  }

  bool CanAccept()
  {
    return FeeAcceptance != null;
  }

  [RelayCommand(CanExecute = nameof(CanAccept))]
  async Task Accept()
  {
    StateAcceptanceLast = await Wallet.CustomTokens.SendAcceptance(AtomicSwapSelected.IDCustomToken, FeeAcceptance);
  }

  bool CanReserve()
  {
    return !IsAcceptanceMissing && !IsAcceptanceWaiting && AtomicSwapSelected is { IsReservationSent: false, State: AtomicSwap.StateAtomicSwap.Open };
  }

  [RelayCommand(CanExecute = nameof(CanReserve))]
  async Task Reserve()
  {
    AtomicSwap atomicSwap = AtomicSwapSelected;

    if (Wallet.Active == null)
    {
      atomicSwap.ErrorPurchase = Wallet.REASON_WALLET_MISSING;
      return;
    }

    if (!await Wallet.AskPassword())
      return;

    atomicSwap.AddressReceive = Wallet.GetAddressMain();

    if (await SendRequestPurchase(atomicSwap, "reserveAtomicSwap", new Dictionary<string, object>
    {
      ["iDAtomicSwap"] = atomicSwap.ID,
      ["addressReceive"] = atomicSwap.AddressReceive,
      ["fee"] = FeeReservation,
      ["keysPrivate"] = Wallet.Active.DeriveKeysPrivate([atomicSwap.AddressReceive])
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
    WalletKeys walletReceiving = Wallet.Wallets.First(wallet => wallet.OwnsAddress(atomicSwap.AddressReceive));

    if (walletReceiving != Wallet.Active)
    {
      atomicSwap.ErrorPurchase = $"Choose {walletReceiving.Name} first, because it receives this purchase. A payment from another wallet would show everybody that both wallets belong to the same person.";
      return;
    }

    if (!await Wallet.AskPassword())
      return;

    if (await SendRequestPurchase(atomicSwap, "payAtomicSwap", new Dictionary<string, object>
    {
      ["iDAtomicSwap"] = atomicSwap.ID,
      ["addressReceive"] = atomicSwap.AddressReceive,
      ["address"] = atomicSwap.Address,
      ["amountBitcoin"] = atomicSwap.AmountBitcoin,
      ["feeMax"] = atomicSwap.FeeMax,
      ["keysPrivate"] = Wallet.DeriveKeysSpending()
    }))
    {
      atomicSwap.IsPaymentSent = true;
      Wallet.IsPaymentWaiting = true;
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

    PurchasesUnlisted.RemoveAll(atomicSwap => atomicSwap.IsOutdated(BlockchainBToken.Blocks));
    PurchasesUnlisted.ForEach(atomicSwap => atomicSwap.ShowRemoval());

    PlaceItems(AtomicSwapsLanded.Where(atomicSwap => atomicSwap.IsPurchase || atomicSwap.IsPaymentCancelled).Concat(PurchasesUnlisted.Where(atomicSwap => atomicSwap.State != null)), Purchases);
    PlaceItems(PurchasesUnlisted.Where(atomicSwap => atomicSwap.State == null), PurchasesRemoved);

    if (!BlockchainBitcoin.Blocks[^1].IsFlying)
      PlaceItems(AtomicSwapsForeign.Where(atomicSwap => atomicSwap.State == AtomicSwap.StateAtomicSwap.Open || atomicSwap.AddressReceive != null && !atomicSwap.IsReleased && !atomicSwap.IsRefunded), AtomicSwapsOpen);

    ShowHintsReservation();
    ReserveCommand.NotifyCanExecuteChanged();
  }

  internal static void PlaceItems<T>(IEnumerable<T> itemsListed, ObservableCollection<T> items)
  {
    foreach (T item in items.Except(itemsListed).ToList())
      items.Remove(item);

    foreach (T item in itemsListed.Except(items).ToList())
      items.Add(item);
  }
}
