using Avalonia.Controls;
using Avalonia.Input;
using BTokenGUI.Models;
using BTokenGUI.ViewModels;

namespace BTokenGUI.Views;

public partial class WalletView : UserControl
{
  WalletKeys SelectedBefore;


  public WalletView()
  {
    InitializeComponent();
  }

  void RememberSelected(object sender, PointerPressedEventArgs e)
  {
    SelectedBefore = ((MainViewModel)DataContext).Wallet.Selected;
  }

  void ToggleUnfolded(object sender, PointerReleasedEventArgs e)
  {
    WalletKeys wallet = (WalletKeys)((Control)sender).DataContext;

    if (wallet == SelectedBefore && e.InitialPressMouseButton == MouseButton.Left)
      wallet.IsUnfolded = !wallet.IsUnfolded;
  }

  void StoreLabel(object sender, KeyEventArgs e)
  {
    if (e.Key == Key.Enter)
      TopLevel.GetTopLevel(this).FocusManager.Focus(null);
  }
}
