using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteDB;

namespace BTokenGUI.Models;

public partial class Wallet
{
  public record Numbered(int Number, string Text);

  [ObservableProperty]
  public partial bool IsLocked { get; set; }

  [ObservableProperty]
  public partial bool IsFormOpeningOpen { get; set; }

  [ObservableProperty]
  public partial bool IsAdding { get; set; }

  [ObservableProperty]
  public partial bool IsRestoring { get; set; }

  [ObservableProperty]
  public partial WalletKeys WalletShown { get; set; }

  [ObservableProperty]
  public partial List<Numbered> WordsShown { get; set; }

  [ObservableProperty]
  public partial List<Numbered> LabelsShown { get; set; }

  [ObservableProperty]
  public partial string WordsEntered { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(ConfirmWordsCommand))]
  public partial string Words { get; set; }

  [ObservableProperty]
  public partial bool IsPasswordAsked { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(OpenCommand))]
  public partial string Password { get; set; }

  [ObservableProperty]
  public partial string PasswordRepeated { get; set; }

  [ObservableProperty]
  public partial string ErrorOpening { get; set; }

  byte[] KeyPassword;

  const string REASON_PASSWORD_WRONG = "The password is wrong.";
  const string ID_SALT = "salt";
  const int COUNT_ITERATIONS_PASSWORD = 600_000;
  const int LENGTH_KEY_PASSWORD = 32;
  const int LENGTH_SALT = 16;


  [RelayCommand]
  void OpenFormCreation()
  {
    Words = TwelveWords.Choose();
    ShowWords(Words);
    IsFormOpeningOpen = true;
    IsAdding = true;
  }

  void ShowWords(string words)
  {
    WordsShown = [.. words.Split(' ').Select((text, index) => new Numbered(index + 1, text))];
  }

  [RelayCommand]
  void OpenFormRestoration()
  {
    CloseFormOpening();

    IsFormOpeningOpen = true;
    IsAdding = true;
    IsRestoring = true;
    IsPasswordAsked = false;
  }

  [RelayCommand]
  void OpenFormWords()
  {
    WalletShown = Selected;
    IsFormOpeningOpen = true;
    IsPasswordAsked = true;
  }

  [RelayCommand]
  void CloseFormOpening()
  {
    IsFormOpeningOpen = false;
    IsAdding = false;
    IsRestoring = false;
    IsPasswordAsked = IsLocked;
    WalletShown = null;
    WordsShown = null;
    LabelsShown = null;
    WordsEntered = null;
    Words = null;
    Password = null;
    PasswordRepeated = null;
    ErrorOpening = null;
  }

  partial void OnWordsEnteredChanged(string value)
  {
    (Words, ErrorOpening) = TwelveWords.Check(value);
  }

  bool CanConfirmWords()
  {
    return Words != null;
  }

  [RelayCommand(CanExecute = nameof(CanConfirmWords))]
  async Task ConfirmWords()
  {
    if (KeyPassword == null)
      IsPasswordAsked = true;
    else
      await AddWallet(KeyPassword, null);
  }

  bool CanOpen()
  {
    return !string.IsNullOrEmpty(Password);
  }

  [RelayCommand(CanExecute = nameof(CanOpen))]
  async Task Open()
  {
    if (IsAdding && Password != PasswordRepeated)
    {
      ErrorOpening = "The two passwords are not the same.";
      return;
    }

    ErrorOpening = null;

    string password = Password;
    byte[] salt = IsAdding ? RandomNumberGenerator.GetBytes(LENGTH_SALT) : StateStored.FindById(ID_SALT)[NAME_FIELD_VALUE].AsBinary;
    byte[] keyPassword = await Task.Run(() => Rfc2898DeriveBytes.Pbkdf2(password, salt, COUNT_ITERATIONS_PASSWORD, HashAlgorithmName.SHA256, LENGTH_KEY_PASSWORD));

    if (IsAdding)
    {
      await AddWallet(keyPassword, salt);
      return;
    }

    if (WalletShown != null)
    {
      if (!keyPassword.SequenceEqual(KeyPassword))
      {
        ErrorOpening = REASON_PASSWORD_WRONG;
        return;
      }

      ShowWords(WalletShown.DecryptWords(keyPassword));
      LabelsShown = [.. WalletShown.AddressesUsed.Where(address => address.IsLabelled()).OrderBy(address => address.Index).Select(address => new Numbered(address.Index + 1, address.Name))];
      IsPasswordAsked = false;
      return;
    }

    try
    {
      foreach (WalletKeys wallet in await Task.Run(() => WalletsStored.FindAll().ToList().Select(stored => new WalletKeys(WalletsStored, stored, keyPassword)).ToList()))
        Wallets.Add(wallet);
    }
    catch (AuthenticationTagMismatchException)
    {
      ErrorOpening = REASON_PASSWORD_WRONG;
      return;
    }

    KeyPassword = keyPassword;
    IsLocked = false;
    Selected = Wallets.FirstOrDefault(wallet => wallet.GetID() == StateStored.FindById(ID_WALLET_ACTIVE)?[NAME_FIELD_VALUE].AsInt32) ?? Wallets[^1];

    CloseFormOpening();
  }

  async Task AddWallet(byte[] keyPassword, byte[] salt)
  {
    ErrorOpening = null;

    string name = $"Wallet {Wallets.Count + 1}";
    WalletKeys wallet = await Task.Run(() => WalletKeys.Create(WalletsStored, name, Words, keyPassword, IsRestoring));

    if (Wallets.FirstOrDefault(walletKnown => walletKnown.OwnsAddress(wallet.Addresses[0])) is WalletKeys walletKnown)
    {
      ErrorOpening = $"These are the words of {walletKnown.Name}, which is already there.";
      return;
    }

    bool isResync = false;

    if (IsRestoring)
      try
      {
        JsonElement snapshotState = await Node.SendRequest("getSnapshotState", new Dictionary<string, object> { ["secondsAgeMax"] = 0, ["countTXsPool"] = 0, ["addresses"] = wallet.Addresses });
        isResync = !snapshotState.GetProperty("blockchains").GetProperty("Bitcoin").GetProperty("anchorer").GetProperty("isTracked").GetBoolean();

        if (isResync)
          await Node.SendRequest("trackAddresses", new Dictionary<string, object> { ["addresses"] = wallet.Addresses, ["isResync"] = true });

        wallet.IsTracked = true;
      }
      catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
      {
        ErrorOpening = exception is InvalidOperationException ? exception.Message : REASON_NODE_SILENT;
        return;
      }

    if (KeyPassword == null)
    {
      WalletsStored.DeleteAll();
      StateStored.Upsert(new BsonDocument { ["_id"] = ID_SALT, [NAME_FIELD_VALUE] = salt });
      KeyPassword = keyPassword;
      IsLocked = false;
    }

    wallet.Store();
    Wallets.Add(wallet);
    Selected = wallet;

    CloseFormOpening();

    if (isResync)
      await Task.Run(RestartNode);
  }
}
