using Avalonia.Controls;
using Avalonia.Interactivity;
using BTokenGUI.ViewModels;

namespace BTokenGUI.Views;

public partial class MintView : UserControl
{
  public MintView()
  {
    InitializeComponent();
  }

  async void ChooseContract(object sender, RoutedEventArgs e)
  {
    await ((MainViewModel)DataContext).Mint.PickContract(TopLevel.GetTopLevel(this).StorageProvider);
  }

  void KeepUnfolded(object sender, RoutedEventArgs e)
  {
    e.Handled = true;
  }
}
