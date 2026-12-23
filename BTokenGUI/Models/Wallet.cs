using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using BTokenSigner;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteDB;
using JsonSerializer = System.Text.Json.JsonSerializer;

namespace BTokenGUI.Models;

public partial class Wallet : ObservableObject
{
  public ObservableCollection<Account> Accounts { get; } = [];

  public CustomTokens CustomTokens { get; }

  internal Logos Logos { get; }

  public Mint Mint { get; set; }

  public ObservableCollection<string> NamesWallet { get; } = [];

  [ObservableProperty]
  public partial string NameSelected { get; set; }

  [ObservableProperty]
  public partial bool IsSwitching { get; set; }

  [ObservableProperty]
  public partial string StateSwitchLast { get; set; }

  [ObservableProperty]
  public partial string ReasonForNotLoading { get; set; }

  [ObservableProperty]
  public partial string Balance { get; set; }

  [ObservableProperty]
  public partial string ValueIncomingPending { get; set; }

  [ObservableProperty]
  public partial string RentCharged { get; set; }

  [ObservableProperty]
  public partial string RentSweepNext { get; set; }

  [ObservableProperty]
  public partial string AddressPayee { get; set; }

  [ObservableProperty]
  public partial long ValuePayment { get; set; }

  [ObservableProperty]
  public partial long FeePayment { get; set; }

  [ObservableProperty]
  public partial string StatePaymentLast { get; set; }

  [ObservableProperty]
  public partial string StateBackupLast { get; set; }

  [ObservableProperty]
  public partial string AddressReceive { get; set; }

  [ObservableProperty]
  public partial long ValueRequested { get; set; }

  [ObservableProperty]
  public partial string PaymentRequest { get; set; }

  [ObservableProperty]
  public partial string StateReceiveLast { get; set; }

  [ObservableProperty]
  public partial bool IsFormWalletOpen { get; set; }

  string NameActive;
  string KeyPrivate;
  byte[] ChainCode;
  byte[] KeyPublic;
  List<string> AddressesChild;
  Dictionary<string, string> KeysPrivateChild;
  uint IndexDerivationNext;
  uint CountSegments;
  readonly Lock LockActive = new();
  ILiteCollection<BsonDocument> TXsStored;
  ILiteCollection<BsonDocument> StateStored;
  string HashTipLast;
  TankBToken Tank;

  const string EXTENSION_FILE_WALLET = ".json";
  const string NAME_WALLET_NEW = "Wallet";
  const string ID_WALLET_ACTIVE = "walletActive";
  const string ID_INDEX_DERIVATION_NEXT = "indexDerivationNext";
  const string ID_RESTORE_PENDING = "restorePending";
  const string NAME_FIELD_VALUE = "value";
  const string PREFIX_REQUEST_PAYMENT = "btoken:";
  const string PARAMETER_AMOUNT = "?amount=";
  public static Func<Task<string>> ScanCode { get; set; }
  public static readonly string DirectoryWallet = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "BToken Wallets");


  public Wallet(TankBToken tank)
  {
    Tank = tank;

    Directory.CreateDirectory(DirectoryWallet);

    LiteDatabase liteDatabase = new(Path.Combine(DirectoryWallet, "wallet.db"));
    AppDomain.CurrentDomain.ProcessExit += (s, e) => { liteDatabase.Dispose(); };

    TXsStored = liteDatabase.GetCollection<BsonDocument>("transactions");
    StateStored = liteDatabase.GetCollection<BsonDocument>("state");
    CustomTokens = new(this, liteDatabase);
    Logos = new(liteDatabase);

    string nameRecorded = StateStored.FindById(ID_WALLET_ACTIVE)?[NAME_FIELD_VALUE].AsString;
    string damageRecorded = nameRecorded == null ? null : FindDamage(nameRecorded);

    if (nameRecorded != null && damageRecorded == null)
    {
      LoadWallet(nameRecorded);
      DeriveAddressesChild((uint)StateStored.FindById(ID_INDEX_DERIVATION_NEXT)[NAME_FIELD_VALUE].AsInt32);
    }
    else
    {
      ActivateWallet(GetNamesWallet().FirstOrDefault(name => FindDamage(name) == null) ?? CreateWallet());

      if (damageRecorded != null)
        StateSwitchLast = $"{damageRecorded} The wallet {NameActive} is open instead.";
    }

    foreach (BsonDocument payment in TXsStored.Find(Query.GTE("nonce", 0)))
      Tank.HashesPayment.Add(payment["_id"].AsString);
  }

  [RelayCommand]
  void OpenFormWallet()
  {
    ShowNamesWallet();
    IsFormWalletOpen = true;
  }

  [RelayCommand]
  void CloseFormWallet()
  {
    IsFormWalletOpen = false;
  }

  internal bool OwnsAddress(string address)
  {
    return KeysPrivateChild.ContainsKey(address);
  }

  internal bool IsPurchase(JsonElement atomicSwapJSON)
  {
    return atomicSwapJSON.TryGetProperty("addressReceive", out JsonElement addressReceive) && OwnsAddress(addressReceive.GetString());
  }

  long SumPurchasesPaid(JsonElement atomicSwapsJSON)
  {
    return atomicSwapsJSON.ValueKind != JsonValueKind.Array ? 0 : atomicSwapsJSON.EnumerateArray()
      .Where(atomicSwapJSON => atomicSwapJSON.GetProperty("isPaid").GetBoolean() && !atomicSwapJSON.GetProperty("isReleased").GetBoolean() && !atomicSwapJSON.TryGetProperty("iDCustomToken", out _) && IsPurchase(atomicSwapJSON))
      .Sum(atomicSwapJSON => atomicSwapJSON.GetProperty("value").GetInt64());
  }

  void DeriveAddressesChild(uint count)
  {
    for (; IndexDerivationNext < count; IndexDerivationNext++)
      if (Crypto.DeriveKeyPrivateChild(ChainCode, KeyPrivate, IndexDerivationNext) is string keyPrivateChild)
      {
        string address = ComputeAddress(keyPrivateChild);

        KeysPrivateChild[address] = keyPrivateChild;
        AddressesChild.Add(address);
      }

    StateStored.Upsert(new BsonDocument { ["_id"] = ID_INDEX_DERIVATION_NEXT, [NAME_FIELD_VALUE] = (int)IndexDerivationNext });
  }

  static string ComputeAddress(string keyPrivate)
  {
    return Crypto.ComputeHash160(Crypto.GetKeyPublic(keyPrivate)).BinaryToBase58Check();
  }

  internal string GetAddressMain()
  {
    return AddressesChild[0];
  }

  internal async Task<string> FindAddressIssuing()
  {
    for (int i = 0; ; i++)
    {
      while (i == AddressesChild.Count)
        if (IndexDerivationNext < CountSegments)
          DeriveAddressesChild(IndexDerivationNext + 1);
        else
          throw new InvalidOperationException("The wallet has no child address left that can create a custom token.");

      JsonElement balance = await GetBalanceAccount(AddressesChild[i]);

      if (balance.ValueKind == JsonValueKind.Null)
        throw new InvalidOperationException("The accounts synchronize. Create the custom token once they are synchronized.");

      if (balance.GetProperty("name").GetString() != null || !balance.GetProperty("canReceive").GetBoolean())
        continue;

      return balance.GetProperty("balance").GetInt64() > 0
        ? AddressesChild[i]
        : throw new InvalidOperationException($"A custom token can only be created from an account that holds BToken. Transfer BToken to the address {AddressesChild[i]} first, then press Create again.");
    }
  }

  [RelayCommand]
  void Receive()
  {
    if (AddressReceive == null)
    {
      StateReceiveLast = "The address to receive is unknown while the accounts synchronize.";
      return;
    }

    StateReceiveLast = null;
    PaymentRequest = ValueRequested > 0 ? $"{PREFIX_REQUEST_PAYMENT}{AddressReceive}{PARAMETER_AMOUNT}{ValueRequested}" : $"{PREFIX_REQUEST_PAYMENT}{AddressReceive}";
  }

  partial void OnAddressReceiveChanged(string value)
  {
    if (value != null && PaymentRequest != null)
      Receive();
  }

  static string GetPathWallet(string nameWallet)
  {
    return Path.Combine(DirectoryWallet, nameWallet + EXTENSION_FILE_WALLET);
  }

  static List<string> GetNamesWallet()
  {
    return Directory.GetFiles(DirectoryWallet, "*" + EXTENSION_FILE_WALLET).Select(Path.GetFileNameWithoutExtension).Order().ToList();
  }

  internal string GetNameFileActive()
  {
    return NameActive + EXTENSION_FILE_WALLET;
  }

  static string SerializeWallet(string keyPrivate, byte[] chainCode, object keysMiner)
  {
    return JsonSerializer.Serialize(new Dictionary<string, object>
    {
      ["wallet"] = keyPrivate,
      ["chainCode"] = Convert.ToHexString(chainCode),
      ["minerBitcoin"] = keysMiner
    }, new JsonSerializerOptions { WriteIndented = true });
  }

  static (string KeyPrivate, byte[] ChainCode, byte[] KeyPublic) ParseKeys(string wallet)
  {
    using JsonDocument document = JsonDocument.Parse(wallet);

    string keyPrivate = document.RootElement.GetProperty("wallet").GetString();
    byte[] chainCode = Convert.FromHexString(document.RootElement.GetProperty("chainCode").GetString());

    if (chainCode.Length != Crypto.LENGTH_HASH256)
      throw new FormatException($"The chain code {Convert.ToHexString(chainCode)} does not have {Crypto.LENGTH_HASH256} bytes.");

    if (document.RootElement.GetProperty("minerBitcoin").ValueKind != JsonValueKind.Array)
      throw new FormatException("The miner's Bitcoin keys are no list.");

    return (keyPrivate, chainCode, Crypto.GetKeyPublic(keyPrivate));
  }

  static string FindDamage(string nameWallet)
  {
    try
    {
      ParseKeys(File.ReadAllText(GetPathWallet(nameWallet)));
      return null;
    }
    catch (Exception exception)
    {
      return $"The wallet {nameWallet} could not be opened, because its file {DescribeDamage(exception)}.";
    }
  }

  static string DescribeDamage(Exception exception)
  {
    return exception switch
    {
      FileNotFoundException or DirectoryNotFoundException => "is missing",
      IOException or UnauthorizedAccessException => "cannot be accessed",
      _ => "is damaged"
    };
  }

  static string CreateWallet()
  {
    string nameWallet = NAME_WALLET_NEW;

    for (int number = 2; Path.Exists(GetPathWallet(nameWallet)); number++)
      nameWallet = $"{NAME_WALLET_NEW} {number}";

    File.WriteAllText(GetPathWallet(nameWallet), SerializeWallet(Crypto.GenerateKeyPrivate(), RandomNumberGenerator.GetBytes(Crypto.LENGTH_HASH256), Array.Empty<string>()));

    return nameWallet;
  }

  void LoadWallet(string nameWallet)
  {
    (KeyPrivate, ChainCode, KeyPublic) = ParseKeys(File.ReadAllText(GetPathWallet(nameWallet)));

    NameActive = nameWallet;
    AddressesChild = [];
    KeysPrivateChild = [];
    IndexDerivationNext = 0;
    Tank.KeyPublicExtended = Crypto.EncodeKeyPublicExtended(ChainCode, KeyPublic);
  }

  void ActivateWallet(string nameWallet)
  {
    lock (LockActive)
    {
      LoadWallet(nameWallet);
      DeriveAddressesChild(1);

      StateStored.Upsert(new BsonDocument { ["_id"] = ID_RESTORE_PENDING, [NAME_FIELD_VALUE] = true });
      StateStored.Upsert(new BsonDocument { ["_id"] = ID_WALLET_ACTIVE, [NAME_FIELD_VALUE] = nameWallet });
    }

    AddressReceive = null;
    PaymentRequest = null;
    Accounts.Clear();
    CustomTokens.Clear();
    ShowBalanceUnknown();
  }

  void ShowBalanceUnknown()
  {
    Tank.Funds = null;
    Tank.Level = null;
    ReasonForNotLoading = Balance = ValueIncomingPending = RentCharged = RentSweepNext = null;
  }

  internal void ShowReasonForNotLoading(Exception exception)
  {
    Dispatcher.UIThread.Post(() => ReasonForNotLoading = exception is HttpRequestException or TaskCanceledException
      ? "The node does not answer."
      : $"The wallet cannot be loaded: {exception.Message}");
  }

  partial void OnAddressPayeeChanged(string value)
  {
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

  bool CanScan()
  {
    return ScanCode != null;
  }

  [RelayCommand(CanExecute = nameof(CanScan))]
  async Task Scan()
  {
    if (await ScanCode() is string text)
      AddressPayee = text;
  }

  [RelayCommand]
  async Task SendPayment()
  {
    List<Account> accountsPaying = [];
    long valueCovered = 0;

    foreach (Account account in Accounts.Where(account => account.GetBalanceSpendable() > 0).OrderByDescending(account => account.GetBalanceSpendable()))
    {
      if (valueCovered >= ValuePayment + FeePayment)
        break;

      accountsPaying.Add(account);
      valueCovered += account.GetBalanceSpendable();
    }

    if (valueCovered < ValuePayment + FeePayment)
    {
      long reserveRent = Accounts.Sum(account => account.ReserveRent);
      string reserve = reserveRent > 0 ? $" without the reserve of {reserveRent} for the rent of names and custom tokens" : "";
      StatePaymentLast = $"The balances of all accounts{reserve}, {valueCovered}, do not cover the payment of {ValuePayment} plus the fee of {FeePayment}.";
      return;
    }

    long valueOpen = ValuePayment;
    List<string> hashesSent = [];

    try
    {
      for (int i = 0; i < accountsPaying.Count && valueOpen > 0; i++)
      {
        long fee = FeePayment / accountsPaying.Count + (i == 0 ? FeePayment % accountsPaying.Count : 0);
        long value = Math.Min(valueOpen, accountsPaying[i].GetBalanceSpendable() - fee);

        hashesSent.Add(await SendTX("createTXBTokenUnsigned", accountsPaying[i].Address, fee, new Dictionary<string, object>
        {
          ["outputs"] = new[] { new Dictionary<string, object> { ["address"] = AddressPayee, ["value"] = value } }
        }, [new BsonDocument { ["address"] = AddressPayee, ["value"] = value }]));
        valueOpen -= value;
      }

      StatePaymentLast = $"Sent payment {string.Join(", ", hashesSent)}.";
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
    {
      StatePaymentLast = hashesSent.Count == 0
        ? exception.Message
        : $"Sent {string.Join(", ", hashesSent)}, then failed: {exception.Message}";
    }
  }

  internal async Task<string> SellAtomicSwap(string addressSource, string iDCustomToken, long value, long amountBitcoin, int countBlocksReservationExpires, long fee)
  {
    await Node.SendRequest("importKeysMiner", new Dictionary<string, object> { ["bitcoin"] = new[] { GetKeyPrivateChild(addressSource) } });

    Dictionary<string, object> parameters = new()
    {
      ["value"] = value,
      ["amountBitcoin"] = amountBitcoin,
      ["countBlocksReservationExpires"] = countBlocksReservationExpires
    };

    if (iDCustomToken != null)
      parameters["iDCustomToken"] = iDCustomToken;

    return await SendTX("createTXAtomicSwapUnsigned", addressSource, fee, parameters, []);
  }

  string GetKeyPrivateChild(string address)
  {
    return KeysPrivateChild.TryGetValue(address, out string keyPrivate)
      ? keyPrivate
      : throw new InvalidOperationException($"The wallet does not hold the key of the address {address}.");
  }

  internal async Task<string> SendTX(string method, string addressSource, long fee, Dictionary<string, object> parameters, BsonArray outputs)
  {
    string keyPrivate = GetKeyPrivateChild(addressSource);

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

  internal async Task WriteBackup(IStorageFile file)
  {
    try
    {
      JsonElement keysMiner = await Node.SendRequest("getKeysMiner", null);

      await using StreamWriter writer = new(await file.OpenWriteAsync());
      await writer.WriteAsync(SerializeWallet(KeyPrivate, ChainCode, keysMiner.GetProperty("bitcoin")));

      StateBackupLast = $"Wrote the backup of all keys to {file.Name}.";
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException or IOException)
    {
      StateBackupLast = exception.Message;
    }
  }

  internal async Task ImportBackup(IStorageFile file)
  {
    StateBackupLast = await DescribeSwitch(async () =>
    {
      string backup;
      string keyPrivate;

      try
      {
        using StreamReader reader = new(await file.OpenReadAsync());

        backup = await reader.ReadToEndAsync();
        keyPrivate = ParseKeys(backup).KeyPrivate;
      }
      catch (Exception exception)
      {
        return $"Imported nothing, because the file {file.Name} {DescribeDamage(exception)}.";
      }

      string nameWallet = GetNamesWallet().FirstOrDefault(name => FindDamage(name) == null && ParseKeys(File.ReadAllText(GetPathWallet(name))).KeyPrivate == keyPrivate);
      bool isWalletNew = nameWallet == null;

      if (isWalletNew)
      {
        nameWallet = Path.GetFileNameWithoutExtension(file.Name);

        if (File.Exists(GetPathWallet(nameWallet)))
          return $"Imported nothing, because another wallet already has the name {nameWallet}. Rename the file, then import it again.";
      }

      await ImportKeysMiner(backup);

      if (nameWallet == NameActive && !isWalletNew)
        return $"Imported the Miner's keys from {file.Name}.";

      if (isWalletNew)
        File.WriteAllText(GetPathWallet(nameWallet), backup);

      ActivateWallet(nameWallet);

      return $"Imported all keys from {file.Name}.";
    });
  }

  void ShowNamesWallet()
  {
    Locker.PlaceItems(GetNamesWallet(), NamesWallet);
    NameSelected = NamesWallet.Contains(NameActive) ? NameActive : null;
  }

  partial void OnNameSelectedChanged(string value)
  {
    if (value != null && value != NameActive)
      Dispatcher.UIThread.Post(async () => StateSwitchLast = await DescribeSwitch(async () =>
      {
        if (FindDamage(value) is string damage)
          return damage;

        await ImportKeysMiner(File.ReadAllText(GetPathWallet(value)));
        ActivateWallet(value);

        return null;
      }));
  }

  async Task<string> DescribeSwitch(Func<Task<string>> switchWallet)
  {
    IsSwitching = true;
    StateSwitchLast = null;

    try
    {
      return await switchWallet();
    }
    catch (Exception exception)
    {
      return exception.Message;
    }
    finally
    {
      ShowNamesWallet();
      IsSwitching = false;
    }
  }

  static async Task ImportKeysMiner(string wallet)
  {
    using JsonDocument document = JsonDocument.Parse(wallet);

    await Node.SendRequest("importKeysMiner", new Dictionary<string, object> { ["bitcoin"] = document.RootElement.GetProperty("minerBitcoin") });
  }

  internal void DeriveKeysPrivateChild(JsonElement miner)
  {
    JsonElement accountsRevenue = miner.GetProperty("accountsRevenue");

    CountSegments = miner.GetProperty("countSegments").GetUInt32();

    lock (LockActive)
    {
      if (accountsRevenue.ValueKind != JsonValueKind.Array || miner.GetProperty("keyPublicExtended").GetString() != Tank.KeyPublicExtended)
        return;

      foreach (JsonElement account in accountsRevenue.EnumerateArray())
      {
        string address = account.GetProperty("address").GetString();

        while (!KeysPrivateChild.ContainsKey(address) && IndexDerivationNext < CountSegments)
          DeriveAddressesChild(IndexDerivationNext + 1);
      }
    }
  }

  async Task<JsonElement> GetBalanceAccount(string address)
  {
    JsonElement balance = await Node.SendRequest("getBalanceAccount", new Dictionary<string, object> { ["address"] = address }).ConfigureAwait(false);

    if (ReasonForNotLoading != null)
      Dispatcher.UIThread.Post(() => ReasonForNotLoading = null);

    return balance;
  }

  async Task RestoreAddressesChild(List<string> addressesChild)
  {
    byte[] chainCode;
    string keyPrivate;
    uint countRestored;

    lock (LockActive)
    {
      if (AddressesChild != addressesChild || StateStored.FindById(ID_RESTORE_PENDING) == null)
        return;

      chainCode = ChainCode;
      keyPrivate = KeyPrivate;
      countRestored = IndexDerivationNext;
    }

    for (uint index = countRestored; index < CountSegments; index++)
    {
      if (AddressesChild != addressesChild)
        return;

      if (Crypto.DeriveKeyPrivateChild(chainCode, keyPrivate, index) is not string keyPrivateChild)
        continue;

      JsonElement balance = await GetBalanceAccount(ComputeAddress(keyPrivateChild)).ConfigureAwait(false);

      if (balance.ValueKind == JsonValueKind.Null)
        return;

      if (balance.GetProperty("balance").GetInt64() > 0)
        countRestored = index + 1;
    }

    lock (LockActive)
    {
      if (AddressesChild != addressesChild)
        return;

      DeriveAddressesChild(countRestored);

      StateStored.Delete(ID_RESTORE_PENDING);
    }
  }

  internal async Task UpdateBalance(JsonElement atomicSwapsJSON, int heightTip)
  {
    List<string> addressesChild = AddressesChild;

    await RestoreAddressesChild(addressesChild).ConfigureAwait(false);

    List<(string Address, JsonElement Balance)> balancesAccount = [];
    string addressReceive = null;

    for (int i = 0; i < addressesChild.Count; i++)
    {
      string address = addressesChild[i];
      JsonElement balance = await GetBalanceAccount(address).ConfigureAwait(false);

      if (balance.ValueKind == JsonValueKind.Null)
      {
        balancesAccount = null;
        addressReceive = null;
        break;
      }

      balancesAccount.Add((address, balance));

      if (i == 0)
        await CustomTokens.StoreIssuances(balance.GetProperty("customTokens")).ConfigureAwait(false);

      if (addressReceive == null && balance.GetProperty("canReceive").GetBoolean())
        addressReceive = address;

      lock (LockActive)
      {
        if (AddressesChild != addressesChild)
          return;

        if (addressReceive == null && i == addressesChild.Count - 1 && IndexDerivationNext < CountSegments)
          DeriveAddressesChild(IndexDerivationNext + 1);
      }
    }

    Dispatcher.UIThread.Post(() =>
    {
      if (AddressesChild != addressesChild)
        return;

      AddressReceive = addressReceive;

      if (balancesAccount == null)
      {
        ShowBalanceUnknown();
        return;
      }

      foreach (Account account in Accounts.Where(account => !balancesAccount.Any(b => b.Address == account.Address)).ToList())
        Accounts.Remove(account);

      foreach ((string address, JsonElement balance) in balancesAccount)
      {
        if (Accounts.FirstOrDefault(account => account.Address == address) is not Account account)
        {
          account = new Account(address);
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

      Balance = funds.ToString();
      ValueIncomingPending = (balancesAccount.Sum(b => b.Balance.GetProperty("valueIncomingPending").GetInt64()) + SumPurchasesPaid(atomicSwapsJSON)).ToString();
      RentCharged = balancesAccount.Sum(b => b.Balance.GetProperty("rentCharged").GetInt64()).ToString();

      if (balancesAccount.Count == 0)
      {
        RentSweepNext = "0";
        return;
      }

      int heightSweepNext = balancesAccount.Min(b => b.Balance.GetProperty("heightSweepNext").GetInt32());
      long rentSweepNext = balancesAccount
        .Where(b => b.Balance.GetProperty("heightSweepNext").GetInt32() == heightSweepNext)
        .Sum(b => b.Balance.GetProperty("rentSweepNext").GetInt64());

      RentSweepNext = $"{rentSweepNext} at height {heightSweepNext}";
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
          Query.GTE("nonce", account.GetProperty("nonce").GetInt32()))))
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
