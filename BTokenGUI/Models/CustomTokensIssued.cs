using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.Models;

public partial class CustomTokensIssued : FormCustomTokens
{
  public ObservableCollection<Wallet.Account> AccountsIssuing { get; } = [];

  [ObservableProperty]
  public partial Wallet.Account Selected { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
  public partial Wallet.Account AccountNew { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
  public partial string NameNew { get; set; }

  [ObservableProperty]
  public partial string Address { get; set; }

  [ObservableProperty]
  public partial long Amount { get; set; }

  [ObservableProperty]
  public partial long BalanceDeletionWarned { get; set; }

  [ObservableProperty]
  public partial bool IsReleaseWarned { get; set; }


  public CustomTokensIssued(Wallet wallet)
    : base(wallet)
  { }

  internal void Update()
  {
    Locker.PlaceItems(Wallet.Accounts.Where(account => account.Name != null), AccountsIssuing);
  }

  partial void OnSelectedChanged(Wallet.Account value)
  {
    BalanceDeletionWarned = 0;
    IsReleaseWarned = false;
  }

  partial void OnAddressChanged(string value)
  {
    BalanceDeletionWarned = 0;
  }

  bool CanCreate()
  {
    return AccountNew != null && !string.IsNullOrEmpty(NameNew);
  }

  [RelayCommand(CanExecute = nameof(CanCreate))]
  async Task Create()
  {
    await SendTXName(AccountNew.Address, NameNew, isRevocation: false);
  }

  [RelayCommand]
  async Task Release()
  {
    if (!IsReleaseWarned)
    {
      IsReleaseWarned = true;
      return;
    }

    IsReleaseWarned = false;

    await SendTXName(Selected.Address, Selected.Name, isRevocation: true);
  }

  async Task SendTXName(string addressSource, string name, bool isRevocation)
  {
    await ShowState(() => SendTX("createTXCustomTokenNameUnsigned", addressSource, new Dictionary<string, object> { ["name"] = name, ["isRevocation"] = isRevocation }));
  }

  [RelayCommand]
  async Task Mint()
  {
    await ShowState(() => SendTX("createTXCustomTokenUnsigned", Selected.Address, new Dictionary<string, object>
    {
      ["iDCustomToken"] = Selected.Address,
      ["address"] = Address,
      ["amount"] = Amount
    }));
  }

  [RelayCommand]
  async Task Delete()
  {
    if (BalanceDeletionWarned == 0)
    {
      await ShowState(WarnDeletion);
      return;
    }

    BalanceDeletionWarned = 0;

    await ShowState(() => SendTX("createTXCustomTokenDeletionUnsigned", Selected.Address, new Dictionary<string, object> { ["address"] = Address }));
  }

  async Task<string> WarnDeletion()
  {
    Wallet.Account accountIssuing = Selected;
    string address = Address;

    JsonElement balance = await Node.SendRequest("getBalanceAccount", new Dictionary<string, object> { ["address"] = address });

    if (balance.ValueKind == JsonValueKind.Null)
      return "The balance is unknown while the accounts synchronize.";

    long balanceDeletion = balance.GetProperty("customTokens").EnumerateArray()
      .Where(customToken => customToken.GetProperty("iDCustomToken").GetString() == accountIssuing.Address)
      .Sum(customToken => customToken.GetProperty("balance").GetInt64());

    if (balanceDeletion == 0)
      return $"The address {address} does not hold the custom token {accountIssuing.Name}.";

    if (accountIssuing == Selected && address == Address)
      BalanceDeletionWarned = balanceDeletion;

    return null;
  }
}
