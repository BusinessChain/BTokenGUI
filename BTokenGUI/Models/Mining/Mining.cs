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
    ["budget"] = nameof(Budget)
  };

  static readonly Dictionary<string, string> TextsReasonIdle = new()
  {
    ["bitcoinBehind"] = "Waiting for the Bitcoin chain to reach its tip",
    ["bitcoinNoPeer"] = "Waiting for a Bitcoin peer to connect",
    ["accountsBehind"] = "Waiting for the accounts to reach the tip",
    ["coinbaseAccountMissing"] = "No address of the wallet can receive the block reward at the moment",
    ["blockCreationFailed"] = "Creating the next block failed",
    ["fundsInsufficient"] = "The funds tank cannot pay an anchor",
    ["fundsLocked"] = "Waiting for an anchor to confirm, which frees the funds"
  };

  const int COUNT_PERIODS_BUDGET_DAY = 144;

  Dictionary<string, string> ErrorsProperty = [];

  long BudgetNode;

  long CostAnchor;

  string ReasonIdle;

  string ReasonStop;

  public event EventHandler<DataErrorsChangedEventArgs> ErrorsChanged;

  public AnchorerBitcoin AnchorerBitcoin { get; }

  public TankBToken TankBToken { get; }

  public Wallet Wallet { get; set; }

  public ObservableCollection<Blockchain.Good> Flights { get; } = [];

  [ObservableProperty]
  public partial decimal? Budget { get; set; }

  [ObservableProperty]
  public partial string Reason { get; set; }

  [ObservableProperty]
  public partial long FeeAnchor { get; set; }

  [ObservableProperty]
  public partial decimal? AnchorsPerDay { get; set; }

  [ObservableProperty]
  public partial decimal? DaysFunds { get; set; }

  [ObservableProperty]
  public partial bool IsMining { get; set; }

  [ObservableProperty]
  public partial WalletKeys WalletShown { get; set; }

  [ObservableProperty]
  public partial string ErrorMining { get; set; }

  [ObservableProperty]
  public partial string LevelSOS { get; set; }

  [ObservableProperty]
  public partial bool IsFormMinerOpen { get; set; }

  [ObservableProperty]
  public partial string AddressWithdrawal { get; set; }

  [ObservableProperty]
  public partial decimal? FeeWithdrawal { get; set; }

  [ObservableProperty]
  public partial string ErrorWithdrawal { get; set; }

  [ObservableProperty]
  public partial string WarningLink { get; set; }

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
    ErrorMining = null;
    ErrorWithdrawal = null;

    List<string> properties = [.. ErrorsProperty.Keys];
    ErrorsProperty.Clear();

    properties.ForEach(p => ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(p)));
  }

  public void Update(JsonElement snapshotAnchorer, JsonElement snapshotMiner)
  {
    AnchorerBitcoin.Funds = snapshotAnchorer.GetProperty("chipsOutputSpendable").EnumerateArray().Sum(outputJSON => outputJSON.GetProperty("value").GetInt64());
    AnchorerBitcoin.AddressesSpendable = ReadAddresses(snapshotAnchorer.GetProperty("chipsOutputSpendable"));
    AnchorerBitcoin.AddressesAnchored = ReadAddresses(snapshotAnchorer.GetProperty("outputsAnchored"));

    IsMining = snapshotMiner.GetProperty("isMining").GetBoolean();

    TankBToken.BlockReward = snapshotMiner.GetProperty("blockReward").GetInt64();

    BudgetNode = snapshotMiner.GetProperty("budget").GetInt64();
    FeeAnchor = snapshotMiner.GetProperty("feeAnchor").GetInt64();
    CostAnchor = snapshotMiner.GetProperty("costAnchor").GetInt64();
    ReasonIdle = snapshotMiner.GetProperty("reasonIdle").GetString();
    ReasonStop = snapshotMiner.GetProperty("reasonStop").GetString();

    if (ReasonStop != null)
      Reason = ReasonStop[(ReasonStop.IndexOf(':') + 1)..].Trim();
    else if (ReasonIdle != null)
      Reason = TextsReasonIdle.GetValueOrDefault(ReasonIdle, ReasonIdle);
    else
      Reason = null;

    if (ReasonStop != null || ReasonIdle == "coinbaseAccountMissing")
      LevelSOS = "red";
    else if (ReasonIdle != null)
      LevelSOS = "orange";
    else
      LevelSOS = null;

    UpdateYieldBudget();
  }

  static List<string> ReadAddresses(JsonElement outputs)
  {
    return outputs.EnumerateArray().Select(output => output.GetProperty("address").GetString()).ToList();
  }

  partial void OnBudgetChanged(decimal? value)
  {
    UpdateYieldBudget();
  }

  void UpdateYieldBudget()
  {
    if (Budget is not decimal budget || budget <= 0 || CostAnchor <= 0)
    {
      AnchorsPerDay = null;
      DaysFunds = null;
      return;
    }

    AnchorsPerDay = budget / CostAnchor;
    DaysFunds = AnchorerBitcoin.Funds / budget;
  }

  partial void OnIsMiningChanged(bool value)
  {
    ShowWallet();
  }

  internal void ShowWallet()
  {
    WalletShown = IsMining ? Wallet.FindWallet(Wallet.ID_WALLET_MINING) : Wallet.Active;
  }

  [RelayCommand]
  async Task ToggleMining()
  {
    if (IsMining)
      await SendRequestMiner("stopMining", null);
    else if (Wallet.Active is not WalletKeys wallet)
      ErrorMining = Wallet.REASON_WALLET_MISSING;
    else if (await Wallet.AskPassword())
    {
      Wallet.StoreWallet(Wallet.ID_WALLET_MINING, wallet);
      await SendRequestMiner("startMining", new Dictionary<string, object>
      {
        ["budget"] = Budget is decimal budget ? Math.Round(budget / COUNT_PERIODS_BUDGET_DAY) : null,
        ["addresses"] = wallet.Addresses,
        ["keysPrivate"] = wallet.DeriveKeysPrivate([wallet.Addresses[0], .. AnchorerBitcoin.AddressesSpendable, .. AnchorerBitcoin.AddressesAnchored])
      });
    }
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
      if (!MarkErrors(exception))
        ErrorMining = exception.Message;
    }
  }

  partial void OnAddressWithdrawalChanged(string value)
  {
    WarningLink = null;
  }

  internal void ClearFieldsWithdrawal()
  {
    AddressWithdrawal = null;
    FeeWithdrawal = null;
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
    if (Wallet.Active == null)
    {
      ErrorWithdrawal = Wallet.REASON_WALLET_MISSING;
      return;
    }

    WarningLink = Wallet.CreateWarningLink(AddressWithdrawal, WarningLink, "Send");

    if (WarningLink != null)
      return;

    if (!await Wallet.AskPassword())
      return;

    bool isAccepted = await SendRequestWithdrawal("withdrawBitcoin", new Dictionary<string, object>
    {
      ["address"] = AddressWithdrawal,
      ["fee"] = FeeWithdrawal,
      ["keysPrivate"] = Wallet.DeriveKeysSpending()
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
