using System.IO;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Runtime;
using BTokenCore;

namespace BTokenGUI.Android;

[Register("com.btoken.gui.NodeService")]
public class NodeService : Service
{
  const int ID_NOTIFICATION = 1;
  const string ID_CHANNEL = "node";

  static Task TaskNode;
  static bool IsPaymentWaiting;


  public override IBinder OnBind(Intent intent)
  {
    return null;
  }

  public override StartCommandResult OnStartCommand(Intent intent, StartCommandFlags flags, int startId)
  {
    NotificationManager.FromContext(this).CreateNotificationChannel(new NotificationChannel(ID_CHANNEL, "BToken node", NotificationImportance.Low));

    StartForeground(ID_NOTIFICATION, CreateNotification(this));

    TaskNode ??= Task.Run(RunNode);

    return StartCommandResult.NotSticky;
  }

  static Notification CreateNotification(Context context)
  {
    return new Notification.Builder(context, ID_CHANNEL)
      .SetContentTitle(IsPaymentWaiting ? "Bitcoin payment on its way, do not close" : "BToken node running")
      .SetSmallIcon(global::Android.Resource.Drawable.StatNotifySync)
      .SetOngoing(true)
      .Build();
  }

  internal static void ShowPaymentWaiting(Context context, bool isPaymentWaiting)
  {
    IsPaymentWaiting = isPaymentWaiting;
    NotificationManager.FromContext(context).Notify(ID_NOTIFICATION, CreateNotification(context));
  }

  public override void OnTaskRemoved(Intent rootIntent)
  {
    StopForeground(StopForegroundFlags.Remove);
    StopSelf();
    global::Android.OS.Process.KillProcess(global::Android.OS.Process.MyPid());
  }

  async Task RunNode()
  {
    Directory.SetCurrentDirectory(FilesDir.AbsolutePath);

    Node node = new(new CommunicationTCP());

    await node.Start();

    Models.Node.Respond = node.Respond;
  }
}
