using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BTokenGUI.Models;

public abstract partial class FormCustomTokens : ObservableObject
{
  [ObservableProperty]
  public partial long Fee { get; set; }

  [ObservableProperty]
  public partial string StateLast { get; set; }

  protected Wallet Wallet;


  protected FormCustomTokens(Wallet wallet)
  {
    Wallet = wallet;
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

    TakeContract(files[0].Name, Convert.ToHexString(await SHA256.HashDataAsync(stream)));
  }

  protected abstract void TakeContract(string nameFile, string hashContract);

  protected async Task<string> SendTX(string method, string addressSource, long fee, Dictionary<string, object> parameters)
  {
    return $"Sent TX {await Wallet.SendTX(method, addressSource, fee, parameters, [])}.";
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
