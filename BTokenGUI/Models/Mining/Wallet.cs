using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.Models;

public partial class Mining
{
  public partial class Wallet : ObservableObject
  {
    const decimal UNITS_PER_BTK = 100_000_000;

    static readonly int[] CountsCoinbaseLabeled = [1, 5, 10, 20, 50, 200];

    Mining Mining;

    public string MethodWithdrawal { get; }

    public string TitleWithdrawal { get; }

    public bool IsAutoOffered { get; }

    public Blockchain Chain { get; set; }

    public ObservableCollection<Blockchain.Chip> Chips { get; } = [];

    public ObservableCollection<Blockchain.Chip> OutputsAnchored { get; } = [];

    [ObservableProperty]
    public partial string Address { get; set; }

    [ObservableProperty]
    public partial long? Funds { get; set; }

    [ObservableProperty]
    public partial long? FundsUnconfirmed { get; set; }

    [ObservableProperty]
    public partial long ValueAnchored { get; set; }

    [ObservableProperty]
    public partial long FeesAnchors { get; set; }

    [ObservableProperty]
    public partial double? Level { get; set; }

    [ObservableProperty]
    public partial long BlockReward { get; set; }

    [ObservableProperty]
    public partial List<string> LabelsScale { get; set; }

    [ObservableProperty]
    public partial bool IsAutoActive { get; set; }


    public Wallet(Mining mining, string methodWithdrawal, string titleWithdrawal, bool isAutoOffered)
    {
      Mining = mining;
      MethodWithdrawal = methodWithdrawal;
      TitleWithdrawal = titleWithdrawal;
      IsAutoOffered = isAutoOffered;
    }

    partial void OnBlockRewardChanged(long value)
    {
      LabelsScale = CountsCoinbaseLabeled.Select(count => (count * value / UNITS_PER_BTK).ToString("0.########")).ToList();
    }

    [RelayCommand]
    void OpenPanel()
    {
      Mining.OpenFormWithdrawal(this);
    }
  }
}
