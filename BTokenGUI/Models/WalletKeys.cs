using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using BTokenSigner;
using LiteDB;

namespace BTokenGUI.Models;

public class WalletKeys
{
  public string Name { get; }

  internal int ID { get; }

  internal string KeyPublicExtended { get; }

  internal List<string> AddressesChild { get; } = [];

  internal Dictionary<string, string> KeysPrivateChild { get; } = [];

  internal uint IndexDerivationNext { get; private set; }

  string KeyPrivate;
  byte[] ChainCode;
  ILiteCollection<BsonDocument> WalletsStored;
  BsonDocument Stored;

  const string NAME_FIELD_NAME = "name";
  const string NAME_FIELD_NONCE = "nonce";
  const string NAME_FIELD_WORDS_ENCRYPTED = "wordsEncrypted";
  const string NAME_FIELD_TAG = "tag";
  const string NAME_FIELD_INDEX_DERIVATION_NEXT = "indexDerivationNext";
  const int LENGTH_NONCE = 12;
  const int LENGTH_TAG = 16;


  internal WalletKeys(ILiteCollection<BsonDocument> walletsStored, BsonDocument stored, byte[] keyPassword)
  {
    WalletsStored = walletsStored;
    Stored = stored;
    ID = stored["_id"].AsInt32;
    Name = stored[NAME_FIELD_NAME].AsString;

    byte[] words = new byte[stored[NAME_FIELD_WORDS_ENCRYPTED].AsBinary.Length];

    using AesGcm cipher = new(keyPassword, LENGTH_TAG);
    cipher.Decrypt(stored[NAME_FIELD_NONCE].AsBinary, stored[NAME_FIELD_WORDS_ENCRYPTED].AsBinary, stored[NAME_FIELD_TAG].AsBinary, words);

    (KeyPrivate, ChainCode) = TwelveWords.DeriveKeys(Encoding.ASCII.GetString(words));
    KeyPublicExtended = Crypto.EncodeKeyPublicExtended(ChainCode, Crypto.GetKeyPublic(KeyPrivate));

    DeriveAddressesChild((uint)stored[NAME_FIELD_INDEX_DERIVATION_NEXT].AsInt32);
  }

  internal static WalletKeys Create(ILiteCollection<BsonDocument> walletsStored, string name, string words, byte[] keyPassword)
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

    walletsStored.Insert(stored);

    return new(walletsStored, stored, keyPassword);
  }

  internal void DeriveAddressesChild(uint count)
  {
    for (; IndexDerivationNext < count; IndexDerivationNext++)
      if (Crypto.DeriveKeyPrivateChild(ChainCode, KeyPrivate, IndexDerivationNext) is string keyPrivateChild)
      {
        string address = Crypto.ComputeHash160(Crypto.GetKeyPublic(keyPrivateChild)).BinaryToBase58Check();

        KeysPrivateChild[address] = keyPrivateChild;
        AddressesChild.Add(address);
      }

    Stored[NAME_FIELD_INDEX_DERIVATION_NEXT] = (int)IndexDerivationNext;
    WalletsStored.Update(Stored);
  }
}
