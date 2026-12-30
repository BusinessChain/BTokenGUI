using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteDB;

namespace BTokenGUI.Models;

public partial class Wallet
{
  public record Word(int Number, string Text);

  [ObservableProperty]
  public partial List<Word> WordsNew { get; set; }

  [ObservableProperty]
  public partial bool IsPasswordAsked { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(OpenCommand))]
  public partial string Password { get; set; }

  [ObservableProperty]
  public partial string PasswordRepeated { get; set; }

  [ObservableProperty]
  public partial string ErrorPassword { get; set; }

  byte[] KeyPassword;

  const string ID_SALT = "salt";
  const int COUNT_ITERATIONS_PASSWORD = 600_000;
  const int LENGTH_KEY_PASSWORD = 32;
  const int LENGTH_SALT = 16;


  [RelayCommand]
  void OpenFormCreation()
  {
    WordsNew = [.. TwelveWords.Choose().Split(' ').Select((text, index) => new Word(index + 1, text))];
  }

  [RelayCommand]
  void CloseFormOpening()
  {
    WordsNew = null;
    IsPasswordAsked = false;
    Password = null;
    PasswordRepeated = null;
    ErrorPassword = null;
  }

  [RelayCommand]
  async Task ConfirmWords()
  {
    if (KeyPassword == null)
      IsPasswordAsked = true;
    else
      await CreateWallet();
  }

  async Task CreateWallet()
  {
    string name = $"Wallet {Wallets.Count + 1}";
    string words = string.Join(' ', WordsNew.Select(word => word.Text));

    Wallets.Add(await Task.Run(() => WalletKeys.Create(WalletsStored, name, words, KeyPassword)));
    Selected = Wallets[^1];

    CloseFormOpening();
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

    string password = Password;
    byte[] salt = WordsNew == null ? StateStored.FindById(ID_SALT)[NAME_FIELD_VALUE].AsBinary : RandomNumberGenerator.GetBytes(LENGTH_SALT);
    byte[] keyPassword = await Task.Run(() => Rfc2898DeriveBytes.Pbkdf2(password, salt, COUNT_ITERATIONS_PASSWORD, HashAlgorithmName.SHA256, LENGTH_KEY_PASSWORD));

    if (WordsNew != null)
    {
      StateStored.Upsert(new BsonDocument { ["_id"] = ID_SALT, [NAME_FIELD_VALUE] = salt });
      KeyPassword = keyPassword;
      await CreateWallet();
      return;
    }

    try
    {
      foreach (WalletKeys wallet in await Task.Run(() => WalletsStored.FindAll().ToList().Select(stored => new WalletKeys(WalletsStored, stored, keyPassword)).ToList()))
        Wallets.Add(wallet);
    }
    catch (AuthenticationTagMismatchException)
    {
      ErrorPassword = "The password is wrong.";
      return;
    }

    KeyPassword = keyPassword;
    Selected = Wallets.FirstOrDefault(wallet => wallet.ID == StateStored.FindById(ID_WALLET_ACTIVE)?[NAME_FIELD_VALUE].AsInt32) ?? Wallets[^1];

    CloseFormOpening();
  }
}
