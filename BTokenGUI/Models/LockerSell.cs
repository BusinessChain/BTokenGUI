using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.Models;

public partial class Locker
{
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
  public partial List<AtomicSwap> SalesInLocker { get; set; } = [];


  bool CanSell()
  {
    return AccountSale != null && ValueSale > 0 && PriceSale > 0 && CountBlocksPaymentSale != null && FeeSale != null;
  }

  [RelayCommand(CanExecute = nameof(CanSell))]
  async Task Sell()
  {
    try
    {
      string hash = await Wallet.SellAtomicSwap(AccountSale.Address, ConvertToUnits(ValueSale.Value), ConvertToUnits(PriceSale.Value), (int)CountBlocksPaymentSale, ConvertToUnits(FeeSale.Value));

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

  void ShowSales()
  {
    List<AtomicSwap> sales = [.. AtomicSwapsLanded.Where(atomicSwap => atomicSwap.IsSale && atomicSwap.State is not (AtomicSwap.StateAtomicSwap.Released or AtomicSwap.StateAtomicSwap.Refunded))];

    if (!sales.SequenceEqual(SalesInLocker))
      SalesInLocker = sales;
  }
}
