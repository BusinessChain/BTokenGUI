using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Threading;
using BTokenSigner;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteDB;

namespace BTokenGUI.Models;

public partial class Wallet : ObservableObject
{
  public ObservableCollection<WalletKeys> Wallets { get; } = [];

  internal WalletKeys Active { get; private set; }

  public ObservableCollection<Account> Accounts { get; } = [];

  public CustomTokens CustomTokens { get; }

  internal Logos Logos { get; }

  public Mint Mint { get; set; }

  internal Locker Locker { get; set; }

  [ObservableProperty]
  public partial WalletKeys Selected { get; set; }

  [ObservableProperty]
  public partial string ReasonForNotLoading { get; set; }

  [ObservableProperty]
  public partial long? Balance { get; set; }

  [ObservableProperty]
  public partial long? ValueIncomingPending { get; set; }

  [ObservableProperty]
  public partial long? RentCharged { get; set; }

  [ObservableProperty]
  public partial string AddressPayee { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(SendPaymentCommand))]
  public partial long? ValuePayment { get; set; } = 0;

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(SendPaymentCommand))]
  public partial long? FeePayment { get; set; } = 0;

  [ObservableProperty]
  public partial Func<string> StatePaymentLast { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(ReceiveCommand))]
  public partial long? ValueRequested { get; set; } = 0;

  [ObservableProperty]
  public partial bool IsFormWalletOpen { get; set; }

  [ObservableProperty]
  public partial bool IsPaymentWaiting { get; set; }

  [ObservableProperty]
  public partial string WarningClosing { get; set; }

  [ObservableProperty]
  public partial string WarningLink { get; set; }

  static LiteDatabase LiteDatabase;
  static ILiteCollection<BsonDocument> StateStored;
  ILiteCollection<BsonDocument> WalletsStored;
  ILiteCollection<BsonDocument> ImagesStored;
  ILiteCollection<BsonDocument> TXsStored;
  string HashTipLast;
  Mining Mining;
  TankBToken Tank;

  internal const string REASON_WALLET_MISSING = "Create a wallet first.";
  public const string REASON_NODE_SILENT = "The node does not answer.";
  const string ID_WALLET_ACTIVE = "walletActive";
  internal const string ID_WALLET_MINING = "walletMining";
  internal const string ID_WALLET_CONNECTIONS = "walletConnections";
  const string NAME_FIELD_VALUE = "value";
  const string PREFIX_REQUEST_PAYMENT = "btoken:";
  const string PARAMETER_AMOUNT = "?amount=";
  public static Func<Task<string>> ScanCode { get; set; }
  public static Action RestartNode { get; set; }
  public static Func<bool> IsNodeEndingWithGUI { get; set; }
  public static readonly string DirectoryWallet = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "BToken Wallets");


  public Wallet(Mining mining)
  {
    Mining = mining;
    Mining.Wallet = this;
    Tank = mining.TankBToken;

    if (LiteDatabase == null)
    {
      Directory.CreateDirectory(DirectoryWallet);

      LiteDatabase = new(Path.Combine(DirectoryWallet, "wallets.db"));
      AppDomain.CurrentDomain.ProcessExit += (s, e) => { LiteDatabase.Dispose(); };

      StateStored = LiteDatabase.GetCollection<BsonDocument>("state");
    }

    WalletsStored = LiteDatabase.GetCollection<BsonDocument>("wallets", BsonAutoId.Int32);
    ImagesStored = LiteDatabase.GetCollection<BsonDocument>("images");
    TXsStored = LiteDatabase.GetCollection<BsonDocument>("transactions");
    CustomTokens = new(this, LiteDatabase);
    Logos = new(LiteDatabase);

    foreach (BsonDocument payment in TXsStored.Find(Query.GTE("nonce", 0)))
      Tank.HashesPayment.Add(payment["_id"].AsString);
  }

  [RelayCommand]
  void OpenFormWallet()
  {
    IsFormWalletOpen = true;
  }

  [RelayCommand]
  void CloseFormWallet()
  {
    IsFormWalletOpen = false;
  }

  internal void OpenFormClosing()
  {
    WarningClosing = IsNodeEndingWithGUI?.Invoke() == true
      ? "A bitcoin payment still waits for a Bitcoin block. If you close BTokenGUI now, you can lose the bitcoin."
      : "A bitcoin payment still waits for a Bitcoin block. The node goes on working after you close BTokenGUI, but keep the device on until then. Otherwise you can lose the bitcoin.";
  }

  [RelayCommand]
  void CloseFormClosing()
  {
    WarningClosing = null;
  }

  partial void OnIsPaymentWaitingChanged(bool value)
  {
    WarningClosing = null;
  }

  partial void OnSelectedChanged(WalletKeys value)
  {
    if (value == null)
    {
      Dispatcher.UIThread.Post(() => Selected = Active);
      return;
    }

    if (value == Active)
      return;

    Active = value;
    Mining.AnchorerBitcoin.Address = value.Addresses[0];
    StoreWallet(ID_WALLET_ACTIVE, value);
    Mining.ShowWallet();

    value.ShowAddresses();
    Accounts.Clear();
    Mint.Update();
    CustomTokens.Clear();
    WarningLink = Mint.WarningLink = Mining.WarningLink = null;
    ShowBalanceUnknown();
    ClearFields();
    UnitBToken.Chosen.IsBsat = value.IsBsat();
  }

  void ClearFields()
  {
    AddressPayee = null;
    ValuePayment = FeePayment = ValueRequested = 0;
    StatePaymentLast = null;
    CustomTokens.ClearFields();
    Mint.ClearFields();
    Locker.ClearFields();
    Mining.ClearFieldsWithdrawal();
  }

  internal WalletKeys FindWallet(string iDState)
  {
    return Wallets.FirstOrDefault(wallet => wallet.GetID() == StateStored.FindById(iDState)?[NAME_FIELD_VALUE].AsInt32);
  }

  internal void StoreWallet(string iDState, WalletKeys wallet)
  {
    StateStored.Upsert(new BsonDocument { ["_id"] = iDState, [NAME_FIELD_VALUE] = wallet.GetID() });
  }

  internal void ForgetWallet(string iDState)
  {
    StateStored.Delete(iDState);
  }

  internal bool OwnsAddress(string address)
  {
    return Wallets.Any(wallet => wallet.OwnsAddress(address));
  }

  internal string CreateWarningLink(string address, string warningShown, string button)
  {
    if (Wallets.FirstOrDefault(wallet => wallet != Active && wallet.OwnsAddress(address ?? "")) is not WalletKeys walletReceiving)
      return null;

    string warning = $"This address belongs to your wallet {walletReceiving.Name}. Everybody can see this transfer, which suggests that both wallets belong to the same person. Press {button} again to confirm.";

    return warning == warningShown ? null : warning;
  }

  internal bool IsPurchase(JsonElement atomicSwapJSON)
  {
    return atomicSwapJSON.TryGetProperty("addressReceive", out JsonElement addressReceive) && OwnsAddress(addressReceive.GetString());
  }

  long SumPurchasesPaid(JsonElement atomicSwapsJSON)
  {
    return atomicSwapsJSON.ValueKind != JsonValueKind.Array ? 0 : atomicSwapsJSON.EnumerateArray()
      .Where(atomicSwapJSON => atomicSwapJSON.GetProperty("isPaid").GetBoolean() && !atomicSwapJSON.GetProperty("isReleased").GetBoolean() && !atomicSwapJSON.TryGetProperty("iDCustomToken", out _) && atomicSwapJSON.TryGetProperty("addressReceive", out JsonElement addressReceive) && Active.OwnsAddress(addressReceive.GetString()))
      .Sum(atomicSwapJSON => atomicSwapJSON.GetProperty("value").GetInt64());
  }

  internal string GetAddressMain()
  {
    return Active.Addresses[0];
  }

  internal async Task<string> FindAddressIssuing()
  {
    WalletKeys wallet = Active ?? throw new InvalidOperationException(REASON_WALLET_MISSING);

    for (int i = 0; ; i++)
    {
      if (i == wallet.Addresses.Count)
        throw new InvalidOperationException("The wallet has no child address left that can create a custom token.");

      string address = wallet.Addresses[i];
      wallet.UseAddress(address);

      JsonElement balance = await GetBalanceAccount(address);

      if (balance.ValueKind == JsonValueKind.Null)
        throw new InvalidOperationException("The accounts synchronize. Create the custom token once they are synchronized.");

      if (balance.GetProperty("issuances").GetArrayLength() > 0 || !balance.GetProperty("canReceive").GetBoolean())
        continue;

      return balance.GetProperty("balance").GetInt64() > 0
        ? address
        : throw new InvalidOperationException($"A custom token can only be created from an account that holds BToken. Transfer BToken to the address {address} first, then press Create again.");
    }
  }

  bool CanReceive()
  {
    return ValueRequested != null;
  }

  [RelayCommand(CanExecute = nameof(CanReceive))]
  void Receive()
  {
    WalletKeys.AddressUsed address = Active.AddressSelected;

    if (address.IsFull)
    {
      address.StateReceiveLast = "This address cannot receive btokens at the moment. Choose another one.";
      return;
    }

    address.StateReceiveLast = null;
    address.PaymentRequest = ValueRequested > 0 ? $"{PREFIX_REQUEST_PAYMENT}{address.Address}{PARAMETER_AMOUNT}{ValueRequested}" : $"{PREFIX_REQUEST_PAYMENT}{address.Address}";
  }

  void ShowBalanceUnknown()
  {
    Tank.Funds = null;
    Tank.Level = null;
    ReasonForNotLoading = null;
    Balance = ValueIncomingPending = RentCharged = null;
    Active.AddressesUsed.ForEach(address => address.ForgetBalance());
  }

  internal void ShowReasonForNotLoading(Exception exception)
  {
    Dispatcher.UIThread.Post(() => ReasonForNotLoading = exception is HttpRequestException or TaskCanceledException
      ? REASON_NODE_SILENT
      : $"The wallet cannot be loaded: {exception.Message}");
  }

  partial void OnAddressPayeeChanged(string value)
  {
    WarningLink = null;

    if (value == null || !value.StartsWith(PREFIX_REQUEST_PAYMENT))
      return;

    string request = value[PREFIX_REQUEST_PAYMENT.Length..];
    int indexAmount = request.IndexOf(PARAMETER_AMOUNT);

    if (indexAmount < 0)
    {
      AddressPayee = request;
      return;
    }

    if (!long.TryParse(request[(indexAmount + PARAMETER_AMOUNT.Length)..], out long amount))
      return;

    ValuePayment = amount;
    AddressPayee = request[..indexAmount];
  }

  [RelayCommand]
  async Task Scan()
  {
    if (await ScanCode() is string text)
      AddressPayee = text;
  }

  bool CanSendPayment()
  {
    return ValuePayment != null && FeePayment != null;
  }

  [RelayCommand(CanExecute = nameof(CanSendPayment))]
  async Task SendPayment()
  {
    long valuePayment = ValuePayment.Value;
    long feePayment = FeePayment.Value;
    List<Account> accountsPaying = [];
    long valueCovered = 0;

    foreach (Account account in Accounts.Where(account => account.GetBalanceSpendable() > 0).OrderByDescending(account => account.GetBalanceSpendable()))
    {
      if (valueCovered >= valuePayment + feePayment)
        break;

      accountsPaying.Add(account);
      valueCovered += account.GetBalanceSpendable();
    }

    if (valueCovered < valuePayment + feePayment)
    {
      long reserveRent = Accounts.Sum(account => account.ReserveRent);
      StatePaymentLast = () => $"The balances of all accounts{(reserveRent > 0 ? $" without the reserve of {UnitBToken.Chosen.Format(reserveRent)} for the rent of names and custom tokens" : "")}, {UnitBToken.Chosen.Format(valueCovered)}, do not cover the payment of {UnitBToken.Chosen.Format(valuePayment)} plus the fee of {UnitBToken.Chosen.Format(feePayment)}.";
      return;
    }

    WarningLink = CreateWarningLink(AddressPayee, WarningLink, "Send");

    if (WarningLink != null)
      return;

    long valueOpen = valuePayment;
    List<string> hashesSent = [];

    try
    {
      for (int i = 0; i < accountsPaying.Count && valueOpen > 0; i++)
      {
        long fee = feePayment / accountsPaying.Count + (i == 0 ? feePayment % accountsPaying.Count : 0);
        long value = Math.Min(valueOpen, accountsPaying[i].GetBalanceSpendable() - fee);

        hashesSent.Add(await SendTX("createTXBTokenUnsigned", accountsPaying[i].Address, fee, new Dictionary<string, object>
        {
          ["outputs"] = new[] { new Dictionary<string, object> { ["address"] = AddressPayee, ["value"] = value } }
        }, [new BsonDocument { ["address"] = AddressPayee, ["value"] = value }]));
        valueOpen -= value;
      }

      StatePaymentLast = () => $"Sent payment {string.Join(", ", hashesSent)}.";
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
    {
      StatePaymentLast = () => hashesSent.Count == 0
        ? exception.Message
        : $"Sent {string.Join(", ", hashesSent)}, then failed: {exception.Message}";
    }
  }

  internal async Task<string> SellAtomicSwap(string addressSource, string iDCustomToken, long value, long amountBitcoin, long fee)
  {
    Dictionary<string, object> parameters = new()
    {
      ["value"] = value,
      ["amountBitcoin"] = amountBitcoin
    };

    if (iDCustomToken != null)
      parameters["iDCustomToken"] = iDCustomToken;

    return await SendTX("createTXAtomicSwapUnsigned", addressSource, fee, parameters, []);
  }

  internal async Task<string> SendTX(string method, string addressSource, long fee, Dictionary<string, object> parameters, BsonArray outputs)
  {
    if (!Active.OwnsAddress(addressSource))
      throw new InvalidOperationException($"The wallet does not hold the key of the address {addressSource}.");

    if (!await AskPassword())
      throw new InvalidOperationException("Nothing was sent, because the password is missing.");

    string keyPrivate = Active.DeriveKeyPrivate(addressSource);

    parameters["keyPublic"] = Convert.ToHexString(Crypto.GetKeyPublic(keyPrivate));
    parameters["fee"] = fee;

    JsonElement tXUnsigned = await Node.SendRequest(method, parameters);

    string hash = tXUnsigned.GetProperty("hash").GetString();
    string signature = Convert.ToHexString(Crypto.GetSignature(keyPrivate, Convert.FromHexString(tXUnsigned.GetProperty("dataToBeSigned").GetString())));

    Tank.HashesPayment.Add(hash);

    await SubmitPayment(tXUnsigned.GetProperty("tXUnsigned").GetString(), signature);

    TXsStored.Insert(new BsonDocument
    {
      ["_id"] = hash,
      ["addressSource"] = addressSource,
      ["fee"] = fee,
      ["outputs"] = outputs,
      ["tXUnsigned"] = tXUnsigned.GetProperty("tXUnsigned").GetString(),
      ["signature"] = signature,
      ["nonce"] = tXUnsigned.GetProperty("nonce").GetInt32(),
      ["heightAccountCreated"] = tXUnsigned.GetProperty("heightAccountCreated").GetInt32()
    });

    return hash;
  }

  internal async Task TrackAddresses()
  {
    foreach (WalletKeys wallet in await Dispatcher.UIThread.InvokeAsync(() => Wallets.Where(wallet => !wallet.IsTracked).ToList()))
    {
      await Node.SendRequest("trackAddresses", new Dictionary<string, object> { ["addresses"] = wallet.Addresses, ["isResync"] = false }).ConfigureAwait(false);

      wallet.IsTracked = true;
    }
  }

  internal async Task ResumePayments(JsonElement paymentsWithoutKey)
  {
    List<string> keysPrivate = await Dispatcher.UIThread.InvokeAsync(() =>
    {
      List<string> addressesPaying = paymentsWithoutKey.EnumerateArray()
        .Select(payment => payment.GetProperty("addresses").EnumerateArray().Select(address => address.GetString()).ToList())
        .Where(addresses => addresses.All(OwnsAddress))
        .SelectMany(addresses => addresses)
        .ToList();

      if (IsLocked())
      {
        if (addressesPaying.Count > 0)
          AskPasswordForPayment("A bitcoin payment still waits for a Bitcoin block. Enter the password, so that the node can raise its fee or cancel it.");

        return [];
      }

      return addressesPaying.Select(address => Wallets.First(wallet => wallet.OwnsAddress(address)).DeriveKeyPrivate(address)).ToList();
    });

    if (keysPrivate.Count > 0)
      await Node.SendRequest("resumePayments", new Dictionary<string, object> { ["keysPrivate"] = keysPrivate }).ConfigureAwait(false);
  }

  internal static Dictionary<string, object> CreateParametersPaying(long budget, WalletKeys wallet)
  {
    return new()
    {
      ["budget"] = budget,
      ["address"] = wallet.Addresses[0],
      ["keysPrivate"] = wallet.DeriveKeysPrivate([wallet.Addresses[0]])
    };
  }

  internal async Task ResumePaying(JsonElement outbound)
  {
    long budget = outbound.GetProperty("budget").GetInt64();

    if (outbound.GetProperty("isPaying").GetBoolean() || budget == 0)
      return;

    Dictionary<string, object> parameters = await Dispatcher.UIThread.InvokeAsync(() =>
    {
      if (FindWallet(ID_WALLET_CONNECTIONS) is not WalletKeys wallet)
        return null;

      if (!IsLocked())
        return CreateParametersPaying(budget, wallet);

      if (outbound.GetProperty("prices").EnumerateObject().Any(price => price.Value.GetInt64() > 0))
        AskPasswordForPayment("Your node pays for its connections. Enter the password, so that it can go on.");

      return null;
    });

    if (parameters != null)
      await Node.SendRequest("startPaying", parameters).ConfigureAwait(false);
  }

  internal List<string> DeriveKeysSpending()
  {
    return Active.DeriveKeysPrivate(Mining.AnchorerBitcoin.AddressesSpendable);
  }

  internal void UseAddressesRevenue(JsonElement accountsRevenue)
  {
    if (accountsRevenue.ValueKind != JsonValueKind.Array)
      return;

    foreach (JsonElement account in accountsRevenue.EnumerateArray())
      Active.UseAddress(account.GetProperty("address").GetString());
  }

  internal async Task FindAddressesUsed()
  {
    foreach (WalletKeys wallet in await Dispatcher.UIThread.InvokeAsync(() => Wallets.Where(wallet => wallet.IsSearchPending()).ToList()))
    {
      string addressUsedLast = null;

      foreach (string address in wallet.Addresses)
      {
        JsonElement balance = await GetBalanceAccount(address).ConfigureAwait(false);

        if (balance.ValueKind == JsonValueKind.Null)
          return;

        if (balance.GetProperty("balance").GetInt64() > 0)
          addressUsedLast = address;
      }

      wallet.EndSearch(addressUsedLast);
    }
  }

  async Task<JsonElement> GetBalanceAccount(string address)
  {
    JsonElement balance = await Node.SendRequest("getBalanceAccount", new Dictionary<string, object> { ["address"] = address }).ConfigureAwait(false);

    if (ReasonForNotLoading != null)
      Dispatcher.UIThread.Post(() => ReasonForNotLoading = null);

    return balance;
  }

  internal async Task UpdateBalance(JsonElement atomicSwapsJSON, int heightTip)
  {
    WalletKeys wallet = Active;
    List<(string Address, JsonElement Balance)> balancesAccount = [];
    bool isReceiving = false;

    for (int i = 0; i < wallet.IndexDerivationNext; i++)
    {
      string address = wallet.Addresses[i];
      JsonElement balance = await GetBalanceAccount(address).ConfigureAwait(false);

      if (balance.ValueKind == JsonValueKind.Null)
      {
        balancesAccount = null;
        break;
      }

      balancesAccount.Add((address, balance));

      if (i == 0)
        await CustomTokens.StoreIssuances(balance.GetProperty("customTokens")).ConfigureAwait(false);

      isReceiving |= balance.GetProperty("canReceive").GetBoolean();

      if (!isReceiving && i == wallet.IndexDerivationNext - 1 && wallet.IndexDerivationNext < wallet.Addresses.Count)
        wallet.UseAddress(wallet.Addresses[wallet.IndexDerivationNext]);
    }

    Dispatcher.UIThread.Post(() =>
    {
      if (Active != wallet)
        return;

      wallet.ShowAddresses();

      if (balancesAccount == null || Wallets.Any(walletKnown => walletKnown.IsSearchPending()))
      {
        ShowBalanceUnknown();
        return;
      }

      foreach (Account account in Accounts.Where(account => !balancesAccount.Any(b => b.Address == account.Address)).ToList())
        Accounts.Remove(account);

      foreach ((string address, JsonElement balance) in balancesAccount)
      {
        WalletKeys.AddressUsed addressUsed = wallet.AddressesUsed.First(addressUsed => addressUsed.Address == address);
        addressUsed.Update(balance);

        if (Accounts.FirstOrDefault(account => account.Address == address) is not Account account)
        {
          account = new Account(addressUsed);
          Accounts.Add(account);
        }

        account.Update(balance, Logos);

        if (address == GetAddressMain())
        {
          CustomTokens.Update(balance, account);
          CustomTokens.UpdateDeletions(balance.GetProperty("deletions"), address, heightTip);
        }
      }

      Mint.Update();

      long funds = balancesAccount.Sum(b => b.Balance.GetProperty("balance").GetInt64());
      Tank.Funds = funds;
      Tank.Level = (double)funds / (funds + 10 * Tank.BlockReward);

      Balance = funds;
      ValueIncomingPending = balancesAccount.Sum(b => b.Balance.GetProperty("valueIncomingPending").GetInt64()) + SumPurchasesPaid(atomicSwapsJSON);
      RentCharged = balancesAccount.Sum(b => b.Balance.GetProperty("rentCharged").GetInt64());
    });
  }

  internal async Task ProcessTip(string hashTip)
  {
    if (hashTip == HashTipLast)
      return;

    foreach (string addressSource in TXsStored.Find(Query.GTE("nonce", 0)).Select(payment => payment["addressSource"].AsString).Distinct().ToList())
    {
      JsonElement account = await Node.SendRequest("getAccount", new Dictionary<string, object> { ["address"] = addressSource }).ConfigureAwait(false);

      if (account.ValueKind != JsonValueKind.Null)
        foreach (BsonDocument payment in TXsStored.Find(Query.And(
          Query.EQ("addressSource", addressSource),
          Query.EQ("heightAccountCreated", account.GetProperty("heightAccountCreated").GetInt32()),
          Query.GTE("nonce", account.GetProperty("nonce").GetInt32()))).ToList())
          try
          {
            await SubmitPayment(payment["tXUnsigned"].AsString, payment["signature"].AsString).ConfigureAwait(false);
          }
          catch (InvalidOperationException)
          { }
    }

    HashTipLast = hashTip;
  }

  static async Task SubmitPayment(string tXUnsigned, string signature)
  {
    await Node.SendRequest("submitTXBTokenSigned", new Dictionary<string, object>
    {
      ["tXUnsigned"] = tXUnsigned,
      ["signature"] = signature
    });
  }
}
