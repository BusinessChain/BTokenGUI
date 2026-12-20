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
  public record GoodSale(string Name, string IDCustomToken, Wallet.Account AccountCustomToken);

  static readonly GoodSale GoodSaleBToken = new("BToken", null, null);

  public ObservableCollection<GoodSale> GoodsSale { get; } = [GoodSaleBToken];

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(SellCommand))]
  public partial GoodSale GoodSaleSelected { get; set; } = GoodSaleBToken;

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(SellCommand))]
  public partial Wallet.Account AccountSale { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(SellCommand))]
  public partial decimal? ValueSale { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(SellCommand))]
  public partial decimal? PriceSale { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(SellCommand))]
  public partial decimal? CountBlocksPaymentSale { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(SellCommand))]
  public partial decimal? FeeSale { get; set; }

  [ObservableProperty]
  public partial string StateSaleLast { get; set; }

  [ObservableProperty]
  public partial List<Blockchain.Chip> SalesInLocker { get; set; } = [];


  bool CanSell()
  {
    return GoodSaleSelected != null
      && (GoodSaleSelected == GoodSaleBToken ? AccountSale != null : ValueSale % 1 == 0)
      && ValueSale > 0 && PriceSale > 0 && CountBlocksPaymentSale != null && FeeSale != null;
  }

  [RelayCommand(CanExecute = nameof(CanSell))]
  async Task Sell()
  {
    try
    {
      bool isBToken = GoodSaleSelected == GoodSaleBToken;
      Wallet.Account account = isBToken ? AccountSale : GoodSaleSelected.AccountCustomToken;
      long value = isBToken ? ConvertToUnits(ValueSale.Value) : (long)ValueSale.Value;
      long fee = ConvertToUnits(FeeSale.Value);

      if (isBToken && value > account.GetBalanceSpendable() - fee)
      {
        string reserve = account.ReserveRent > 0 ? $" without the reserve of {FormatCoins(account.ReserveRent)} BTK for the rent" : "";
        StateSaleLast = $"The balance of the account{reserve}, {FormatCoins(account.GetBalanceSpendable())} BTK, does not cover the value of {FormatCoins(value)} BTK plus the fee of {FormatCoins(fee)} BTK.";
        return;
      }

      string hash = await Wallet.SellAtomicSwap(account.Address, GoodSaleSelected.IDCustomToken, value, ConvertToUnits(PriceSale.Value), (int)CountBlocksPaymentSale, fee);

      StateSaleLast = $"Sent atomic swap {hash}.";
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException or OverflowException)
    {
      StateSaleLast = exception.Message;
    }
  }

  static long ConvertToUnits(decimal coins)
  {
    return (long)Math.Round(coins * TankBToken.UNITS_PER_COIN, MidpointRounding.AwayFromZero);
  }

  internal static string FormatCoins(long units)
  {
    return $"{units / TankBToken.UNITS_PER_COIN:0.########}";
  }

  void ShowSales()
  {
    Wallet.Account accountMain = Wallet.Accounts.FirstOrDefault(account => account.Address == Wallet.GetAddressMain());

    PlaceItems(
    [
      GoodSaleBToken,
      .. Wallet.CustomTokens.Accepted.Where(customToken => customToken.Balance > 0).Select(customToken => new GoodSale($"{customToken.Name ?? customToken.ID}, held", customToken.ID, accountMain)),
      .. Wallet.Mint.AccountsIssuing.Select(account => new GoodSale($"{account.Name}, issued", account.IDCustomToken, account))
    ], GoodsSale);

    List<AtomicSwap> sales = [.. AtomicSwapsLanded.Where(atomicSwap => atomicSwap.IsSale && atomicSwap.State is not (AtomicSwap.StateAtomicSwap.Released or AtomicSwap.StateAtomicSwap.Refunded or AtomicSwap.StateAtomicSwap.Deleted))];

    if (!sales.SequenceEqual(SalesInLocker.Select(chip => chip.AtomicSwap)))
      SalesInLocker = [.. sales.Select(atomicSwap => new Blockchain.Chip(atomicSwap, block: null))];
  }
}
