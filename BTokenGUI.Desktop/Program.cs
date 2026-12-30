using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using BTokenGUI.Models;

namespace BTokenGUI.Desktop;

sealed class Program
{
  const string NAME_CONSOLE_HOST = "ConsoleHost";
  const int MILLISECONDS_DELAY_SAVE_WINDOW = 300;
  const int PIXELS_WINDOW_REACHABLE = 30;

  static readonly string PathWindow = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BToken", "GUI", "window");
  static IDisposable TimerSaveWindow;
  static Process ProcessNode;

#if DEBUG
  const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;
  const int JOB_OBJECT_EXTENDED_LIMIT_INFORMATION_CLASS = 9;

  static IntPtr JobConsoleHost;

  [StructLayout(LayoutKind.Sequential)]
  struct JobObjectBasicLimitInformation
  {
    public long PerProcessUserTimeLimit;
    public long PerJobUserTimeLimit;
    public uint LimitFlags;
    public UIntPtr MinimumWorkingSetSize;
    public UIntPtr MaximumWorkingSetSize;
    public uint ActiveProcessLimit;
    public UIntPtr Affinity;
    public uint PriorityClass;
    public uint SchedulingClass;
  }

  [StructLayout(LayoutKind.Sequential)]
  struct IOCounters
  {
    public ulong ReadOperationCount;
    public ulong WriteOperationCount;
    public ulong OtherOperationCount;
    public ulong ReadTransferCount;
    public ulong WriteTransferCount;
    public ulong OtherTransferCount;
  }

  [StructLayout(LayoutKind.Sequential)]
  struct JobObjectExtendedLimitInformation
  {
    public JobObjectBasicLimitInformation BasicLimitInformation;
    public IOCounters IoInfo;
    public UIntPtr ProcessMemoryLimit;
    public UIntPtr JobMemoryLimit;
    public UIntPtr PeakProcessMemoryUsed;
    public UIntPtr PeakJobMemoryUsed;
  }

  [DllImport("kernel32.dll")]
  static extern IntPtr CreateJobObject(IntPtr jobAttributes, string name);

  [DllImport("kernel32.dll")]
  static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref JobObjectExtendedLimitInformation info, uint length);

  [DllImport("kernel32.dll")]
  static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
#endif


  [STAThread]
  public static void Main(string[] args)
  {
    StartConsoleHost();
    Wallet.RestartNode = RestartConsoleHost;
#if DEBUG
    Wallet.IsNodeEndingWithGUI = () => ProcessNode != null;
#endif

    BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, desktop => desktop.Startup += (_, _) =>
    {
      LoadWindow(desktop.MainWindow);
      desktop.MainWindow.PositionChanged += (_, _) => ScheduleSaveWindow(desktop.MainWindow);
      desktop.MainWindow.Resized += (_, _) => ScheduleSaveWindow(desktop.MainWindow);
    });

#if DEBUG
    ProcessNode?.Kill(true);
#endif
  }

  static void LoadWindow(Window window)
  {
    if (!File.Exists(PathWindow))
      return;

    Dictionary<string, double> values = JsonSerializer.Deserialize<Dictionary<string, double>>(File.ReadAllText(PathWindow));
    PixelPoint position = new((int)values["x"], (int)values["y"]);

    if (!window.Screens.All.Any(screen => screen.WorkingArea.Intersects(new PixelRect(
      position.X + PIXELS_WINDOW_REACHABLE,
      position.Y + PIXELS_WINDOW_REACHABLE,
      (int)(values["width"] * screen.Scaling) - 2 * PIXELS_WINDOW_REACHABLE,
      1))))
      return;

    window.Position = position;
    window.Width = values["width"];
    window.Height = values["height"];
  }

  static void ScheduleSaveWindow(Window window)
  {
    TimerSaveWindow?.Dispose();
    TimerSaveWindow = DispatcherTimer.RunOnce(() => SaveWindow(window), TimeSpan.FromMilliseconds(MILLISECONDS_DELAY_SAVE_WINDOW));
  }

  static void SaveWindow(Window window)
  {
    if (window.WindowState != WindowState.Normal)
      return;

    Directory.CreateDirectory(Path.GetDirectoryName(PathWindow));
    File.WriteAllText(PathWindow, JsonSerializer.Serialize(new Dictionary<string, double>
    {
      ["x"] = window.Position.X,
      ["y"] = window.Position.Y,
      ["width"] = window.ClientSize.Width,
      ["height"] = window.ClientSize.Height
    }));
  }

  static void RestartConsoleHost()
  {
    foreach (Process process in Process.GetProcessesByName(NAME_CONSOLE_HOST))
    {
      process.Kill(true);
      process.WaitForExit();
    }

    StartConsoleHost();
  }

  static void StartConsoleHost()
  {
    if (Process.GetProcessesByName(NAME_CONSOLE_HOST).Length > 0)
      return;

    string directoryNode = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BToken");
    Directory.CreateDirectory(directoryNode);

    ProcessNode = Process.Start(new ProcessStartInfo
    {
      FileName = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? NAME_CONSOLE_HOST + ".exe" : NAME_CONSOLE_HOST),
      WorkingDirectory = directoryNode,
      UseShellExecute = false,
      CreateNoWindow = true
    });

#if DEBUG
    if (OperatingSystem.IsWindows())
      BindToLifetimeOfGUI(ProcessNode);
#endif
  }

#if DEBUG
  static void BindToLifetimeOfGUI(Process consoleHost)
  {
    JobConsoleHost = CreateJobObject(IntPtr.Zero, null);

    JobObjectExtendedLimitInformation info = new();
    info.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;

    SetInformationJobObject(
      JobConsoleHost,
      JOB_OBJECT_EXTENDED_LIMIT_INFORMATION_CLASS,
      ref info,
      (uint)Marshal.SizeOf<JobObjectExtendedLimitInformation>());

    AssignProcessToJobObject(JobConsoleHost, consoleHost.Handle);
  }
#endif

  public static AppBuilder BuildAvaloniaApp()
  {
    return AppBuilder.Configure<App>()
      .UsePlatformDetect()
      .WithInterFont()
      .LogToTrace();
  }
}
