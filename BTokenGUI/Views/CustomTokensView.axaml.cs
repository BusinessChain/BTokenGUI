using Avalonia.Controls;
using Avalonia.Interactivity;
using BTokenGUI.Models;

namespace BTokenGUI.Views;

public partial class CustomTokensView : UserControl
{
  public CustomTokensView()
  {
    InitializeComponent();
  }

  async void CheckContract(object sender, RoutedEventArgs e)
  {
    await ((FormCustomTokens)DataContext).PickContract(TopLevel.GetTopLevel(this).StorageProvider);
  }

  void KeepUnfolded(object sender, RoutedEventArgs e)
  {
    e.Handled = true;
  }
}
