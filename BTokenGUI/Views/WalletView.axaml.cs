using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using BTokenGUI.Models;
using BTokenGUI.ViewModels;

namespace BTokenGUI.Views;

public partial class WalletView : UserControl
{
  public WalletView()
  {
    InitializeComponent();

    ListWallets.AddHandler(PointerWheelChangedEvent, BlockWheel, RoutingStrategies.Tunnel);
  }

  void BlockWheel(object sender, PointerWheelEventArgs e)
  {
    e.Handled = ListWallets.IsFocused && !ListWallets.IsDropDownOpen;
  }

  async void BackupKeys(object sender, RoutedEventArgs e)
  {
    Wallet wallet = ((MainViewModel)DataContext).Wallet;

    IStorageFile file = await TopLevel.GetTopLevel(this).StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
    {
      Title = "Backup of all keys",
      SuggestedFileName = wallet.GetNameFileActive()
    });

    if (file != null)
      await wallet.WriteBackup(file);
  }

  async void ImportKeys(object sender, RoutedEventArgs e)
  {
    IReadOnlyList<IStorageFile> files = await TopLevel.GetTopLevel(this).StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
    {
      Title = "Import a backup of all keys",
      AllowMultiple = false
    });

    if (files.Count > 0)
      await ((MainViewModel)DataContext).Wallet.ImportBackup(files[0]);
  }
}
