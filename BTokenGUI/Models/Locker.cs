using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.Models;

public partial class Locker : ObservableObject
{
  public List<AtomicSwap> AtomicSwaps { get; private set; } = [];

  [ObservableProperty]
  public partial AtomicSwap AtomicSwapShown { get; set; }

  [ObservableProperty]
  public partial bool IsFormLockerOpen { get; set; }

  Blockchain BlockchainBitcoin;
  Blockchain BlockchainBToken;
  Wallet Wallet;
  List<AtomicSwap> AtomicSwapsLanded = [];
  List<AtomicSwap> AtomicSwapsForeign = [];
  AtomicSwap AtomicSwapChosen;

  const decimal SATOSHIS_PER_BITCOIN = 100_000_000;


  public Locker(Blockchain blockchainBitcoin, Blockchain blockchainBToken, Wallet wallet)
  {
    BlockchainBitcoin = blockchainBitcoin;
    BlockchainBToken = blockchainBToken;
    Wallet = wallet;
    BlockchainBitcoin.Locker = this;
    BlockchainBToken.Locker = this;
    Wallet.Locker = this;
  }

  internal void ClearFields()
  {
    GoodSaleSelected = GoodSaleBToken;
    AccountSale = null;
    ValueSale = FeeSale = FeeAcceptance = null;
    AmountSale = PriceSale = FeeReservation = null;
    StateSaleLast = null;
    StateAcceptanceLast = null;
  }

  internal void Update(JsonElement atomicSwapsJSON)
  {
    List<AtomicSwap> atomicSwaps = [];
    List<AtomicSwap> atomicSwapsForeign = [];
    List<AtomicSwap> atomicSwapsOwn = [.. AtomicSwaps, .. PurchasesUnlisted];

    foreach (JsonElement atomicSwapJSON in atomicSwapsJSON.ValueKind == JsonValueKind.Array ? atomicSwapsJSON.EnumerateArray().ToList() : [])
    {
      bool isSale = Wallet.OwnsAddress(atomicSwapJSON.GetProperty("address").GetString());
      string iD = atomicSwapJSON.GetProperty("iDAtomicSwap").GetString();
      bool isPurchase = Wallet.IsPurchase(atomicSwapJSON)
        || atomicSwapJSON.GetProperty("isDeleted").GetBoolean() && atomicSwapsOwn.Any(atomicSwapListed => atomicSwapListed.ID == iD && atomicSwapListed.IsPurchase);
      bool isOwn = isSale || isPurchase || atomicSwapJSON.GetProperty("isPaymentCancelled").GetBoolean();
      int heightCreated = atomicSwapJSON.GetProperty("heightCreated").GetInt32();
      AtomicSwap atomicSwap = (isOwn ? atomicSwapsOwn : AtomicSwapsForeign).FirstOrDefault(atomicSwapListed => atomicSwapListed.ID == iD && atomicSwapListed.HeightCreated == heightCreated && !atomicSwapListed.IsUnlisted) ?? new(atomicSwapJSON, isSale);

      atomicSwap.Update(atomicSwapJSON, isPurchase, Wallet.Logos);

      if (atomicSwapJSON.TryGetProperty("heightBitcoinReservation", out _))
        IDsReservationSent.Remove(iD);

      atomicSwap.IsReservationSent = IDsReservationSent.Contains(iD);
      (isOwn ? atomicSwaps : atomicSwapsForeign).Add(atomicSwap);
    }

    PurchasesUnlisted = [.. atomicSwapsOwn.Concat(AtomicSwapsForeign)
      .Where(atomicSwap => atomicSwap.IsPaymentKnown() && !atomicSwap.IsFinished() && !atomicSwaps.Concat(atomicSwapsForeign).Any(atomicSwap.IsReplacedBy))];

    if (atomicSwapsJSON.ValueKind == JsonValueKind.Array)
      PurchasesUnlisted.ForEach(atomicSwap => atomicSwap.IsUnlisted = true);

    AtomicSwaps = [.. atomicSwaps.OrderBy(atomicSwap => atomicSwap.HeightCreated)];
    AtomicSwapsForeign = [.. atomicSwapsForeign.OrderBy(atomicSwap => atomicSwap.HeightCreated)];

    Wallet.IsPaymentWaiting = AtomicSwaps.Concat(AtomicSwapsForeign).Concat(PurchasesUnlisted).Any(atomicSwap => atomicSwap.IsPaymentSent);
    Wallet.Mint.UpdateAtomicSwaps([.. AtomicSwaps, .. AtomicSwapsForeign]);
  }

  internal void Show()
  {
    if (BlockchainBitcoin.Blocks.All(block => block.IsFlying) || BlockchainBToken.Blocks.All(block => block.IsFlying))
      return;

    AtomicSwaps.ForEach(atomicSwap => atomicSwap.Show(BlockchainBitcoin.Blocks, BlockchainBToken.Blocks));
    AtomicSwapsLanded = [.. AtomicSwaps.Where(atomicSwap => atomicSwap.State != null)];

    if (!AtomicSwapsLanded.Contains(AtomicSwapChosen))
      AtomicSwapChosen = null;

    AtomicSwapShown = AtomicSwapChosen ?? AtomicSwapsLanded.LastOrDefault();
    ShiftAtomicSwapCommand.NotifyCanExecuteChanged();
    ShowSales();
    ShowPurchases();
  }

  [RelayCommand]
  void OpenFormLocker()
  {
    IsFormLockerOpen = true;
  }

  [RelayCommand]
  void CloseFormLocker()
  {
    IsFormLockerOpen = false;
  }

  [RelayCommand(CanExecute = nameof(CanShiftAtomicSwap))]
  void ShiftAtomicSwap(int step)
  {
    AtomicSwapShown = AtomicSwapsLanded[AtomicSwapsLanded.IndexOf(AtomicSwapShown) + step];
    AtomicSwapChosen = AtomicSwapShown == AtomicSwapsLanded[^1] ? null : AtomicSwapShown;
    ShiftAtomicSwapCommand.NotifyCanExecuteChanged();
  }

  bool CanShiftAtomicSwap(int step)
  {
    int index = AtomicSwapsLanded.IndexOf(AtomicSwapShown) + step;

    return index >= 0 && index < AtomicSwapsLanded.Count;
  }
}
