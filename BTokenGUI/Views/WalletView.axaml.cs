using System;
using Avalonia.Controls;
using Avalonia.Input;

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
      TopLevel.GetTopLevel(this).FocusManager.Focus(null);
  }
}
