using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using BTokenGUI.Models;
using BTokenGUI.ViewModels;
using BTokenGUI.Views;

namespace BTokenGUI;

public partial class App : Application
{
  public override void Initialize()
  {
    AvaloniaXamlLoader.Load(this);
#if DEBUG
    this.AttachDeveloperTools();
#endif
  }

  public override void OnFrameworkInitializationCompleted()
  {
    if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
    {
      desktop.MainWindow = new MainWindow { DataContext = new MainViewModel() };
    }
    else if (ApplicationLifetime is IActivityApplicationLifetime activity)
    {
      activity.MainViewFactory = () => new MainViewMobile { DataContext = new MainViewModel() };
    }

    base.OnFrameworkInitializationCompleted();
  }

  void OpenFlyoutBlock(object sender, EventArgs e)
  {
    _ = ((Blockchain.Block)((Flyout)sender).Target.DataContext).Open();
  }
}
