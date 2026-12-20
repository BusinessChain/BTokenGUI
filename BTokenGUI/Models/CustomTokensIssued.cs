using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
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
  public partial string NameNew { get; set; }

  [ObservableProperty]
  public partial string NameFileContract { get; set; }

  [ObservableProperty]
  public partial string Address { get; set; }

  [ObservableProperty]
  public partial long Amount { get; set; }

  [ObservableProperty]
  public partial long BalanceDeletionWarned { get; set; }

  [ObservableProperty]
  public partial bool IsReleaseWarned { get; set; }

  public ObservableCollection<AtomicSwap> AtomicSwapsLocking { get; } = [];

  [ObservableProperty]
  public partial AtomicSwap AtomicSwapSelected { get; set; }

  [ObservableProperty]
  public partial bool IsDeletionAtomicSwapWarned { get; set; }

  List<AtomicSwap> AtomicSwaps = [];
  string HashContract = HashContractEmpty;

  static readonly string HashContractEmpty = Convert.ToHexString(SHA256.HashData([]));


  public CustomTokensIssued(Wallet wallet)
    : base(wallet)
  { }

  internal void Update()
  {
    Locker.PlaceItems(Wallet.Accounts.Where(account => account.Name != null), AccountsIssuing);
  }

  internal void UpdateAtomicSwaps(List<AtomicSwap> atomicSwaps)
  {
    AtomicSwaps = atomicSwaps;
    ShowAtomicSwaps();
  }

  void ShowAtomicSwaps()
  {
    Locker.PlaceItems(AtomicSwaps.Where(atomicSwap => Selected != null && atomicSwap.IDCustomToken == Selected.IDCustomToken && !atomicSwap.IsFinished()), AtomicSwapsLocking);
  }

  partial void OnSelectedChanged(Wallet.Account value)
  {
    BalanceDeletionWarned = 0;
    IsReleaseWarned = false;
    ShowAtomicSwaps();
  }

  partial void OnAtomicSwapSelectedChanged(AtomicSwap value)
  {
    IsDeletionAtomicSwapWarned = false;
  }

  partial void OnAddressChanged(string value)
  {
    BalanceDeletionWarned = 0;
  }

  bool CanCreate()
  {
    return !string.IsNullOrEmpty(NameNew);
  }

  [RelayCommand(CanExecute = nameof(CanCreate))]
  async Task Create()
  {
    StateLast = await DescribeResult(async () =>
    {
      string state = await SendTX("createTXCustomTokenCreationUnsigned", await Wallet.FindAddressIssuing(), Fee, new Dictionary<string, object> { ["name"] = NameNew, ["hashContract"] = HashContract });

      RemoveContract();

      return state;
    });
  }

  internal async Task LoadContract(Stream stream, string nameFile)
  {
    HashContract = Convert.ToHexString(await SHA256.HashDataAsync(stream));
    NameFileContract = nameFile;
  }

  [RelayCommand]
  void RemoveContract()
  {
    HashContract = HashContractEmpty;
    NameFileContract = null;
  }

  internal static string DescribeContract(string hashContract)
  {
    return hashContract == HashContractEmpty ? "no contract" : hashContract;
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

    StateLast = await DescribeResult(() => SendTX("createTXCustomTokenAcceptanceUnsigned", Selected.Address, Fee, new Dictionary<string, object> { ["iDCustomToken"] = Selected.IDCustomToken, ["isRevocation"] = true }));
  }

  [RelayCommand]
  async Task Mint()
  {
    StateLast = await DescribeResult(() => SendTX("createTXCustomTokenUnsigned", Selected.Address, Fee, new Dictionary<string, object>
    {
      ["iDCustomToken"] = Selected.IDCustomToken,
      ["address"] = Address,
      ["amount"] = Amount
    }));
  }

  [RelayCommand]
  async Task Delete()
  {
    if (BalanceDeletionWarned == 0)
    {
      StateLast = await DescribeResult(WarnDeletion);
      return;
    }

    BalanceDeletionWarned = 0;

    await SendTXDeletion("address", Address);
  }

  [RelayCommand]
  async Task DeleteAtomicSwap()
  {
    if (!IsDeletionAtomicSwapWarned)
    {
      IsDeletionAtomicSwapWarned = true;
      return;
    }

    IsDeletionAtomicSwapWarned = false;

    await SendTXDeletion("iDAtomicSwap", AtomicSwapSelected.ID);
  }

  async Task SendTXDeletion(string nameParameter, string value)
  {
    StateLast = await DescribeResult(() => SendTX("createTXCustomTokenDeletionUnsigned", Selected.Address, Fee, new Dictionary<string, object> { ["iDCustomToken"] = Selected.IDCustomToken, [nameParameter] = value }));
  }

  async Task<string> WarnDeletion()
  {
    Wallet.Account accountIssuing = Selected;
    string address = Address;

    JsonElement balance = await Node.SendRequest("getBalanceAccount", new Dictionary<string, object> { ["address"] = address });

    if (balance.ValueKind == JsonValueKind.Null)
      return "The balance is unknown while the accounts synchronize.";

    long balanceDeletion = balance.GetProperty("customTokens").EnumerateArray()
      .Where(customToken => customToken.GetProperty("iDCustomToken").GetString() == accountIssuing.IDCustomToken)
      .Sum(customToken => customToken.GetProperty("balance").GetInt64());

    if (balanceDeletion == 0)
      return $"The address {address} does not hold the custom token {accountIssuing.Name}.";

    if (accountIssuing == Selected && address == Address)
      BalanceDeletionWarned = balanceDeletion;

    return null;
  }
}
