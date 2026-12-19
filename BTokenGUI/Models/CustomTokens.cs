using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using BTokenSigner;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.Models;

public partial class CustomTokens : FormCustomTokens
{
  public ObservableCollection<CustomToken> Accepted { get; } = [];

  [ObservableProperty]
  public partial CustomToken Selected { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
  public partial string NameOrID { get; set; }

  [ObservableProperty]
  public partial string AddressReceiver { get; set; }

  [ObservableProperty]
  public partial long Amount { get; set; }

  [ObservableProperty]
  public partial long BalanceRevocationWarned { get; set; }

  [ObservableProperty]
  public partial string WarningRent { get; set; }


  public CustomTokens(Wallet wallet)
    : base(wallet)
  { }

  internal void Update(JsonElement customTokens, Wallet.Account accountMain)
  {
    List<JsonElement> customTokensJSON = customTokens.EnumerateArray().ToList();

    foreach (CustomToken customToken in Accepted.Where(customToken => !customTokensJSON.Any(c => c.GetProperty("iDCustomToken").GetString() == customToken.ID)).ToList())
      Accepted.Remove(customToken);

    foreach (JsonElement customTokenJSON in customTokensJSON)
    {
      string iD = customTokenJSON.GetProperty("iDCustomToken").GetString();

      if (Accepted.FirstOrDefault(customToken => customToken.ID == iD) is not CustomToken customToken)
      {
        customToken = new CustomToken(iD);
        Accepted.Add(customToken);
      }

      customToken.Name = customTokenJSON.TryGetProperty("name", out JsonElement name) ? name.GetString() : null;
      customToken.Balance = customTokenJSON.GetProperty("balance").GetInt64();
      customToken.IsConfirmed = customTokenJSON.GetProperty("isConfirmed").GetBoolean();
    }

    if (accountMain.Balance == 0)
      WarningRent = "The main address needs BToken before it can accept a custom token.";
    else
      WarningRent = Accepted.Count == 0 ? null : accountMain.CreateWarningRent("the main address", "the custom tokens are");
  }

  partial void OnSelectedChanged(CustomToken value)
  {
    BalanceRevocationWarned = 0;
  }

  bool CanAccept()
  {
    return !string.IsNullOrEmpty(NameOrID);
  }

  [RelayCommand(CanExecute = nameof(CanAccept))]
  async Task Accept()
  {
    StateLast = await SendAcceptance(NameOrID, Fee);
  }

  internal async Task<string> SendAcceptance(string nameOrID, long fee)
  {
    return await SendTXMain("createTXCustomTokenAcceptanceUnsigned", nameOrID, fee, new Dictionary<string, object> { ["isRevocation"] = false });
  }

  [RelayCommand]
  async Task Send()
  {
    StateLast = await SendTXMain("createTXCustomTokenUnsigned", Selected.ID, Fee, new Dictionary<string, object> { ["address"] = AddressReceiver, ["amount"] = Amount });
  }

  [RelayCommand]
  async Task Revoke()
  {
    if (Selected.Balance > BalanceRevocationWarned)
    {
      BalanceRevocationWarned = Selected.Balance;
      return;
    }

    BalanceRevocationWarned = 0;

    StateLast = await SendTXMain("createTXCustomTokenAcceptanceUnsigned", Selected.ID, Fee, new Dictionary<string, object> { ["isRevocation"] = true });
  }

  async Task<string> SendTXMain(string method, string nameOrID, long fee, Dictionary<string, object> parameters)
  {
    if (Wallet.GetAddressMain() is not string addressMain)
      return Wallet.MESSAGE_ADDRESSES_CHILD_UNKNOWN;

    return await DescribeResult(async () =>
    {
      parameters["iDCustomToken"] = await FindID(nameOrID);

      return await SendTX(method, addressMain, fee, parameters);
    });
  }

  static async Task<string> FindID(string nameOrID)
  {
    try
    {
      nameOrID.Base58CheckToBinary();
      return nameOrID;
    }
    catch (FormatException)
    { }

    JsonElement customToken = await Node.SendRequest("getNameCustomToken", new Dictionary<string, object> { ["name"] = nameOrID });

    if (customToken.ValueKind == JsonValueKind.Null)
      throw new InvalidOperationException($"No custom token has the name {nameOrID}, and it is no valid ID either.");

    return customToken.GetProperty("iDCustomToken").GetString();
  }

  public partial class CustomToken : ObservableObject
  {
    public string ID { get; }

    public bool IsConfirmed { get; internal set; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial long Balance { get; set; }


    public CustomToken(string iD)
    {
      ID = iD;
    }
  }
}
