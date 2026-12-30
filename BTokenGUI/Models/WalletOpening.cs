using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using BTokenSigner;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteDB;

namespace BTokenGUI.Models;

public partial class Wallet
{
  public record Word(int Number, string Text);

  public List<Word> WordsNew { get; }

  [ObservableProperty]
  public partial bool IsOpen { get; set; }

  [ObservableProperty]
  public partial bool IsPasswordAsked { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(OpenCommand))]
  public partial string Password { get; set; }

  [ObservableProperty]
  public partial string PasswordRepeated { get; set; }

  [ObservableProperty]
  public partial string ErrorPassword { get; set; }

  const string ID_WORDS = "words";
  const string NAME_FIELD_SALT = "salt";
  const string NAME_FIELD_NONCE = "nonce";
  const string NAME_FIELD_TAG = "tag";
  const int COUNT_ITERATIONS_PASSWORD = 600_000;
  const int LENGTH_KEY_PASSWORD = 32;
  const int LENGTH_SALT = 16;
  const int LENGTH_NONCE = 12;
  const int LENGTH_TAG = 16;


  [RelayCommand]
  void ConfirmWords()
  {
    IsPasswordAsked = true;
  }

  bool CanOpen()
  {
    return !string.IsNullOrEmpty(Password);
  }

  [RelayCommand(CanExecute = nameof(CanOpen))]
  async Task Open()
  {
    if (WordsNew != null && Password != PasswordRepeated)
    {
      ErrorPassword = "The two passwords are not the same.";
      return;
    }

    ErrorPassword = null;

    try
    {
      string password = Password;

      await Task.Run(() => LoadKeys(WordsNew == null ? DecryptWords(password) : StoreWords(password)));
    }
    catch (AuthenticationTagMismatchException)
    {
      ErrorPassword = "The password is wrong.";
      return;
    }

    Password = null;
    PasswordRepeated = null;
    IsOpen = true;
  }

  void LoadKeys(string words)
  {
    (KeyPrivate, ChainCode) = TwelveWords.DeriveKeys(words);
    Tank.KeyPublicExtended = Crypto.EncodeKeyPublicExtended(ChainCode, Crypto.GetKeyPublic(KeyPrivate));

    DeriveAddressesChild((uint)(StateStored.FindById(ID_INDEX_DERIVATION_NEXT)?[NAME_FIELD_VALUE].AsInt32 ?? 1));
  }

  string StoreWords(string password)
  {
    string words = string.Join(' ', WordsNew.Select(word => word.Text));
    byte[] salt = RandomNumberGenerator.GetBytes(LENGTH_SALT);
    byte[] nonce = RandomNumberGenerator.GetBytes(LENGTH_NONCE);
    byte[] wordsEncrypted = new byte[words.Length];
    byte[] tag = new byte[LENGTH_TAG];

    using AesGcm cipher = CreateCipher(password, salt);
    cipher.Encrypt(nonce, Encoding.ASCII.GetBytes(words), wordsEncrypted, tag);

    StateStored.Insert(new BsonDocument
    {
      ["_id"] = ID_WORDS,
      [NAME_FIELD_VALUE] = wordsEncrypted,
      [NAME_FIELD_SALT] = salt,
      [NAME_FIELD_NONCE] = nonce,
      [NAME_FIELD_TAG] = tag
    });

    return words;
  }

  string DecryptWords(string password)
  {
    BsonDocument wordsStored = StateStored.FindById(ID_WORDS);
    byte[] words = new byte[wordsStored[NAME_FIELD_VALUE].AsBinary.Length];

    using AesGcm cipher = CreateCipher(password, wordsStored[NAME_FIELD_SALT].AsBinary);
    cipher.Decrypt(wordsStored[NAME_FIELD_NONCE].AsBinary, wordsStored[NAME_FIELD_VALUE].AsBinary, wordsStored[NAME_FIELD_TAG].AsBinary, words);

    return Encoding.ASCII.GetString(words);
  }

  static AesGcm CreateCipher(string password, byte[] salt)
  {
    return new(Rfc2898DeriveBytes.Pbkdf2(password, salt, COUNT_ITERATIONS_PASSWORD, HashAlgorithmName.SHA256, LENGTH_KEY_PASSWORD), LENGTH_TAG);
  }
}
