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
    ["level"] = nameof(LevelWithdrawalAuto)
  };

  const int COUNT_PERIODS_BUDGET_DAY = 144;

  Dictionary<string, string> ErrorsProperty = [];

  long? LevelWithdrawalAutoNode;

  long BudgetNode;

  public event EventHandler<DataErrorsChangedEventArgs> ErrorsChanged;

  public Wallet WalletBitcoin { get; }

  public Wallet WalletBToken { get; }

  public ObservableCollection<Blockchain.Good> Flights { get; } = [];

  [ObservableProperty]
  public partial decimal? Budget { get; set; }

  [ObservableProperty]
  public partial bool IsMining { get; set; }

  [ObservableProperty]
  public partial bool IsFormConverterOpen { get; set; }

  [ObservableProperty]
  public partial string AddressWithdrawal { get; set; }

  [ObservableProperty]
  public partial decimal? FeeWithdrawal { get; set; }

  [ObservableProperty]
  public partial string ErrorWithdrawal { get; set; }

  [ObservableProperty]
  public partial Wallet WalletWithdrawal { get; set; }

  [ObservableProperty]
  public partial bool IsWithdrawalAutoChosen { get; set; }

  [ObservableProperty]
  public partial decimal? LevelWithdrawalAuto { get; set; }


  public Mining()
  {
    WalletBitcoin = new(this, "withdrawBitcoin", "Bitcoin Wallet", isAutoOffered: false);
    WalletBToken = new(this, "withdrawRevenueMiner", "BToken Wallet", isAutoOffered: true);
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
    WalletBitcoin.Funds = snapshotAnchorer.GetProperty("outputsSpendable").EnumerateArray().Sum(outputJSON => outputJSON.GetProperty("value").GetInt64());
    WalletBitcoin.Address = snapshotAnchorer.GetProperty("addressFunding").GetString();

    IsMining = snapshotMiner.GetProperty("isMining").GetBoolean();

    JsonElement revenue = snapshotMiner.GetProperty("revenue");
    WalletBToken.Funds = revenue.ValueKind == JsonValueKind.Null ? null : revenue.GetInt64();
    WalletBToken.BlockReward = snapshotMiner.GetProperty("blockReward").GetInt64();
    WalletBToken.Level = WalletBToken.Funds is long funds ? (double)funds / (funds + 10 * WalletBToken.BlockReward) : null;

    BudgetNode = snapshotMiner.GetProperty("budget").GetInt64();

    JsonElement levelWithdrawalAuto = snapshotMiner.GetProperty("levelWithdrawalAuto");
    LevelWithdrawalAutoNode = levelWithdrawalAuto.ValueKind == JsonValueKind.Null ? null : levelWithdrawalAuto.GetInt64();
    WalletBToken.IsAutoActive = LevelWithdrawalAutoNode != null;
  }

  [RelayCommand]
  async Task ToggleMining()
  {
    if (IsMining)
      await SendRequestMiner("stopMining", null);
    else
      await SendRequestMiner("startMining", new Dictionary<string, object>
      {
        ["budget"] = Budget is decimal budget ? Math.Round(budget / COUNT_PERIODS_BUDGET_DAY) : null
      });
  }

  [RelayCommand]
  void OpenFormConverter()
  {
    ClearErrors();

    if (BudgetNode > 0)
      Budget = COUNT_PERIODS_BUDGET_DAY * BudgetNode;

    IsFormConverterOpen = true;
  }

  [RelayCommand]
  void CloseFormConverter()
  {
    IsFormConverterOpen = false;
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

  void OpenFormWithdrawal(Wallet wallet)
  {
    ClearErrors();
    IsWithdrawalAutoChosen = wallet.IsAutoActive;
    LevelWithdrawalAuto = LevelWithdrawalAutoNode;
    WalletWithdrawal = wallet;
  }

  [RelayCommand]
  void CancelWithdrawal()
  {
    WalletWithdrawal = null;
  }

  [RelayCommand]
  async Task Withdraw()
  {
    bool isAccepted = IsWithdrawalAutoChosen
      ? await SendRequestWithdrawal("setWithdrawalAutoMiner", new Dictionary<string, object>
      {
        ["address"] = AddressWithdrawal,
        ["fee"] = FeeWithdrawal,
        ["level"] = LevelWithdrawalAuto
      })
      : await SendRequestWithdrawal(WalletWithdrawal.MethodWithdrawal, new Dictionary<string, object>
      {
        ["address"] = AddressWithdrawal,
        ["fee"] = FeeWithdrawal
      });

    if (isAccepted)
    {
      if (WalletWithdrawal == WalletBitcoin)
        WalletBitcoin.Chain.SendCopy(WalletBitcoin);

      WalletWithdrawal = null;
    }
  }

  [RelayCommand]
  async Task StopWithdrawalAuto()
  {
    if (!IsWithdrawalAutoChosen && WalletWithdrawal.IsAutoActive)
      await SendRequestWithdrawal("stopWithdrawalAutoMiner", null);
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
