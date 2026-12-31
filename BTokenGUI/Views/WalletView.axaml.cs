using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using BTokenGUI.ViewModels;

namespace BTokenGUI.Views;

public partial class WalletView : UserControl
{
  public WalletView()
  {
    InitializeComponent();
  }

  void LeaveChooser(object sender, EventArgs e)
  {
    TopLevel.GetTopLevel(this).FocusManager.Focus(null);
  }

  void StoreLabel(object sender, KeyEventArgs e)
  {
    if (e.Key == Key.Enter)
      TopLevel.GetTopLevel((Visual)sender).FocusManager.Focus(null);
  }

  void StoreColor(object sender, EventArgs e)
  {
    ((MainViewModel)DataContext).Wallet.Selected.StoreColor();
  }

  void StoreUnit(object sender, RoutedEventArgs e)
  {
    (DataContext as MainViewModel)?.Wallet.Selected?.StoreUnit(((ToggleSwitch)sender).IsChecked == true);
  }

  void OpenBackup(object sender, RoutedEventArgs e)
  {
    ButtonSettings.Flyout.Hide();
    ((MainViewModel)DataContext).Wallet.OpenFormBackupCommand.Execute(null);
  }
}
