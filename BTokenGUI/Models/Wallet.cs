using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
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

  public CustomTokensIssued CustomTokensIssued { get; }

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

  public ObservableCollection<InboundPayment> InboundPayments { get; } = [];

  [ObservableProperty]
  public partial InboundPayment InboundPaymentSelected { get; set; }

  [ObservableProperty]
  public partial long ValueRequested { get; set; }

  [ObservableProperty]
  public partial string StateInboundPaymentLast { get; set; }

  [ObservableProperty]
  public partial bool IsFormWalletOpen { get; set; }

  string PathKey;
  string KeyPrivate;
  byte[] ChainCode;
  byte[] KeyPublic;
  Dictionary<string, string> KeysPrivateChild;
  uint IndexDerivationNext;
  uint CountSegments;
  ILiteCollection<BsonDocument> TXsStored;
  ILiteCollection<BsonDocument> StateStored;
  ILiteCollection<BsonDocument> HashesBlockScanned;
  ILiteCollection<BsonDocument> InboundPaymentsStored;
  string HashTipLast;
  TankBToken Tank;

  const uint INDEX_CHILD_MAX = 16999;
  const string ID_HEIGHT_SCANNED_LAST = "heightScannedLast";
  const string ID_RESTORE_PENDING = "restorePending";
  const string NAME_FIELD_VALUE = "value";
  internal const string MESSAGE_ADDRESSES_CHILD_UNKNOWN = "The child addresses are unknown until the node answers.";
  const string PREFIX_REQUEST_PAYMENT = "btoken:";
  const string PARAMETER_AMOUNT = "?amount=";
  public static Func<Task<string>> ScanCode { get; set; }
  public static readonly string DirectoryWallet = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BToken", "WalletGUI");


  public Wallet(TankBToken tank)
  {
    Tank = tank;
    CustomTokens = new(this);
    CustomTokensIssued = new(this);
    PathKey = Path.Combine(DirectoryWallet, "key");

    Directory.CreateDirectory(DirectoryWallet);

    if (!File.Exists(PathKey))
      File.WriteAllText(PathKey, Crypto.GenerateKeyPrivate() + Environment.NewLine);

    SetKeyPrivate(LoadKeysPrivate().Last());

    LiteDatabase liteDatabase = new(Path.Combine(DirectoryWallet, "wallet.db"));
    AppDomain.CurrentDomain.ProcessExit += (s, e) => { liteDatabase.Dispose(); };

    TXsStored = liteDatabase.GetCollection<BsonDocument>("transactions");
    StateStored = liteDatabase.GetCollection<BsonDocument>("state");
    HashesBlockScanned = liteDatabase.GetCollection<BsonDocument>("hashesBlockScanned");
    InboundPaymentsStored = liteDatabase.GetCollection<BsonDocument>("inboundPayments");

    foreach (BsonDocument payment in TXsStored.Find(Query.GTE("nonce", 0)))
      Tank.HashesPayment.Add(payment["_id"].AsString);

    foreach (BsonDocument payment in InboundPaymentsStored.FindAll())
    {
      uint index = (uint)payment["_id"].AsInt32;

      DeriveAddressChild(index);
      InboundPayments.Add(new InboundPayment(index, payment["address"].AsString, payment.ContainsKey(NAME_FIELD_VALUE) ? payment[NAME_FIELD_VALUE].AsInt64 : null));
    }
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

  string DeriveAddressChild(uint index)
  {
    if (Crypto.DeriveKeyPrivateChild(ChainCode, KeyPrivate, index) is not string keyPrivateChild)
      return null;

    string address = Crypto.ComputeHash160(Crypto.GetKeyPublic(keyPrivateChild)).BinaryToBase58Check();
    KeysPrivateChild[address] = keyPrivateChild;

    return address;
  }

  InboundPayment AddInboundPayment(uint index, string address, long? valueRequested)
  {
    BsonDocument document = new() { ["_id"] = (int)index, ["address"] = address };

    if (valueRequested is long value)
      document[NAME_FIELD_VALUE] = value;

    InboundPaymentsStored.Insert(document);

    InboundPayment payment = new(index, address, valueRequested);
    InboundPayments.Add(payment);

    return payment;
  }

  [RelayCommand]
  void CreateInboundPayment()
  {
    if (IssueInboundPayment(ValueRequested > 0 ? ValueRequested : null) is InboundPayment payment)
      InboundPaymentSelected = payment;
  }

  internal string GetAddressMain()
  {
    return InboundPayments.FirstOrDefault(payment => payment.IsMain)?.Address;
  }

  InboundPayment IssueInboundPayment(long? valueRequested)
  {
    if (GetAddressMain() == null)
    {
      StateInboundPaymentLast = MESSAGE_ADDRESSES_CHILD_UNKNOWN;
      return null;
    }

    for (uint index = InboundPayments.Max(payment => payment.Index) + 1; index <= INDEX_CHILD_MAX; index++)
      if (DeriveAddressChild(index) is string address)
      {
        StateInboundPaymentLast = null;
        return AddInboundPayment(index, address, valueRequested);
      }

    StateInboundPaymentLast = "All child addresses for inbound payments are issued.";
    return null;
  }

  List<string> LoadKeysPrivate()
  {
    List<string> keysPrivate = File.ReadAllLines(PathKey).Select(l => l.Trim()).Where(l => l.Length > 0).ToList();

    if (keysPrivate.Any(k => !k.Contains(' ')))
    {
      keysPrivate = keysPrivate.Select(k => k.Contains(' ') ? k : $"{k} {Convert.ToHexString(RandomNumberGenerator.GetBytes(32))}").ToList();
      File.WriteAllLines(PathKey, keysPrivate);
    }

    return keysPrivate;
  }

  void SetKeyPrivate(string lineKey)
  {
    string[] parts = lineKey.Split(' ');
    byte[] chainCode = Convert.FromHexString(parts[1]);

    if (chainCode.Length != Crypto.LENGTH_HASH256)
      throw new FormatException($"The chain code {parts[1]} does not have {Crypto.LENGTH_HASH256} bytes.");

    byte[] keyPublic = Crypto.GetKeyPublic(parts[0]);

    KeyPrivate = parts[0];
    ChainCode = chainCode;
    KeyPublic = keyPublic;
    KeysPrivateChild = [];
    IndexDerivationNext = 0;
    Tank.KeyPublicExtended = Crypto.EncodeKeyPublicExtended(ChainCode, KeyPublic);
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
      ["height"] = 0,
      ["tXUnsigned"] = tXUnsigned.GetProperty("tXUnsigned").GetString(),
      ["signature"] = signature,
      ["nonce"] = tXUnsigned.GetProperty("nonce").GetInt32(),
      ["heightAccountCreated"] = tXUnsigned.GetProperty("heightAccountCreated").GetInt32()
    });

    return hash;
  }

  internal async Task WriteBackup(Stream stream, string nameFile)
  {
    try
    {
      JsonElement keysMiner = await Node.SendRequest("getKeysMiner", null);

      await JsonSerializer.SerializeAsync(stream, new Dictionary<string, object>
      {
        ["wallet"] = KeyPrivate,
        ["chainCode"] = Convert.ToHexString(ChainCode),
        ["minerBitcoin"] = keysMiner.GetProperty("bitcoin")
      }, new JsonSerializerOptions { WriteIndented = true });

      StateBackupLast = $"Wrote the backup of all keys to {nameFile}.";
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException or IOException)
    {
      StateBackupLast = exception.Message;
    }
  }

  internal async Task ImportBackup(string backup, string nameFile)
  {
    try
    {
      using JsonDocument document = JsonDocument.Parse(backup);
      JsonElement root = document.RootElement;

      await Node.SendRequest("importKeysMiner", new Dictionary<string, object>
      {
        ["bitcoin"] = root.GetProperty("minerBitcoin")
      });

      string keyWallet = root.GetProperty("wallet").GetString();

      if (keyWallet == KeyPrivate)
      {
        StateBackupLast = $"Imported the Miner's keys from {nameFile}.";
        return;
      }

      string lineKey = $"{keyWallet} {root.GetProperty("chainCode").GetString()}";
      SetKeyPrivate(lineKey);

      List<string> keysPrivate = LoadKeysPrivate();
      keysPrivate.RemoveAll(k => k.Split(' ')[0] == keyWallet);
      keysPrivate.Add(lineKey);

      File.WriteAllLines(PathKey, keysPrivate);

      InboundPaymentsStored.DeleteAll();
      InboundPayments.Clear();
      StateStored.Upsert(new BsonDocument { ["_id"] = ID_RESTORE_PENDING, [NAME_FIELD_VALUE] = true });

      StateStored.Upsert(new BsonDocument { ["_id"] = ID_HEIGHT_SCANNED_LAST, [NAME_FIELD_VALUE] = 0 });
      HashTipLast = null;

      StateBackupLast = $"Imported all keys from {nameFile}.";
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException or JsonException or KeyNotFoundException or IOException or FormatException)
    {
      StateBackupLast = exception.Message;
    }
  }

  internal async Task DeriveKeysPrivateChild(JsonElement miner)
  {
    JsonElement accountsRevenue = miner.GetProperty("accountsRevenue");

    CountSegments = miner.GetProperty("countSegments").GetUInt32();

    await Dispatcher.UIThread.InvokeAsync(() =>
    {
      InboundPayment paymentMain = InboundPayments.FirstOrDefault(payment => payment.Index == CountSegments)
        ?? AddInboundPayment(CountSegments, DeriveAddressChild(CountSegments), null);

      paymentMain.IsMain = true;
    });

    if (accountsRevenue.ValueKind != JsonValueKind.Array)
      return;

    foreach (JsonElement account in accountsRevenue.EnumerateArray())
    {
      string address = account.GetProperty("address").GetString();

      while (!KeysPrivateChild.ContainsKey(address) && IndexDerivationNext < CountSegments)
        DeriveAddressChild(IndexDerivationNext++);
    }
  }

  async Task RestoreInboundPayments()
  {
    List<(uint Index, string Address)> paymentsRestored = [];

    for (uint index = CountSegments; index <= INDEX_CHILD_MAX; index++)
    {
      if (InboundPaymentsStored.FindById((int)index) != null || DeriveAddressChild(index) is not string address)
        continue;

      JsonElement balance = await Node.SendRequest("getBalanceAccount", new Dictionary<string, object> { ["address"] = address }).ConfigureAwait(false);

      if (balance.ValueKind == JsonValueKind.Null)
        return;

      if (balance.GetProperty("balance").GetInt64() > 0)
        paymentsRestored.Add((index, address));
      else
        KeysPrivateChild.Remove(address);
    }

    await Dispatcher.UIThread.InvokeAsync(() =>
    {
      foreach ((uint index, string address) in paymentsRestored.Where(payment => InboundPaymentsStored.FindById((int)payment.Index) == null))
        AddInboundPayment(index, address, null);
    });

    StateStored.Delete(ID_RESTORE_PENDING);
  }

  internal async Task UpdateBalance(JsonElement miner, JsonElement atomicSwapsJSON)
  {
    if (CountSegments > 0 && StateStored.FindById(ID_RESTORE_PENDING) != null)
      await RestoreInboundPayments().ConfigureAwait(false);

    JsonElement accountsRevenue = miner.GetProperty("accountsRevenue");
    List<string> addresses =
    [
      .. (accountsRevenue.ValueKind == JsonValueKind.Array ? accountsRevenue.EnumerateArray().ToList() : [])
        .Select(account => account.GetProperty("address").GetString())
        .Where(KeysPrivateChild.ContainsKey),
      .. InboundPaymentsStored.FindAll().Select(payment => payment["address"].AsString)
    ];

    List<(string Address, JsonElement Balance)> balancesAccount = [];

    foreach (string address in addresses)
    {
      JsonElement balance = await Node.SendRequest("getBalanceAccount", new Dictionary<string, object> { ["address"] = address }).ConfigureAwait(false);

      if (balance.ValueKind == JsonValueKind.Null)
      {
        balancesAccount = null;
        break;
      }

      balancesAccount.Add((address, balance));
    }

    Dispatcher.UIThread.Post(() =>
    {
      if (balancesAccount == null)
      {
        Tank.Funds = null;
        Tank.Level = null;
        Balance = ValueIncomingPending = RentCharged = RentSweepNext = "unknown while the accounts synchronize";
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

        account.Update(balance);

        if (address == GetAddressMain())
          CustomTokens.Update(balance.GetProperty("customTokens"), account);
      }

      CustomTokensIssued.Update();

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

  internal async Task ProcessTip(string hashTip, int heightTip)
  {
    if (hashTip == HashTipLast)
      return;

    int heightScannedLast = Math.Min(StateStored.FindById(ID_HEIGHT_SCANNED_LAST)?[NAME_FIELD_VALUE].AsInt32 ?? heightTip, heightTip);
    List<string> addresses = InboundPaymentsStored.FindAll().Select(payment => payment["address"].AsString).ToList();

    for (int height = heightScannedLast + 1; height <= heightTip; height++)
    {
      List<JsonElement> blocksTXs = [];

      foreach (string address in addresses)
        blocksTXs.Add(await Node.SendRequest("getTXsAccount", new Dictionary<string, object> { ["address"] = address, ["height"] = height }).ConfigureAwait(false));

      if (blocksTXs.Count > 0 && blocksTXs.All(blockTXs => blockTXs.ValueKind != JsonValueKind.Null))
      {
        if (HashesBlockScanned.FindById(height - 1) is BsonDocument documentHashPrevious
          && documentHashPrevious[NAME_FIELD_VALUE].AsString != blocksTXs[0].GetProperty("hashPrevious").GetString())
        {
          height = await FindHeightFork(height - 1, addresses[0]).ConfigureAwait(false);
          HashesBlockScanned.DeleteMany(Query.GT("_id", height));

          foreach (BsonDocument documentTX in TXsStored.Find(Query.GT("height", height)).ToList())
          {
            documentTX["height"] = 0;
            TXsStored.Update(documentTX);
          }

          heightScannedLast = height;
          continue;
        }

        foreach (JsonElement tX in blocksTXs.SelectMany(blockTXs => blockTXs.GetProperty("tXs").EnumerateArray()))
        {
          BsonDocument document = TXsStored.FindById(tX.GetProperty("hash").GetString()) ?? new BsonDocument
          {
            ["_id"] = tX.GetProperty("hash").GetString(),
            ["addressSource"] = tX.GetProperty("addressSource").GetString(),
            ["fee"] = tX.GetProperty("fee").GetInt64(),
            ["outputs"] = new BsonArray(tX.GetProperty("outputs").EnumerateArray().Select(o => new BsonDocument
            {
              ["address"] = o.GetProperty("address").GetString(),
              ["value"] = o.GetProperty("value").GetInt64()
            }))
          };

          document["height"] = height;
          TXsStored.Upsert(document);
        }

        HashesBlockScanned.Upsert(new BsonDocument { ["_id"] = height, [NAME_FIELD_VALUE] = blocksTXs[0].GetProperty("hashBlock").GetString() });
      }

      heightScannedLast = height;
    }

    StateStored.Upsert(new BsonDocument { ["_id"] = ID_HEIGHT_SCANNED_LAST, [NAME_FIELD_VALUE] = heightScannedLast });

    Dictionary<string, long> valuesReceived = TXsStored.Find(Query.GT("height", 0))
      .SelectMany(tX => tX["outputs"].AsArray)
      .GroupBy(output => output["address"].AsString)
      .ToDictionary(outputs => outputs.Key, outputs => outputs.Sum(output => output["value"].AsInt64));

    Dispatcher.UIThread.Post(() =>
    {
      foreach (InboundPayment payment in InboundPayments)
        payment.ValueReceived = valuesReceived.GetValueOrDefault(payment.Address);
    });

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

  async Task<int> FindHeightFork(int height, string address)
  {
    while (HashesBlockScanned.FindById(height) is BsonDocument documentHash)
    {
      JsonElement blockTXs = await Node.SendRequest("getTXsAccount", new Dictionary<string, object> { ["address"] = address, ["height"] = height }).ConfigureAwait(false);

      if (blockTXs.ValueKind == JsonValueKind.Null || documentHash[NAME_FIELD_VALUE].AsString == blockTXs.GetProperty("hashBlock").GetString())
        break;

      height--;
    }

    return height;
  }

  static async Task SubmitPayment(string tXUnsigned, string signature)
  {
    await Node.SendRequest("submitTXBTokenSigned", new Dictionary<string, object>
    {
      ["tXUnsigned"] = tXUnsigned,
      ["signature"] = signature
    });
  }

  public partial class InboundPayment : ObservableObject
  {
    public uint Index { get; }

    public string Address { get; }

    public long? ValueRequested { get; }

    public string PaymentRequest { get; }

    [ObservableProperty]
    public partial bool IsMain { get; set; }

    [ObservableProperty]
    public partial long ValueReceived { get; set; }


    public InboundPayment(uint index, string address, long? valueRequested)
    {
      Index = index;
      Address = address;
      ValueRequested = valueRequested;
      PaymentRequest = valueRequested is long value ? $"{PREFIX_REQUEST_PAYMENT}{address}{PARAMETER_AMOUNT}{value}" : $"{PREFIX_REQUEST_PAYMENT}{address}";
    }
  }
}
