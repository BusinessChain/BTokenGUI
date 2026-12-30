using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using Avalonia.Platform;
using BTokenSigner;

namespace BTokenGUI.Models;

internal static class TwelveWords
{
  const int COUNT_WORDS = 12;
  const int COUNT_BITS_WORD = 11;
  const int COUNT_BITS_CHECKSUM = 4;
  const int LENGTH_ENTROPY = 16;
  const int COUNT_ITERATIONS_SEED = 2048;
  const int LENGTH_SEED = 64;
  const uint INDEX_HARDENED = 0x80000000;

  static readonly uint[] PathNodeAddresses = [INDEX_HARDENED + 44, INDEX_HARDENED, INDEX_HARDENED, 0];
  static readonly BigInteger OrderSECP256K1 = BigInteger.Parse("0FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEBAAEDCE6AF48A03BBFD25E8CD0364141", NumberStyles.HexNumber);
  static readonly string[] WordsBIP39 = new StreamReader(AssetLoader.Open(new Uri("avares://BTokenGUI/Assets/WordsBIP39.txt"))).ReadToEnd().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);


  internal static string Choose()
  {
    return ConvertToWords(RandomNumberGenerator.GetBytes(LENGTH_ENTROPY));
  }

  static string ConvertToWords(byte[] entropy)
  {
    BigInteger bits = new BigInteger([.. entropy, SHA256.HashData(entropy)[0]], isUnsigned: true, isBigEndian: true) >> 8 - COUNT_BITS_CHECKSUM;

    return string.Join(' ', Enumerable.Range(1, COUNT_WORDS).Select(number => WordsBIP39[(int)((bits >> COUNT_BITS_WORD * (COUNT_WORDS - number)) % WordsBIP39.Length)]));
  }

  internal static (string KeyPrivate, byte[] ChainCode) DeriveKeys(string words)
  {
    byte[] seed = Rfc2898DeriveBytes.Pbkdf2(words, "mnemonic"u8, COUNT_ITERATIONS_SEED, HashAlgorithmName.SHA512, LENGTH_SEED);
    byte[] hash = HMACSHA512.HashData("Bitcoin seed"u8, seed);
    BigInteger keyPrivate = new(hash.AsSpan(0, Crypto.LENGTH_HASH256), isUnsigned: true, isBigEndian: true);

    foreach (uint index in PathNodeAddresses)
    {
      byte[] keyParent = index >= INDEX_HARDENED ? Convert.FromHexString(keyPrivate.ToString("X66")) : Crypto.GetKeyPublic(keyPrivate.ToString());

      hash = HMACSHA512.HashData(hash.AsSpan(Crypto.LENGTH_HASH256), [.. keyParent, .. Convert.FromHexString(index.ToString("X8"))]);
      keyPrivate = (keyPrivate + new BigInteger(hash.AsSpan(0, Crypto.LENGTH_HASH256), isUnsigned: true, isBigEndian: true)) % OrderSECP256K1;
    }

    return (keyPrivate.ToString(), hash[Crypto.LENGTH_HASH256..]);
  }
}
