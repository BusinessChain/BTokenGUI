using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.Models;

public abstract partial class FormCustomTokens : ObservableObject
{
  public record Offer(string IDCustomToken, string Address, long Amount, string Name, Logos.Logo Logo);

  public ObservableCollection<Offer> Offers { get; } = [];

  [ObservableProperty]
  public partial long? Fee { get; set; } = 0;

  [ObservableProperty]
  public partial string StateLast { get; set; }

  [ObservableProperty]
  public partial string WarningLink { get; set; }

  protected Wallet Wallet;


  protected FormCustomTokens(Wallet wallet)
  {
    Wallet = wallet;
  }

  internal virtual void ClearFields()
  {
    Fee = 0;
    StateLast = null;
  }

  internal async Task PickContract(IStorageProvider storageProvider)
  {
    IReadOnlyList<IStorageFile> files = await storageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
    {
      Title = "Choose the redemption contract",
      AllowMultiple = false
    });

    if (files.Count == 0)
      return;

    await using Stream stream = await files[0].OpenReadAsync();

    using MemoryStream streamContract = new();
    await stream.CopyToAsync(streamContract);
    byte[] contract = streamContract.ToArray();

    TakeContract(files[0].Name, Convert.ToHexString(SHA256.HashData(contract)), Logos.Find(contract));
  }

  protected abstract void TakeContract(string nameFile, string hashContract, Logos.Logo logo);

  internal static List<Offer> ReadOffers(JsonElement offersJSON, Logos logos)
  {
    return offersJSON.EnumerateArray()
      .Select(offerJSON => new Offer(
        offerJSON.GetProperty("iDCustomToken").GetString(),
        offerJSON.GetProperty("address").GetString(),
        offerJSON.GetProperty("amount").GetInt64(),
        offerJSON.TryGetProperty("name", out JsonElement name) ? name.GetString() : null,
        offerJSON.TryGetProperty("hashContract", out JsonElement hashContract) ? logos.Get(hashContract.GetString()) : null))
      .ToList();
  }

  protected abstract string GetAddressSource();

  protected async Task<string> SendCustomTokens(string iDCustomToken, string address, long amount)
  {
    if (amount <= 0)
      throw new InvalidOperationException("The amount has to be above zero.");

    string addressSource = GetAddressSource();
    long? fee = Fee;

    JsonElement receiver = await Node.SendRequest("getBalanceAccount", new Dictionary<string, object> { ["address"] = address });

    if (receiver.ValueKind == JsonValueKind.Null)
      throw new InvalidOperationException("The accounts synchronize. Send the custom tokens once they are synchronized.");

    bool isAccepted = receiver.GetProperty("customTokens").EnumerateArray().Any(customToken => customToken.GetProperty("iDCustomToken").GetString() == iDCustomToken && customToken.GetProperty("isConfirmed").GetBoolean());

    string state = await SendTX(isAccepted ? "createTXCustomTokenUnsigned" : "createTXCustomTokenOfferUnsigned", addressSource, fee, new Dictionary<string, object>
    {
      ["iDCustomToken"] = iDCustomToken,
      ["address"] = address,
      ["amount"] = amount
    });

    if (isAccepted)
      return state;

    string needBToken = receiver.GetProperty("balance").GetInt64() == 0 ? " The receiver needs BToken to accept them, but the receiver's address holds none." : "";

    return $"{state} The receiver has to accept the custom tokens first. Until then, your account pays the rent for them, and you can retract them.{needBToken}";
  }

  [RelayCommand]
  async Task Retract(Offer offer)
  {
    StateLast = await DescribeResult(() => SendTX("createTXCustomTokenOfferUnsigned", GetAddressSource(), Fee, new Dictionary<string, object>
    {
      ["iDCustomToken"] = offer.IDCustomToken,
      ["address"] = offer.Address,
      ["amount"] = 0
    }));
  }

  protected async Task<string> SendTX(string method, string addressSource, long? fee, Dictionary<string, object> parameters)
  {
    if (fee == null)
      throw new InvalidOperationException("Enter the fee first.");

    return $"Sent TX {await Wallet.SendTX(method, addressSource, fee.Value, parameters, [])}.";
  }

  protected static async Task<string> DescribeResult(Func<Task<string>> request)
  {
    try
    {
      return await request();
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidOperationException)
    {
      return exception.Message;
    }
  }
}
