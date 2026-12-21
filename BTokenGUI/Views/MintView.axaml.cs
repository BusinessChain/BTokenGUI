using Avalonia.Controls;
using Avalonia.Interactivity;

namespace BTokenGUI.Views;

public partial class MintView : UserControl
{
  public MintView()
  {
    InitializeComponent();
  }

  void KeepUnfolded(object sender, RoutedEventArgs e)
  {
    e.Handled = true;
  }
}
