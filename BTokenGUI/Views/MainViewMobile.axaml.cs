using Avalonia;
using Avalonia.Controls;
using BTokenGUI.ViewModels;

namespace BTokenGUI.Views;

public partial class MainViewMobile : UserControl
{
  public MainViewMobile()
  {
    InitializeComponent();
  }

  protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
  {
    base.OnDetachedFromVisualTree(e);

    ((MainViewModel)DataContext).IsEnded = true;
  }
}
