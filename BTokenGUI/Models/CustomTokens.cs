using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using BTokenSigner;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteDB;

namespace BTokenGUI.Models;

public partial class CustomTokens : FormCustomTokens
{
  public ObservableCollection<CustomToken> Accepted { get; } = [];

  public ObservableCollection<Offer> OffersReceived { get; } = [];

  [ObservableProperty]
  public partial List<Deletion> Deletions { get; set; } = [];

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

  [ObservableProperty]
  public partial string StateContractLast { get; set; }

  ILiteCollection<BsonDocument> IssuancesStored;
  ILiteCollection<BsonDocument> DeletionsStored;

  const string NAME_FIELD_NAME = "name";
  const string NAME_FIELD_HASH_CONTRACT = "hashContract";
  const string NAME_FIELD_ADDRESS = "address";
  const string NAME_FIELD_HEIGHT = "height";
  const string NAME_FIELD_AMOUNT = "amount";
  const string NAME_FIELD_REASON = "reason";
  const int COUNT_BLOCKS_DELETION_FINAL = 100;


  public CustomTokens(Wallet wallet, LiteDatabase liteDatabase)
    : base(wallet)
  {
    IssuancesStored = liteDatabase.GetCollection<BsonDocument>("issuances");
    DeletionsStored = liteDatabase.GetCollection<BsonDocument>("deletions");
  }

  internal async Task StoreIssuances(JsonElement customTokens)
  {
    foreach (JsonElement customTokenJSON in customTokens.EnumerateArray())
    {
      string iD = customTokenJSON.GetProperty("iDCustomToken").GetString();

      if (!customTokenJSON.TryGetProperty(NAME_FIELD_NAME, out _) || IssuancesStored.FindById(iD) != null)
        continue;

      JsonElement issuance = await Node.SendRequest("getNameCustomToken", new Dictionary<string, object> { ["iDCustomToken"] = iD }).ConfigureAwait(false);

      if (issuance.ValueKind != JsonValueKind.Null)
        IssuancesStored.Upsert(new BsonDocument
        {
          ["_id"] = iD,
          [NAME_FIELD_NAME] = issuance.GetProperty(NAME_FIELD_NAME).GetString(),
          [NAME_FIELD_HASH_CONTRACT] = issuance.GetProperty(NAME_FIELD_HASH_CONTRACT).GetString(),
          [NAME_FIELD_ADDRESS] = issuance.GetProperty(NAME_FIELD_ADDRESS).GetString()
        });
    }
  }

  internal void Clear()
  {
    Selected = null;
    Accepted.Clear();
    Offers.Clear();
    OffersReceived.Clear();
    Deletions = [];
    WarningRent = null;
    WarningLink = null;
  }

  internal override void ClearFields()
  {
    base.ClearFields();

    NameOrID = null;
    AddressReceiver = null;
    Amount = 0;
  }

  internal void Update(JsonElement balance, Wallet.Account accountMain)
  {
    List<JsonElement> customTokensJSON = balance.GetProperty("customTokens").EnumerateArray().ToList();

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

      customToken.Balance = customTokenJSON.GetProperty("balance").GetInt64();
      customToken.IsConfirmed = customTokenJSON.GetProperty("isConfirmed").GetBoolean();
      customToken.UpdateIssuance(IssuancesStored.FindById(iD), customTokenJSON.TryGetProperty(NAME_FIELD_NAME, out _), Wallet.Logos);
    }

    Locker.PlaceItems(accountMain.Offers.Where(offer => offer.IDCustomToken != accountMain.IDCustomToken), Offers);
    Locker.PlaceItems(ReadOffers(balance.GetProperty("offersReceived"), Wallet.Logos), OffersReceived);

    if (accountMain.Balance == 0)
      WarningRent = "The main address needs BToken before it can accept a custom token.";
    else
      WarningRent = Accepted.Count == 0 && accountMain.Offers.Count == 0 ? null : accountMain.CreateWarningRent("the main address", "the custom tokens are");
  }

  internal void UpdateDeletions(JsonElement deletionsJSON, string addressMain, int heightTip)
  {
    List<BsonDocument> deletions = DeletionsStored.Find(Query.EQ(NAME_FIELD_ADDRESS, addressMain)).ToList();

    foreach (JsonElement deletionJSON in deletionsJSON.EnumerateArray())
    {
      string iD = deletionJSON.GetProperty("iDCustomToken").GetString();
      int height = deletionJSON.GetProperty(NAME_FIELD_HEIGHT).GetInt32();

      if (deletions.Any(d => d["iDCustomToken"].AsString == iD && d[NAME_FIELD_HEIGHT].AsInt32 == height))
        continue;

      BsonDocument deletion = new()
      {
        [NAME_FIELD_ADDRESS] = addressMain,
        ["iDCustomToken"] = iD,
        [NAME_FIELD_HEIGHT] = height,
        [NAME_FIELD_AMOUNT] = deletionJSON.GetProperty(NAME_FIELD_AMOUNT).GetInt64(),
        [NAME_FIELD_REASON] = deletionJSON.GetProperty(NAME_FIELD_REASON).GetString(),
        [NAME_FIELD_NAME] = deletionJSON.TryGetProperty(NAME_FIELD_NAME, out JsonElement name) ? name.GetString() : IssuancesStored.FindById(iD)?[NAME_FIELD_NAME].AsString ?? iD
      };

      deletions.Add(deletion);

      if (heightTip - height >= COUNT_BLOCKS_DELETION_FINAL)
        DeletionsStored.Insert(deletion);
    }

    List<Deletion> deletionsNewestFirst = deletions
      .OrderByDescending(d => d[NAME_FIELD_HEIGHT].AsInt32)
      .Select(d => new Deletion(d[NAME_FIELD_AMOUNT].AsInt64, d[NAME_FIELD_NAME].AsString, d[NAME_FIELD_REASON].AsString))
      .ToList();

    if (!deletionsNewestFirst.SequenceEqual(Deletions))
      Deletions = deletionsNewestFirst;
  }

  partial void OnSelectedChanged(CustomToken value)
  {
    BalanceRevocationWarned = 0;
    StateContractLast = null;
    WarningLink = null;
  }

  partial void OnAddressReceiverChanged(string value)
  {
    WarningLink = null;
  }

  protected override void TakeContract(string nameFile, string hashContract, Logos.Logo logo)
  {
    if (Selected == null)
      return;

    bool isContract = hashContract == Selected.Contract;

    if (isContract)
      Wallet.Logos.Store(hashContract, logo);

    StateContractLast = $"The file {nameFile} is {(isContract ? "" : "not ")}the contract of the custom token {Selected.Name ?? Selected.ID}.";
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

  internal async Task<string> SendAcceptance(string nameOrID, long? fee)
  {
    return await SendTXMain("createTXCustomTokenAcceptanceUnsigned", nameOrID, fee, new Dictionary<string, object> { ["isRevocation"] = false });
  }

  [RelayCommand]
  async Task AcceptOffer(Offer offer)
  {
    StateLast = await SendTXMain("createTXCustomTokenAcceptanceUnsigned", offer.IDCustomToken, Fee, new Dictionary<string, object> { ["isRevocation"] = false, ["address"] = offer.Address, ["amount"] = offer.Amount });
  }

  protected override string GetAddressSource()
  {
    return Wallet.GetAddressMain();
  }

  [RelayCommand]
  async Task Send()
  {
    WarningLink = Wallet.CreateWarningLink(AddressReceiver, WarningLink, "Send");

    if (WarningLink != null)
      return;

    StateLast = await DescribeResult(() => SendCustomTokens(Selected.ID, AddressReceiver, Amount));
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

  async Task<string> SendTXMain(string method, string nameOrID, long? fee, Dictionary<string, object> parameters)
  {
    return await DescribeResult(async () =>
    {
      parameters["iDCustomToken"] = await FindID(nameOrID);

      return await SendTX(method, Wallet.GetAddressMain(), fee, parameters);
    });
  }

  static async Task<string> FindID(string nameOrID)
  {
    try
    {
      Crypto.DecodeIDCustomToken(nameOrID);
      return nameOrID;
    }
    catch (FormatException)
    { }

    JsonElement customToken = await Node.SendRequest("getNameCustomToken", new Dictionary<string, object> { ["name"] = nameOrID });

    if (customToken.ValueKind == JsonValueKind.Null)
      throw new InvalidOperationException($"No custom token has the name {nameOrID}, and it is no valid ID either.");

    return customToken.GetProperty("iDCustomToken").GetString();
  }

  public record Deletion(long Amount, string Name, string Reason);

  public partial class CustomToken : ObservableObject
  {
    public string ID { get; }

    public bool IsConfirmed { get; internal set; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial long Balance { get; set; }

    [ObservableProperty]
    public partial string Contract { get; set; }

    [ObservableProperty]
    public partial bool IsContractCheckable { get; set; }

    [ObservableProperty]
    public partial Logos.Logo Logo { get; set; }

    [ObservableProperty]
    public partial string AddressIssuing { get; set; }


    public CustomToken(string iD)
    {
      ID = iD;
    }

    internal void UpdateIssuance(BsonDocument issuance, bool isIssued, Logos logos)
    {
      if (issuance == null)
      {
        Contract = "unknown, because no account issues this custom token at present";
        return;
      }

      string name = issuance[NAME_FIELD_NAME].AsString;
      string hashContract = issuance[NAME_FIELD_HASH_CONTRACT].AsString;

      Name = isIssued ? name : $"{name}, issuer expired";
      Contract = Mint.DescribeContract(hashContract);
      IsContractCheckable = Contract == hashContract;
      Logo = logos.Get(hashContract);
      AddressIssuing = issuance[NAME_FIELD_ADDRESS].AsString;
    }
  }
}
