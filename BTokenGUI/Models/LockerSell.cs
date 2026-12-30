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
  public partial long? ValueSale { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(SellCommand))]
  public partial decimal? AmountSale { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(SellCommand))]
  public partial decimal? PriceSale { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(SellCommand))]
  public partial long? FeeSale { get; set; }

  [ObservableProperty]
  public partial Func<string> StateSaleLast { get; set; }

  [ObservableProperty]
  public partial List<Blockchain.Chip> SalesInLocker { get; set; } = [];


  bool CanSell()
  {
    return Wallet.Active == null
      || GoodSaleSelected != null
      && (GoodSaleSelected == GoodSaleBToken ? AccountSale != null && ValueSale > 0 : AmountSale > 0)
      && PriceSale > 0 && FeeSale != null;
  }

  [RelayCommand(CanExecute = nameof(CanSell))]
  async Task Sell()
  {
    if (Wallet.Active == null)
    {
      StateSaleLast = () => Wallet.REASON_WALLET_MISSING;
      return;
    }

    try
    {
      bool isBToken = GoodSaleSelected == GoodSaleBToken;
      Wallet.Account account = isBToken ? AccountSale : GoodSaleSelected.AccountCustomToken;
      long value = isBToken ? ValueSale.Value : (long)AmountSale.Value;
      long fee = FeeSale.Value;
      long reserveRent = account.ReserveRent;
      long balanceSpendable = account.GetBalanceSpendable();

      if (isBToken && value > balanceSpendable - fee)
      {
        StateSaleLast = () => $"The balance of the account{(reserveRent > 0 ? $" without the reserve of {UnitBToken.Chosen.Format(reserveRent)} for the rent" : "")}, {UnitBToken.Chosen.Format(balanceSpendable)}, does not cover the value of {UnitBToken.Chosen.Format(value)} plus the fee of {UnitBToken.Chosen.Format(fee)}.";
        return;
      }

      string hash = await Wallet.SellAtomicSwap(account.Address, GoodSaleSelected.IDCustomToken, value, ConvertToUnits(PriceSale.Value), fee);

      StateSaleLast = () => $"Sent atomic swap {hash}.";
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException or OverflowException)
    {
      StateSaleLast = () => exception.Message;
    }
  }

  static long ConvertToUnits(decimal coins)
  {
    return (long)Math.Round(coins * SATOSHIS_PER_BITCOIN, MidpointRounding.AwayFromZero);
  }

  internal static string FormatCoins(long units)
  {
    return $"{units / SATOSHIS_PER_BITCOIN:0.########}";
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
    SellCommand.NotifyCanExecuteChanged();

    List<AtomicSwap> sales = [.. AtomicSwapsLanded.Where(atomicSwap => atomicSwap.IsSale && atomicSwap.State is not (AtomicSwap.StateAtomicSwap.Released or AtomicSwap.StateAtomicSwap.Refunded or AtomicSwap.StateAtomicSwap.Deleted))];

    if (!sales.SequenceEqual(SalesInLocker.Select(chip => chip.AtomicSwap)))
      SalesInLocker = [.. sales.Select(atomicSwap => new Blockchain.Chip(atomicSwap, block: null))];
  }
}
