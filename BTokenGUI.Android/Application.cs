using System.Net.Http;
using Android.App;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;
using BTokenGUI.Models;

namespace BTokenGUI.Android;

[Application]
public class Application : AvaloniaAndroidApplication<App>
{
  protected Application(nint javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
  {
  }

  protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
  {
    Node.Respond = _ => throw new HttpRequestException(Wallet.REASON_NODE_SILENT);

    return base.CustomizeAppBuilder(builder).WithInterFont();
  }
}
