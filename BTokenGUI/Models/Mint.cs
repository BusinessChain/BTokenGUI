using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.Models;

public partial class Mint : FormCustomTokens
{
  public class Coin(Logos.Logo logo)
  {
    public Logos.Logo Logo { get; } = logo;
  }

  public ObservableCollection<Wallet.Account> AccountsIssuing { get; } = [];

  [ObservableProperty]
  public partial Wallet.Account Selected { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
  public partial string NameNew { get; set; }

  [ObservableProperty]
  public partial string NameFileContract { get; set; }

  [ObservableProperty]
  public partial Logos.Logo LogoContract { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
  public partial long? FeeCreation { get; set; } = 0;

  [ObservableProperty]
  public partial string Address { get; set; }

  [ObservableProperty]
  public partial long Amount { get; set; }

  [ObservableProperty]
  public partial string ReasonDeletion { get; set; }

  [ObservableProperty]
  public partial decimal BalanceDeletionWarned { get; set; }

  public ObservableCollection<AtomicSwap> AtomicSwapsLocking { get; } = [];

  [ObservableProperty]
  public partial AtomicSwap AtomicSwapSelected { get; set; }

  [ObservableProperty]
  public partial bool IsDeletionAtomicSwapWarned { get; set; }

  [ObservableProperty]
  public partial bool IsFormMintOpen { get; set; }

  [ObservableProperty]
  public partial bool IsFormCreationOpen { get; set; }

  [ObservableProperty]
  public partial Coin CoinStruck { get; set; }

  List<AtomicSwap> AtomicSwaps = [];
  string HashContract = HashContractEmpty;

  static readonly string HashContractEmpty = Convert.ToHexString(SHA256.HashData([]));


  public Mint(Wallet wallet)
    : base(wallet)
  {
    Wallet.Mint = this;
  }

  [RelayCommand]
  void OpenFormMint()
  {
    IsFormMintOpen = true;
  }

  [RelayCommand]
  void CloseFormMint()
  {
    IsFormMintOpen = false;
  }

  [RelayCommand]
  void OpenFormCreation()
  {
    StateLast = null;
    IsFormCreationOpen = true;
  }

  [RelayCommand]
  void CloseFormCreation()
  {
    IsFormCreationOpen = false;
  }

  internal override void ClearFields()
  {
    base.ClearFields();

    ClearFieldsCreation();
    Address = null;
    Amount = 0;
    ReasonDeletion = null;
  }

  void ClearFieldsCreation()
  {
    NameNew = null;
    FeeCreation = 0;
    RemoveContract();
  }

  internal void Update()
  {
    Locker.PlaceItems(Wallet.Accounts.Where(account => account.Name != null), AccountsIssuing);
    ShowOffers();
  }

  void ShowOffers()
  {
    Locker.PlaceItems(Selected == null ? [] : Selected.Offers.Where(offer => offer.IDCustomToken == Selected.IDCustomToken), Offers);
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
    WarningLink = null;
    ShowOffers();
    ShowAtomicSwaps();
  }

  partial void OnAtomicSwapSelectedChanged(AtomicSwap value)
  {
    IsDeletionAtomicSwapWarned = false;
  }

  partial void OnAddressChanged(string value)
  {
    BalanceDeletionWarned = 0;
    WarningLink = null;
  }

  bool CanCreate()
  {
    return !string.IsNullOrEmpty(NameNew) && FeeCreation != null;
  }

  [RelayCommand(CanExecute = nameof(CanCreate))]
  async Task Create()
  {
    StateLast = await DescribeResult(async () =>
    {
      string hashContract = HashContract;
      Logos.Logo logo = LogoContract;

      string state = await SendTX("createTXCustomTokenCreationUnsigned", await Wallet.FindAddressIssuing(), FeeCreation, new Dictionary<string, object> { ["name"] = NameNew, ["hashContract"] = hashContract });

      Wallet.Logos.Store(hashContract, logo);

      ClearFieldsCreation();
      IsFormCreationOpen = false;

      return state;
    });
  }

  protected override void TakeContract(string nameFile, string hashContract, Logos.Logo logo)
  {
    HashContract = hashContract;
    NameFileContract = nameFile;
    LogoContract = logo;
  }

  [RelayCommand]
  void RemoveContract()
  {
    HashContract = HashContractEmpty;
    NameFileContract = null;
    LogoContract = null;
  }

  internal static string DescribeContract(string hashContract)
  {
    return hashContract == HashContractEmpty ? "no contract" : hashContract;
  }

  protected override string GetAddressSource()
  {
    return Selected.Address;
  }

  [RelayCommand]
  async Task MintCustomTokens()
  {
    WarningLink = Wallet.CreateWarningLink(Address, WarningLink, "Go");

    if (WarningLink != null)
      return;

    StateLast = await DescribeResult(async () =>
    {
      Logos.Logo logo = Selected.Logo;

      string state = await SendCustomTokens(Selected.IDCustomToken, Address, Amount);

      CoinStruck = new(logo);
      IsFormMintOpen = false;

      return state;
    });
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
    StateLast = await DescribeResult(async () =>
    {
      Dictionary<string, object> parameters = new() { ["iDCustomToken"] = Selected.IDCustomToken, [nameParameter] = value };

      if (!string.IsNullOrWhiteSpace(ReasonDeletion))
        parameters["reason"] = ReasonDeletion;

      string state = await SendTX("createTXCustomTokenDeletionUnsigned", Selected.Address, Fee, parameters);

      ReasonDeletion = null;

      return state;
    });
  }

  async Task<string> WarnDeletion()
  {
    Wallet.Account accountIssuing = Selected;
    string address = Address;

    JsonElement balance = await Node.SendRequest("getBalanceAccount", new Dictionary<string, object> { ["address"] = address });

    if (balance.ValueKind == JsonValueKind.Null)
      return "The balance is unknown while the accounts synchronize.";

    decimal balanceDeletion = balance.GetProperty("customTokens").EnumerateArray()
      .Where(customToken => customToken.GetProperty("iDCustomToken").GetString() == accountIssuing.IDCustomToken)
      .Sum(customToken => customToken.GetProperty("balance").GetDecimal())
      + ReadOffers(balance.GetProperty("offers"), Wallet.Logos)
      .Where(offer => offer.IDCustomToken == accountIssuing.IDCustomToken)
      .Sum(offer => (decimal)offer.Amount);

    if (balanceDeletion == 0)
      return $"The address {address} does not hold the custom token {accountIssuing.Name}.";

    if (accountIssuing == Selected && address == Address)
      BalanceDeletionWarned = balanceDeletion;

    return null;
  }
}
