using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using BTokenSigner;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.Models;

public partial class CustomTokens : ObservableObject
{
  public ObservableCollection<CustomToken> Accepted { get; } = [];

  [ObservableProperty]
  public partial CustomToken Selected { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
  public partial string NameOrID { get; set; }

  [ObservableProperty]
  public partial long Fee { get; set; }

  [ObservableProperty]
  public partial string AddressReceiver { get; set; }

  [ObservableProperty]
  public partial long Amount { get; set; }

  [ObservableProperty]
  public partial long BalanceRevocationWarned { get; set; }

  [ObservableProperty]
  public partial string WarningRent { get; set; }

  [ObservableProperty]
  public partial string StateLast { get; set; }

  internal long ReserveRent { get; private set; }

  Wallet Wallet;

  const int COUNT_SWEEPS_RESERVED = 6;


  public CustomTokens(Wallet wallet)
  {
    Wallet = wallet;
  }

  internal void Update(JsonElement balanceMain)
  {
    List<JsonElement> customTokensJSON = balanceMain.GetProperty("customTokens").EnumerateArray().ToList();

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
    }

    long balance = balanceMain.GetProperty("balance").GetInt64();
    long rentSweepNext = balanceMain.GetProperty("rentSweepNext").GetInt64();

    ReserveRent = Accepted.Count == 0 ? 0 : COUNT_SWEEPS_RESERVED * rentSweepNext;

    if (balance == 0)
      WarningRent = "The main address needs BToken before it can accept a custom token.";
    else if (balance < ReserveRent)
      WarningRent = $"The BToken of the main address runs out soon. Sweeps of the rent it still covers: {(balance - 1) / rentSweepNext}. Once it has run out, the custom tokens are lost.";
    else
      WarningRent = null;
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
    await SendTX("createTXCustomTokenAcceptanceUnsigned", NameOrID, new Dictionary<string, object> { ["isRevocation"] = false });
  }

  [RelayCommand]
  async Task Send()
  {
    await SendTX("createTXCustomTokenUnsigned", Selected.ID, new Dictionary<string, object> { ["address"] = AddressReceiver, ["amount"] = Amount });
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

    await SendTX("createTXCustomTokenAcceptanceUnsigned", Selected.ID, new Dictionary<string, object> { ["isRevocation"] = true });
  }

  async Task SendTX(string method, string nameOrID, Dictionary<string, object> parameters)
  {
    if (Wallet.GetAddressMain() is not string addressMain)
    {
      StateLast = Wallet.MESSAGE_ADDRESSES_CHILD_UNKNOWN;
      return;
    }

    try
    {
      parameters["iDCustomToken"] = await FindID(nameOrID);

      StateLast = $"Sent TX {await Wallet.SendTX(method, addressMain, Fee, parameters, [])}.";
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
    {
      StateLast = exception.Message;
    }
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
