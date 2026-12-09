using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.Models;

public partial class Mining : ObservableObject, INotifyDataErrorInfo
{
  static readonly Dictionary<string, string> PropertiesParameter = new()
  {
    ["address"] = nameof(AddressWithdrawal),
    ["fee"] = nameof(FeeWithdrawal),
    ["budget"] = nameof(Budget),
    ["keyPublicExtended"] = nameof(KeyPublicExtended)
  };

  const int COUNT_PERIODS_BUDGET_DAY = 144;

  Dictionary<string, string> ErrorsProperty = [];

  long BudgetNode;

  public event EventHandler<DataErrorsChangedEventArgs> ErrorsChanged;

  public AnchorerBitcoin AnchorerBitcoin { get; }

  public TankBToken TankBToken { get; }

  public ObservableCollection<Blockchain.Good> Flights { get; } = [];

  [ObservableProperty]
  public partial decimal? Budget { get; set; }

  [ObservableProperty]
  public partial string KeyPublicExtended { get; set; }

  [ObservableProperty]
  public partial bool IsMining { get; set; }

  [ObservableProperty]
  public partial bool IsFormMinerOpen { get; set; }

  [ObservableProperty]
  public partial string AddressWithdrawal { get; set; }

  [ObservableProperty]
  public partial decimal? FeeWithdrawal { get; set; }

  [ObservableProperty]
  public partial string ErrorWithdrawal { get; set; }

  [ObservableProperty]
  public partial Tank TankWithdrawal { get; set; }


  public Mining()
  {
    AnchorerBitcoin = new(this, "Bitcoin Anchorer");
    TankBToken = new(this, "BToken Wallet");
  }

  public bool HasErrors
  {
    get
    {
      return ErrorsProperty.Count > 0;
    }
  }

  public IEnumerable GetErrors(string propertyName)
  {
    if (propertyName != null && ErrorsProperty.TryGetValue(propertyName, out string error))
      return new[] { error };

    return Array.Empty<string>();
  }

  bool MarkErrors(Exception exception)
  {
    foreach (string parameter in (exception as RPCException)?.Parameters ?? [])
      if (PropertiesParameter.TryGetValue(parameter, out string property))
      {
        ErrorsProperty[property] = exception.Message;
        ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(property));
      }

    return ErrorsProperty.Count > 0;
  }

  void ClearErrors()
  {
    ErrorWithdrawal = null;

    List<string> properties = [.. ErrorsProperty.Keys];
    ErrorsProperty.Clear();

    properties.ForEach(p => ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(p)));
  }

  public void Update(JsonElement snapshotAnchorer, JsonElement snapshotMiner)
  {
    AnchorerBitcoin.Funds = snapshotAnchorer.GetProperty("chipsOutputSpendable").EnumerateArray().Sum(outputJSON => outputJSON.GetProperty("value").GetInt64());
    AnchorerBitcoin.Address = snapshotAnchorer.GetProperty("addressFunding").GetString();

    IsMining = snapshotMiner.GetProperty("isMining").GetBoolean();

    JsonElement revenue = snapshotMiner.GetProperty("revenue");
    TankBToken.Funds = revenue.ValueKind == JsonValueKind.Null ? null : revenue.GetInt64();
    TankBToken.BlockReward = snapshotMiner.GetProperty("blockReward").GetInt64();
    TankBToken.Level = TankBToken.Funds is long funds ? (double)funds / (funds + 10 * TankBToken.BlockReward) : null;

    BudgetNode = snapshotMiner.GetProperty("budget").GetInt64();
  }

  [RelayCommand]
  async Task ToggleMining()
  {
    if (IsMining)
      await SendRequestMiner("stopMining", null);
    else
      await SendRequestMiner("startMining", new Dictionary<string, object>
      {
        ["budget"] = Budget is decimal budget ? Math.Round(budget / COUNT_PERIODS_BUDGET_DAY) : null,
        ["keyPublicExtended"] = KeyPublicExtended
      });
  }

  [RelayCommand]
  void OpenFormMiner()
  {
    ClearErrors();

    if (BudgetNode > 0)
      Budget = COUNT_PERIODS_BUDGET_DAY * BudgetNode;

    IsFormMinerOpen = true;
  }

  [RelayCommand]
  void CloseFormMiner()
  {
    IsFormMinerOpen = false;
  }

  async Task SendRequestMiner(string method, object parameters)
  {
    ClearErrors();

    try
    {
      await Node.SendRequest(method, parameters);
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
    {
      MarkErrors(exception);
    }
  }

  internal void OpenFormWithdrawal(Tank tank)
  {
    ClearErrors();
    TankWithdrawal = tank;
  }

  [RelayCommand]
  void CancelWithdrawal()
  {
    TankWithdrawal = null;
  }

  [RelayCommand]
  async Task Withdraw()
  {
    bool isAccepted = await SendRequestWithdrawal("withdrawBitcoin", new Dictionary<string, object>
    {
      ["address"] = AddressWithdrawal,
      ["fee"] = FeeWithdrawal
    });

    if (isAccepted)
    {
      AnchorerBitcoin.Chain.SendCopy(AnchorerBitcoin);
      TankWithdrawal = null;
    }
  }

  async Task<bool> SendRequestWithdrawal(string method, object parameters)
  {
    ClearErrors();

    try
    {
      await Node.SendRequest(method, parameters);
      return true;
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
    {
      if (!MarkErrors(exception))
        ErrorWithdrawal = exception.Message;

      return false;
    }
  }
}
