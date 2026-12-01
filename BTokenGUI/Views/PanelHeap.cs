using Avalonia;
using Avalonia.Controls;

namespace BTokenGUI.Views;

public class PanelHeap : Panel
{
  const int COUNT_ROWS_HEAP = 5;

  public static readonly StyledProperty<bool> IsLyingProperty = AvaloniaProperty.Register<PanelHeap, bool>(nameof(IsLying));


  public bool IsLying
  {
    get { return GetValue(IsLyingProperty); }
    set { SetValue(IsLyingProperty, value); }
  }

  protected override Size MeasureOverride(Size availableSize)
  {
    foreach (Control child in Children)
      child.Measure(Size.Infinity);

    return new Size();
  }

  protected override Size ArrangeOverride(Size finalSize)
  {
    int row = 0;
    int column = 0;

    foreach (Control child in Children)
    {
      Size size = child.DesiredSize;

      if (IsLying)
      {
        child.ZIndex = -row;
        child.Arrange(new Rect(new Point(finalSize.Width - (row + 1) * size.Width, finalSize.Height / 2 + (column - row / 2.0 - 0.5) * size.Height), size));
      }
      else
        child.Arrange(new Rect(new Point(finalSize.Width / 2 + (column - row / 2.0 - 0.5) * size.Width, finalSize.Height - (row + 1) * size.Height), size));

      if (++column > row)
      {
        row = (row + 1) % COUNT_ROWS_HEAP;
        column = 0;
      }
    }

    return finalSize;
  }
}
