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
  [ObservableProperty]
  public partial string Address { get; set; }

  public ObservableCollection<Account> Accounts { get; } = [];

  [ObservableProperty]
  public partial string AddressSource { get; set; }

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
  public partial string KeyPublicExtended { get; set; }

  string PathKey;
  string KeyPrivate;
  byte[] ChainCode;
  byte[] KeyPublic;
  Dictionary<string, string> KeysPrivateChild;
  uint IndexDerivationNext;
  ILiteCollection<BsonDocument> TXsStored;
  ILiteCollection<BsonDocument> StateStored;
  ILiteCollection<BsonDocument> HashesBlockScanned;
  string HashTipLast;
  TankBToken Tank;

  const string ID_HEIGHT_SCANNED_LAST = "heightScannedLast";
  const string NAME_FIELD_VALUE = "value";
  public static readonly string DirectoryWallet = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BToken", "WalletGUI");


  public Wallet(TankBToken tank)
  {
    Tank = tank;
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

    foreach (BsonDocument payment in TXsStored.Find(Query.GTE("nonce", 0)))
      Tank.HashesPayment.Add(payment["_id"].AsString);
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
    Address = Crypto.ComputeHash160(KeyPublic).BinaryToBase58Check();
    AddressSource = null;
    KeyPublicExtended = Crypto.EncodeKeyPublicExtended(ChainCode, KeyPublic);
  }

  [RelayCommand]
  async Task SendPayment()
  {
    string addressSource = AddressSource ?? Address;
    string keyPrivate = addressSource == Address ? KeyPrivate : KeysPrivateChild[addressSource];

    try
    {
      JsonElement tXUnsigned = await Node.SendRequest("createTXBTokenUnsigned", new Dictionary<string, object>
      {
        ["keyPublic"] = Convert.ToHexString(Crypto.GetKeyPublic(keyPrivate)),
        ["fee"] = FeePayment,
        ["outputs"] = new[] { new Dictionary<string, object> { ["address"] = AddressPayee, ["value"] = ValuePayment } }
      });

      string hash = tXUnsigned.GetProperty("hash").GetString();
      string signature = Convert.ToHexString(Crypto.GetSignature(keyPrivate, Convert.FromHexString(tXUnsigned.GetProperty("dataToBeSigned").GetString())));

      Tank.HashesPayment.Add(hash);

      await SubmitPayment(tXUnsigned.GetProperty("tXUnsigned").GetString(), signature);

      TXsStored.Insert(new BsonDocument
      {
        ["_id"] = hash,
        ["addressSource"] = addressSource,
        ["fee"] = FeePayment,
        ["outputs"] = new BsonArray { new BsonDocument { ["address"] = AddressPayee, ["value"] = ValuePayment } },
        ["height"] = 0,
        ["tXUnsigned"] = tXUnsigned.GetProperty("tXUnsigned").GetString(),
        ["signature"] = signature,
        ["nonce"] = tXUnsigned.GetProperty("nonce").GetInt32(),
        ["heightAccountCreated"] = tXUnsigned.GetProperty("heightAccountCreated").GetInt32()
      });

      StatePaymentLast = $"Sent payment {hash}.";
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
    {
      StatePaymentLast = exception.Message;
    }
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

      StateStored.Upsert(new BsonDocument { ["_id"] = ID_HEIGHT_SCANNED_LAST, [NAME_FIELD_VALUE] = 0 });
      HashTipLast = null;

      StateBackupLast = $"Imported all keys from {nameFile}.";
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException or JsonException or KeyNotFoundException or IOException or FormatException)
    {
      StateBackupLast = exception.Message;
    }
  }

  internal void DeriveKeysPrivateChild(JsonElement miner)
  {
    JsonElement accountsRevenue = miner.GetProperty("accountsRevenue");

    if (accountsRevenue.ValueKind != JsonValueKind.Array)
      return;

    uint countSegments = miner.GetProperty("countSegments").GetUInt32();

    foreach (JsonElement account in accountsRevenue.EnumerateArray())
    {
      string address = account.GetProperty("address").GetString();

      while (!KeysPrivateChild.ContainsKey(address) && IndexDerivationNext < countSegments)
        if (Crypto.DeriveKeyPrivateChild(ChainCode, KeyPrivate, IndexDerivationNext++) is string keyPrivateChild)
          KeysPrivateChild[Crypto.ComputeHash160(Crypto.GetKeyPublic(keyPrivateChild)).BinaryToBase58Check()] = keyPrivateChild;
    }
  }

  internal async Task UpdateBalance(JsonElement miner)
  {
    string addressSource = AddressSource ?? Address;
    JsonElement balanceMain = await Node.SendRequest("getBalanceAccount", new Dictionary<string, object> { ["address"] = Address }).ConfigureAwait(false);
    JsonElement balance = addressSource == Address
      ? balanceMain
      : await Node.SendRequest("getBalanceAccount", new Dictionary<string, object> { ["address"] = addressSource }).ConfigureAwait(false);

    JsonElement accountsRevenue = miner.GetProperty("accountsRevenue");
    List<(string Address, long Balance)> balancesAccount = balanceMain.ValueKind == JsonValueKind.Null ? null :
    [
      (Address, balanceMain.GetProperty("balance").GetInt64()),
      .. (accountsRevenue.ValueKind == JsonValueKind.Array ? accountsRevenue.EnumerateArray().ToList() : [])
        .Select(account => (Address: account.GetProperty("address").GetString(), Balance: account.GetProperty("balance").GetInt64()))
        .Where(account => KeysPrivateChild.ContainsKey(account.Address))
    ];

    Dispatcher.UIThread.Post(() =>
    {
      if (balancesAccount == null)
      {
        Tank.Funds = null;
        Tank.Level = null;
      }
      else
      {
        foreach (Account account in Accounts.Where(account => !balancesAccount.Any(b => b.Address == account.Address)).ToList())
          Accounts.Remove(account);

        foreach ((string address, long balanceAccount) in balancesAccount)
        {
          if (Accounts.FirstOrDefault(account => account.Address == address) is not Account account)
          {
            account = new Account(address);
            Accounts.Add(account);
          }

          account.Balance = balanceAccount;
        }

        if (!Accounts.Any(account => account.Address == AddressSource))
          AddressSource = Address;

        long funds = balancesAccount.Sum(b => b.Balance);
        Tank.Funds = funds;
        Tank.Level = (double)funds / (funds + 10 * Tank.BlockReward);
      }

      if (balance.ValueKind == JsonValueKind.Null)
      {
        Balance = ValueIncomingPending = RentCharged = RentSweepNext = "unknown while the accounts synchronize";
        return;
      }

      Balance = balance.GetProperty("balance").GetInt64().ToString();
      ValueIncomingPending = balance.GetProperty("valueIncomingPending").GetInt64().ToString();
      RentCharged = balance.GetProperty("rentCharged").GetInt64().ToString();
      RentSweepNext = $"{balance.GetProperty("rentSweepNext").GetInt64()} at height {balance.GetProperty("heightSweepNext").GetInt32()}";
    });
  }

  internal async Task ProcessTip(string hashTip, int heightTip)
  {
    if (hashTip == HashTipLast)
      return;

    int heightScannedLast = Math.Min(StateStored.FindById(ID_HEIGHT_SCANNED_LAST)?[NAME_FIELD_VALUE].AsInt32 ?? heightTip, heightTip);

    for (int height = heightScannedLast + 1; height <= heightTip; height++)
    {
      JsonElement blockTXs = await Node.SendRequest("getTXsAccount", new Dictionary<string, object> { ["address"] = Address, ["height"] = height }).ConfigureAwait(false);

      if (blockTXs.ValueKind != JsonValueKind.Null)
      {
        if (HashesBlockScanned.FindById(height - 1) is BsonDocument documentHashPrevious
          && documentHashPrevious[NAME_FIELD_VALUE].AsString != blockTXs.GetProperty("hashPrevious").GetString())
        {
          height = await FindHeightFork(height - 1).ConfigureAwait(false);
          HashesBlockScanned.DeleteMany(Query.GT("_id", height));

          foreach (BsonDocument documentTX in TXsStored.Find(Query.GT("height", height)).ToList())
          {
            documentTX["height"] = 0;
            TXsStored.Update(documentTX);
          }

          heightScannedLast = height;
          continue;
        }

        foreach (JsonElement tX in blockTXs.GetProperty("tXs").EnumerateArray())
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

        HashesBlockScanned.Upsert(new BsonDocument { ["_id"] = height, [NAME_FIELD_VALUE] = blockTXs.GetProperty("hashBlock").GetString() });
      }

      heightScannedLast = height;
    }

    StateStored.Upsert(new BsonDocument { ["_id"] = ID_HEIGHT_SCANNED_LAST, [NAME_FIELD_VALUE] = heightScannedLast });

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

  async Task<int> FindHeightFork(int height)
  {
    while (HashesBlockScanned.FindById(height) is BsonDocument documentHash)
    {
      JsonElement blockTXs = await Node.SendRequest("getTXsAccount", new Dictionary<string, object> { ["address"] = Address, ["height"] = height }).ConfigureAwait(false);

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

  public partial class Account : ObservableObject
  {
    public string Address { get; }

    [ObservableProperty]
    public partial long Balance { get; set; }


    public Account(string address)
    {
      Address = address;
    }
  }
}
