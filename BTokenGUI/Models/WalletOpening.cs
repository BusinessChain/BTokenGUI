using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteDB;

namespace BTokenGUI.Models;

public partial class Wallet
{
  public record Numbered(int Number, string Text);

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
  public partial bool IsPasswordForgotten { get; set; }

  [ObservableProperty]
  public partial bool IsPasswordChosen { get; set; }

  [ObservableProperty]
  public partial string ReasonPasswordAsked { get; set; }

  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(OpenCommand))]
  public partial string Password { get; set; }

  [ObservableProperty]
  public partial string ErrorOpening { get; set; }

  byte[] KeyPassword;
  TaskCompletionSource<bool> PasswordEntered;
  bool IsPasswordAskedForPayment;

  const string REASON_PASSWORD_WRONG = "The password is wrong.";
  const string ID_SALT = "salt";
  const int COUNT_ITERATIONS_PASSWORD = 600_000;
  const int LENGTH_KEY_PASSWORD = 32;
  const int LENGTH_SALT = 16;


  internal void LoadWallets()
  {
    foreach (BsonDocument stored in WalletsStored.FindAll())
      Wallets.Add(new WalletKeys(WalletsStored, ImagesStored, stored));

    foreach (WalletKeys wallet in Wallets)
      _ = wallet.LoadImage();

    Selected = FindWallet(ID_WALLET_ACTIVE) ?? Wallets.LastOrDefault();
  }

  bool IsLocked()
  {
    return Wallets.Count > 0 && KeyPassword == null;
  }

  internal async Task<bool> AskPassword()
  {
    if (!IsLocked())
      return true;

    OpenFormPassword();
    PasswordEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);

    return await PasswordEntered.Task;
  }

  void AskPasswordForPayment(string reason)
  {
    if (IsPasswordAskedForPayment || IsFormOpeningOpen)
      return;

    OpenFormPassword();
    ReasonPasswordAsked = reason;
    IsPasswordAskedForPayment = true;
  }

  void OpenFormPassword()
  {
    CloseFormOpening();

    IsFormOpeningOpen = true;
    IsPasswordAsked = true;
  }

  [RelayCommand]
  async Task OpenFormCreation()
  {
    List<Color> colorsTaken = [.. Wallets.Select(wallet => wallet.Color)];
    string words = await Task.Run(() => WalletKeys.ChooseWords(colorsTaken));

    if (IsFormOpeningOpen)
      return;

    Words = words;
    ShowWords(Words);
    IsFormOpeningOpen = true;
    IsAdding = true;
  }

  void ShowWords(string words)
  {
    WordsShown = [.. words.Split(' ').Select((text, index) => new Numbered(index + 1, text))];
  }

  [RelayCommand]
  void ForgetPassword()
  {
    OpenFormRestoration();
    IsPasswordForgotten = true;
  }

  [RelayCommand]
  void OpenFormRestoration()
  {
    CloseFormOpening();

    IsFormOpeningOpen = true;
    IsAdding = true;
    IsRestoring = true;
  }

  [RelayCommand]
  void OpenFormBackup()
  {
    OpenFormPassword();
    WalletShown = Selected;
  }

  [RelayCommand]
  void CloseFormOpening()
  {
    IsFormOpeningOpen = false;
    IsAdding = false;
    IsRestoring = false;
    IsPasswordAsked = false;
    IsPasswordForgotten = false;
    IsPasswordChosen = false;
    ReasonPasswordAsked = null;
    WalletShown = null;
    WordsShown = null;
    LabelsShown = null;
    WordsEntered = null;
    Words = null;
    Password = null;
    ErrorOpening = null;
    PasswordEntered?.TrySetResult(false);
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
    IsPasswordChosen = IsPasswordForgotten || Wallets.Count == 0;

    if (IsPasswordChosen || IsLocked())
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
    ErrorOpening = null;

    string password = Password;
    byte[] salt = IsPasswordChosen ? RandomNumberGenerator.GetBytes(LENGTH_SALT) : StateStored.FindById(ID_SALT)[NAME_FIELD_VALUE].AsBinary;
    byte[] keyPassword = await Task.Run(() => Rfc2898DeriveBytes.Pbkdf2(password, salt, COUNT_ITERATIONS_PASSWORD, HashAlgorithmName.SHA256, LENGTH_KEY_PASSWORD));

    if (IsPasswordChosen)
    {
      await AddWallet(keyPassword, salt);
      return;
    }

    List<WalletKeys> wallets = [.. Wallets];

    try
    {
      await Task.Run(() => wallets.ForEach(wallet => wallet.Unlock(keyPassword)));
    }
    catch (AuthenticationTagMismatchException)
    {
      ErrorOpening = REASON_PASSWORD_WRONG;
      return;
    }

    KeyPassword = keyPassword;

    if (IsAdding)
    {
      await AddWallet(keyPassword, null);
      return;
    }

    if (WalletShown != null)
    {
      ShowWords(WalletShown.DecryptWords(keyPassword));
      LabelsShown = [.. WalletShown.AddressesUsed.Where(address => address.IsLabelled()).OrderBy(address => address.Index).Select(address => new Numbered(address.Index + 1, address.Name))];
      IsPasswordAsked = false;
      return;
    }

    PasswordEntered?.TrySetResult(true);
    CloseFormOpening();
  }

  async Task AddWallet(byte[] keyPassword, byte[] salt)
  {
    ErrorOpening = null;

    string name = $"{WalletKeys.PREFIX_NAME}{(IsPasswordForgotten ? 1 : Wallets.Count + 1)}";
    WalletKeys wallet = await Task.Run(() => WalletKeys.Create(WalletsStored, ImagesStored, name, Words, keyPassword, IsRestoring));

    if (!IsPasswordForgotten && Wallets.FirstOrDefault(walletKnown => walletKnown.OwnsAddress(wallet.Addresses[0])) is WalletKeys walletKnown)
    {
      ErrorOpening = $"These are the words of {walletKnown.Name}, which is already there.";
      IsPasswordAsked = false;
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

    if (salt != null)
    {
      WalletsStored.DeleteAll();
      ImagesStored.DeleteAll();
      Wallets.Clear();
      StateStored.Delete(ID_WALLET_MINING);
      StateStored.Delete(ID_WALLET_CONNECTIONS);
      StateStored.Upsert(new BsonDocument { ["_id"] = ID_SALT, [NAME_FIELD_VALUE] = salt });
      KeyPassword = keyPassword;
    }

    wallet.Store();
    Wallets.Add(wallet);
    Selected = wallet;

    CloseFormOpening();

    if (isResync)
      await Task.Run(RestartNode);
  }
}
