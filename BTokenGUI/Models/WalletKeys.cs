using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using BTokenSigner;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LiteDB;

namespace BTokenGUI.Models;

public partial class WalletKeys : ObservableObject
{
  [ObservableProperty]
  public partial string Label { get; set; }

  [ObservableProperty]
  public partial string Name { get; private set; }

  [ObservableProperty]
  public partial string NameShort { get; private set; }

  [ObservableProperty]
  public partial List<AddressUsed> AddressesUsed { get; private set; } = [];

  [ObservableProperty]
  public partial AddressUsed AddressSelected { get; set; }

  [ObservableProperty]
  public partial Color Color { get; set; }

  [ObservableProperty]
  public partial Look Look { get; private set; }

  [ObservableProperty]
  public partial Bitmap Image { get; private set; }

  [ObservableProperty]
  public partial string ErrorImage { get; set; }

  internal List<string> Addresses { get; }

  internal int IndexDerivationNext { get; private set; }

  internal bool IsTracked { get; set; }

  string KeyPrivate;
  byte[] ChainCode;
  Dictionary<string, int> IndexesAddress;
  ILiteCollection<BsonDocument> WalletsStored;
  ILiteCollection<BsonDocument> ImagesStored;
  BsonDocument Stored;

  internal const string PREFIX_NAME = "Wallet ";
  const string NAME_FIELD_NAME = "name";
  const string NAME_FIELD_NONCE = "nonce";
  const string NAME_FIELD_WORDS_ENCRYPTED = "wordsEncrypted";
  const string NAME_FIELD_TAG = "tag";
  const string NAME_FIELD_INDEX_DERIVATION_NEXT = "indexDerivationNext";
  const string NAME_FIELD_ADDRESSES = "addresses";
  const string NAME_FIELD_LABEL = "label";
  const string NAME_FIELD_LABELS = "labels";
  const string NAME_FIELD_COLOR = "color";
  const string NAME_FIELD_IS_BSAT = "isBsat";
  const string NAME_FIELD_IS_SEARCH_PENDING = "isSearchPending";
  const string NAME_FIELD_FILE = "file";
  const int COUNT_ADDRESSES = 2048;
  const int LENGTH_NONCE = 12;
  const int LENGTH_TAG = 16;


  internal WalletKeys(ILiteCollection<BsonDocument> walletsStored, ILiteCollection<BsonDocument> imagesStored, BsonDocument stored)
  {
    WalletsStored = walletsStored;
    ImagesStored = imagesStored;
    Stored = stored;
    Label = stored[NAME_FIELD_LABEL].AsString;
    ShowName();
    IndexDerivationNext = stored[NAME_FIELD_INDEX_DERIVATION_NEXT].AsInt32;

    if (!stored.ContainsKey(NAME_FIELD_LABELS))
      stored[NAME_FIELD_LABELS] = new BsonDocument();

    Addresses = [.. stored[NAME_FIELD_ADDRESSES].AsArray.Select(address => address.AsString)];
    Color = stored[NAME_FIELD_COLOR].IsNull ? Look.ChooseColor(Addresses[0]) : Color.Parse(stored[NAME_FIELD_COLOR].AsString);
    IndexesAddress = Addresses.Index().ToDictionary(address => address.Item, address => address.Index);
  }

  internal static WalletKeys Create(ILiteCollection<BsonDocument> walletsStored, ILiteCollection<BsonDocument> imagesStored, string name, string words, byte[] keyPassword, bool isRestored)
  {
    byte[] nonce = RandomNumberGenerator.GetBytes(LENGTH_NONCE);
    byte[] wordsEncrypted = new byte[words.Length];
    byte[] tag = new byte[LENGTH_TAG];

    using AesGcm cipher = new(keyPassword, LENGTH_TAG);
    cipher.Encrypt(nonce, Encoding.ASCII.GetBytes(words), wordsEncrypted, tag);

    (string keyPrivate, byte[] chainCode) = TwelveWords.DeriveKeys(words);

    BsonDocument stored = new()
    {
      [NAME_FIELD_NAME] = name,
      [NAME_FIELD_NONCE] = nonce,
      [NAME_FIELD_WORDS_ENCRYPTED] = wordsEncrypted,
      [NAME_FIELD_TAG] = tag,
      [NAME_FIELD_INDEX_DERIVATION_NEXT] = 1,
      [NAME_FIELD_ADDRESSES] = new BsonArray(Enumerable.Range(0, COUNT_ADDRESSES).AsParallel().AsOrdered()
        .Select(index => new BsonValue(DeriveAddress(chainCode, keyPrivate, index))))
    };

    if (isRestored)
      stored[NAME_FIELD_IS_SEARCH_PENDING] = true;

    return new(walletsStored, imagesStored, stored) { KeyPrivate = keyPrivate, ChainCode = chainCode };
  }

  static string DeriveAddress(byte[] chainCode, string keyPrivate, int index)
  {
    return Crypto.ComputeHash160(Crypto.GetKeyPublic(Crypto.DeriveKeyPrivateChild(chainCode, keyPrivate, (uint)index))).BinaryToBase58Check();
  }

  internal static string ChooseWords(List<Color> colorsTaken)
  {
    string words = TwelveWords.Choose();

    if (Look.Palette.Except(colorsTaken).Any())
      while (colorsTaken.Contains(ChooseColor(words)))
        words = TwelveWords.Choose();

    return words;
  }

  static Color ChooseColor(string words)
  {
    (string keyPrivate, byte[] chainCode) = TwelveWords.DeriveKeys(words);

    return Look.ChooseColor(DeriveAddress(chainCode, keyPrivate, 0));
  }

  internal void Unlock(byte[] keyPassword)
  {
    (KeyPrivate, ChainCode) = TwelveWords.DeriveKeys(DecryptWords(keyPassword));
  }

  internal string DecryptWords(byte[] keyPassword)
  {
    byte[] words = new byte[Stored[NAME_FIELD_WORDS_ENCRYPTED].AsBinary.Length];

    using AesGcm cipher = new(keyPassword, LENGTH_TAG);
    cipher.Decrypt(Stored[NAME_FIELD_NONCE].AsBinary, Stored[NAME_FIELD_WORDS_ENCRYPTED].AsBinary, Stored[NAME_FIELD_TAG].AsBinary, words);

    return Encoding.ASCII.GetString(words);
  }

  internal void Store()
  {
    WalletsStored.Insert(Stored);
  }

  internal int GetID()
  {
    return Stored["_id"].AsInt32;
  }

  void ShowName()
  {
    string nameDefault = Stored[NAME_FIELD_NAME].AsString;

    Name = ChooseName(Label, nameDefault);
    NameShort = ChooseName(Label, nameDefault[PREFIX_NAME.Length..]);
  }

  static string ChooseName(string label, string nameDefault)
  {
    return string.IsNullOrWhiteSpace(label) ? nameDefault : label.Trim();
  }

  bool TryStore(BsonDocument document, string nameField, BsonValue value)
  {
    if (document[nameField] == value)
      return false;

    document[nameField] = value;
    WalletsStored.Update(Stored);

    return true;
  }

  partial void OnLabelChanged(string value)
  {
    ShowName();
    TryStore(Stored, NAME_FIELD_LABEL, ChooseName(value, null));
  }

  partial void OnColorChanged(Color value)
  {
    Look = new(value);
  }

  internal bool IsBsat()
  {
    return Stored[NAME_FIELD_IS_BSAT] == true;
  }

  internal void StoreUnit(bool isBsat)
  {
    TryStore(Stored, NAME_FIELD_IS_BSAT, isBsat);
  }

  internal void StoreColor()
  {
    TryStore(Stored, NAME_FIELD_COLOR, Color == Look.ChooseColor(Addresses[0]) ? BsonValue.Null : Color.ToString());
  }

  internal async Task LoadImage()
  {
    Image = await Task.Run(() => ImagesStored.FindById(GetID()) is BsonDocument image ? new Bitmap(new MemoryStream(image[NAME_FIELD_FILE].AsBinary)) : null);
  }

  [RelayCommand]
  async Task ChooseImage(IStorageProvider storageProvider)
  {
    ErrorImage = null;

    try
    {
      IReadOnlyList<IStorageFile> files = await storageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
      {
        Title = "Choose the background image",
        AllowMultiple = false,
        FileTypeFilter = [new("PNG or JPEG image") { Patterns = ["*.png", "*.jpg", "*.jpeg"], MimeTypes = ["image/png", "image/jpeg"] }]
      });

      if (files.Count == 0)
        return;

      await using Stream stream = await files[0].OpenReadAsync();
      byte[] file = await Task.Run(() => Images.Reduce(stream));

      ImagesStored.Upsert(new BsonDocument { ["_id"] = GetID(), [NAME_FIELD_FILE] = file });
      await LoadImage();
    }
    catch (Exception exception)
    {
      ErrorImage = exception is InvalidOperationException ? exception.Message : Images.REASON_UNREADABLE;
    }
  }

  [RelayCommand]
  void RemoveImage()
  {
    ImagesStored.Delete(GetID());
    Image = null;
    ErrorImage = null;
  }

  partial void OnAddressSelectedChanged(AddressUsed oldValue, AddressUsed newValue)
  {
    if (newValue == null)
      Dispatcher.UIThread.Post(() => AddressSelected ??= oldValue);
  }

  internal void ShowAddresses()
  {
    List<AddressUsed> addressesUsed = [.. Enumerable.Range(0, IndexDerivationNext)
      .Select(index => AddressesUsed.FirstOrDefault(address => address.Index == index) ?? new AddressUsed(this, index))
      .OrderBy(address => address.Index == 0 ? 0 : address.IsLabelled() ? 1 : 2)
      .ThenBy(address => address.IsLabelled() ? address.Name : null, StringComparer.CurrentCultureIgnoreCase)
      .ThenBy(address => address.Index)];

    if (AddressesUsed.Count == 0)
      AddressSelected = addressesUsed[0];

    if (!addressesUsed.SequenceEqual(AddressesUsed))
      AddressesUsed = addressesUsed;
  }

  [RelayCommand]
  void AddAddress()
  {
    UseAddress(Addresses[IndexDerivationNext]);
    ShowAddresses();
    AddressSelected = AddressesUsed.First(address => address.Index == IndexDerivationNext - 1);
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
