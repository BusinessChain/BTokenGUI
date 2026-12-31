using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Runtime;
using BTokenCore;

namespace BTokenGUI.Android;

[Register("com.btoken.gui.NodeService")]
public class NodeService : Service
{
  const int ID_NOTIFICATION = 1;
  const string ID_CHANNEL = "node";
  const int SECONDS_INTERVAL_POLL_PAYMENT = 10;
  const string ACTION_STOP = "stop";
  const string TAG_WAKE_LOCK = "BToken:node";

  static Task TaskNode;
  static PowerManager.WakeLock WakeLock;
  static bool IsPaymentWaiting;


  public override IBinder OnBind(Intent intent)
  {
    return null;
  }

  public override StartCommandResult OnStartCommand(Intent intent, StartCommandFlags flags, int startId)
  {
    if (intent.Action == ACTION_STOP)
    {
      StopForeground(StopForegroundFlags.Remove);
      StopSelf();

      foreach (ActivityManager.AppTask task in ActivityManager.FromContext(this).AppTasks)
        task.FinishAndRemoveTask();

      global::Android.OS.Process.KillProcess(global::Android.OS.Process.MyPid());
    }

    NotificationManager.FromContext(this).CreateNotificationChannel(new NotificationChannel(ID_CHANNEL, "BToken node", NotificationImportance.Low));

    StartForeground(ID_NOTIFICATION, CreateNotification(this));

    TaskNode ??= Task.Run(RunNode);

    return StartCommandResult.NotSticky;
  }

  static Notification CreateNotification(Context context)
  {
    return new Notification.Builder(context, ID_CHANNEL)
      .SetContentTitle(IsPaymentWaiting ? "Bitcoin payment on its way, do not stop" : "BToken node running")
      .SetSmallIcon(Resource.Drawable.btoken_logo)
      .SetOngoing(true)
      .SetContentIntent(PendingIntent.GetActivity(context, 0, context.PackageManager.GetLaunchIntentForPackage(context.PackageName).SetPackage(null), PendingIntentFlags.Immutable))
      .AddAction(new Notification.Action.Builder((Icon)null, "Stop", PendingIntent.GetService(context, 0, new Intent(context, typeof(NodeService)).SetAction(ACTION_STOP), PendingIntentFlags.Immutable)).Build())
      .SetDeleteIntent(PendingIntent.GetService(context, 0, new Intent(context, typeof(NodeService)), PendingIntentFlags.Immutable))
      .Build();
  }

  async Task RunNode()
  {
    WakeLock = PowerManager.FromContext(this).NewWakeLock(WakeLockFlags.Partial, TAG_WAKE_LOCK);
    WakeLock.Acquire();

    Directory.SetCurrentDirectory(FilesDir.AbsolutePath);

    Node node = new(new CommunicationTCP());

    await node.Start();

    Models.Node.Respond = node.Respond;

    await PollPaymentWaiting();
  }

  async Task PollPaymentWaiting()
  {
    while (true)
    {
      try
      {
        JsonElement atomicSwaps = await Models.Node.SendRequest("getAtomicSwaps", null);

        if (atomicSwaps.ValueKind == JsonValueKind.Array
          && atomicSwaps.EnumerateArray().Any(atomicSwap => atomicSwap.GetProperty("isPaymentSent").GetBoolean()) != IsPaymentWaiting)
        {
          IsPaymentWaiting = !IsPaymentWaiting;
          NotificationManager.FromContext(this).Notify(ID_NOTIFICATION, CreateNotification(this));
        }
      }
      catch (Exception)
      { }

      await Task.Delay(TimeSpan.FromSeconds(SECONDS_INTERVAL_POLL_PAYMENT));
    }
  }
}
