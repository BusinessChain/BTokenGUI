using Avalonia.Controls;
using Avalonia.Interactivity;
using BTokenGUI.Models;

namespace BTokenGUI.Views;

public partial class CustomTokensIssuedView : UserControl
{
  public CustomTokensIssuedView()
  {
    InitializeComponent();
  }

  async void ChooseContract(object sender, RoutedEventArgs e)
  {
    await ((FormCustomTokens)DataContext).PickContract(TopLevel.GetTopLevel(this).StorageProvider);
  }
}
