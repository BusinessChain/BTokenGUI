using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BTokenSigner;
using LiteDB;

namespace BTokenGUI.Models;

public class WalletKeys
{
  public string Name { get; }

  internal List<string> Addresses { get; }

  internal int IndexDerivationNext { get; private set; }

  internal bool IsTracked { get; set; }

  string KeyPrivate;
  byte[] ChainCode;
  Dictionary<string, int> IndexesAddress;
  ILiteCollection<BsonDocument> WalletsStored;
  BsonDocument Stored;

  const string NAME_FIELD_NAME = "name";
  const string NAME_FIELD_NONCE = "nonce";
  const string NAME_FIELD_WORDS_ENCRYPTED = "wordsEncrypted";
  const string NAME_FIELD_TAG = "tag";
  const string NAME_FIELD_INDEX_DERIVATION_NEXT = "indexDerivationNext";
  const string NAME_FIELD_ADDRESSES = "addresses";
  const string NAME_FIELD_IS_SEARCH_PENDING = "isSearchPending";
  const int COUNT_ADDRESSES = 2048;
  const int LENGTH_NONCE = 12;
  const int LENGTH_TAG = 16;


  internal WalletKeys(ILiteCollection<BsonDocument> walletsStored, BsonDocument stored, byte[] keyPassword)
  {
    WalletsStored = walletsStored;
    Stored = stored;
    Name = stored[NAME_FIELD_NAME].AsString;
    IndexDerivationNext = stored[NAME_FIELD_INDEX_DERIVATION_NEXT].AsInt32;

    byte[] words = new byte[stored[NAME_FIELD_WORDS_ENCRYPTED].AsBinary.Length];

    using AesGcm cipher = new(keyPassword, LENGTH_TAG);
    cipher.Decrypt(stored[NAME_FIELD_NONCE].AsBinary, stored[NAME_FIELD_WORDS_ENCRYPTED].AsBinary, stored[NAME_FIELD_TAG].AsBinary, words);

    (KeyPrivate, ChainCode) = TwelveWords.DeriveKeys(Encoding.ASCII.GetString(words));

    if (!stored.ContainsKey(NAME_FIELD_ADDRESSES))
    {
      stored[NAME_FIELD_ADDRESSES] = new BsonArray(Enumerable.Range(0, COUNT_ADDRESSES).AsParallel().AsOrdered()
        .Select(index => new BsonValue(Crypto.ComputeHash160(Crypto.GetKeyPublic(Crypto.DeriveKeyPrivateChild(ChainCode, KeyPrivate, (uint)index))).BinaryToBase58Check())));

      if (stored.ContainsKey("_id"))
        walletsStored.Update(stored);
    }

    Addresses = [.. stored[NAME_FIELD_ADDRESSES].AsArray.Select(address => address.AsString)];
    IndexesAddress = Addresses.Index().ToDictionary(address => address.Item, address => address.Index);
  }

  internal static WalletKeys Create(ILiteCollection<BsonDocument> walletsStored, string name, string words, byte[] keyPassword, bool isRestored)
  {
    byte[] nonce = RandomNumberGenerator.GetBytes(LENGTH_NONCE);
    byte[] wordsEncrypted = new byte[words.Length];
    byte[] tag = new byte[LENGTH_TAG];

    using AesGcm cipher = new(keyPassword, LENGTH_TAG);
    cipher.Encrypt(nonce, Encoding.ASCII.GetBytes(words), wordsEncrypted, tag);

    BsonDocument stored = new()
    {
      [NAME_FIELD_NAME] = name,
      [NAME_FIELD_NONCE] = nonce,
      [NAME_FIELD_WORDS_ENCRYPTED] = wordsEncrypted,
      [NAME_FIELD_TAG] = tag,
      [NAME_FIELD_INDEX_DERIVATION_NEXT] = 1
    };

    if (isRestored)
      stored[NAME_FIELD_IS_SEARCH_PENDING] = true;

    return new(walletsStored, stored, keyPassword);
  }

  internal void Store()
  {
    WalletsStored.Insert(Stored);
  }

  internal int GetID()
  {
    return Stored["_id"].AsInt32;
  }

  internal bool OwnsAddress(string address)
  {
    return IndexesAddress.ContainsKey(address);
  }

  internal string DeriveKeyPrivate(string address)
  {
    return Crypto.DeriveKeyPrivateChild(ChainCode, KeyPrivate, (uint)IndexesAddress[address]);
  }

  internal List<string> DeriveKeysPrivate(IEnumerable<string> addresses)
  {
    return [.. addresses.Where(OwnsAddress).Distinct().Select(DeriveKeyPrivate)];
  }

  internal void UseAddress(string address)
  {
    if (!IndexesAddress.TryGetValue(address, out int index) || index < IndexDerivationNext)
      return;

    IndexDerivationNext = index + 1;
    Stored[NAME_FIELD_INDEX_DERIVATION_NEXT] = IndexDerivationNext;
    WalletsStored.Update(Stored);
  }

  internal bool IsSearchPending()
  {
    return Stored.ContainsKey(NAME_FIELD_IS_SEARCH_PENDING);
  }

  internal void EndSearch(string addressUsedLast)
  {
    if (addressUsedLast != null)
      UseAddress(addressUsedLast);

    Stored.Remove(NAME_FIELD_IS_SEARCH_PENDING);
    WalletsStored.Update(Stored);
  }
}
