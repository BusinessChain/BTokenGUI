using System;
using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Gms.Extensions;
using Android.OS;
using Avalonia.Android;
using BTokenGUI.Models;
using Xamarin.Google.MLKit.Vision.Barcode.Common;
using Xamarin.Google.MLKit.Vision.CodeScanner;

namespace BTokenGUI.Android;

[Activity(
  Label = "BToken",
  Theme = "@style/BTokenTheme",
  MainLauncher = true,
  ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public class MainActivity : AvaloniaMainActivity
{
  protected override void OnCreate(Bundle savedInstanceState)
  {
    Wallet.ScanCode = async () =>
    {
      try
      {
        Barcode barcode = await GmsBarcodeScanning
          .GetClient(this, new GmsBarcodeScannerOptions.Builder().SetBarcodeFormats(Barcode.FormatQrCode).Build())
          .StartScan()
          .AsAsync<Barcode>();

        return barcode?.RawValue;
      }
      catch (Exception)
      {
        return null;
      }
    };

    Wallet.RestartNode = () =>
    {
      StartActivity(Intent.MakeRestartActivityTask(ComponentName));
      Process.KillProcess(Process.MyPid());
    };

    Wallet.ReportPaymentWaiting = isPaymentWaiting => NodeService.ShowPaymentWaiting(this, isPaymentWaiting);

    base.OnCreate(savedInstanceState);

    if (OperatingSystem.IsAndroidVersionAtLeast(33) && CheckSelfPermission(Manifest.Permission.PostNotifications) != Permission.Granted)
      RequestPermissions([Manifest.Permission.PostNotifications], 0);

    StartForegroundService(new Intent(this, typeof(NodeService)));
  }

  protected override void OnDestroy()
  {
    base.OnDestroy();

    Content = null;
  }
}
