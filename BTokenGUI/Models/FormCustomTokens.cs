using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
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
