using Avalonia;
using Avalonia.Controls;

namespace BTokenGUI.Views;

public partial class RailView : UserControl
{
  bool IsScrolledToNewest = true;


  public RailView()
  {
    InitializeComponent();
  }

  void KeepNewestHeadersInView(object sender, ScrollChangedEventArgs e)
  {
    ScrollViewer scrollViewer = (ScrollViewer)sender;

    if (e.ExtentDelta.X == 0 && e.ViewportDelta.X == 0)
      IsScrolledToNewest = scrollViewer.Offset.X >= scrollViewer.Extent.Width - scrollViewer.Viewport.Width - 1;
    else if (IsScrolledToNewest)
      scrollViewer.Offset = new Vector(scrollViewer.Extent.Width - scrollViewer.Viewport.Width, scrollViewer.Offset.Y);
  }
}
