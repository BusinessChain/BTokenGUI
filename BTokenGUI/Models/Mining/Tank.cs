using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.Models;

public partial class Tank : ObservableObject
{
  Mining Mining;

  public string TitleWithdrawal { get; }

  public Blockchain Chain { get; set; }

  public ObservableCollection<Blockchain.Chip> Chips { get; } = [];

  [ObservableProperty]
  public partial long? Funds { get; set; }


  public Tank(Mining mining, string titleWithdrawal)
  {
    Mining = mining;
    TitleWithdrawal = titleWithdrawal;
  }

  [RelayCommand]
  void OpenPanel()
  {
    Mining.OpenFormWithdrawal(this);
  }
}

public partial class AnchorerBitcoin : Tank
{
  public ObservableCollection<Blockchain.Chip> OutputsAnchored { get; } = [];

  [ObservableProperty]
  public partial string Address { get; set; }

  [ObservableProperty]
  public partial long? FundsUnconfirmed { get; set; }

  [ObservableProperty]
  public partial long ValueAnchored { get; set; }

  [ObservableProperty]
  public partial long FeesAnchors { get; set; }


  public AnchorerBitcoin(Mining mining, string titleWithdrawal)
    : base(mining, titleWithdrawal)
  {
  }
}

public partial class TankBToken : Tank
{
  const decimal UNITS_PER_BTK = 100_000_000;

  static readonly int[] CountsCoinbaseLabeled = [1, 5, 10, 20, 50, 200];

  [ObservableProperty]
  public partial double? Level { get; set; }

  [ObservableProperty]
  public partial long BlockReward { get; set; }

  [ObservableProperty]
  public partial List<string> LabelsScale { get; set; }


  public TankBToken(Mining mining, string titleWithdrawal)
    : base(mining, titleWithdrawal)
  {
  }

  partial void OnBlockRewardChanged(long value)
  {
    LabelsScale = CountsCoinbaseLabeled.Select(count => (count * value / UNITS_PER_BTK).ToString("0.########")).ToList();
  }
}
