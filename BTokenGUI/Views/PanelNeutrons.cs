using System;
using Avalonia;
using Avalonia.Controls;

namespace BTokenGUI.Views;

public class PanelNeutrons : Panel
{
  const double PITCH_MAX = 16;

  protected override Size MeasureOverride(Size availableSize)
  {
    foreach (Control child in Children)
      child.Measure(Size.Infinity);

    return new Size();
  }

  protected override Size ArrangeOverride(Size finalSize)
  {
    int count = Children.Count;
    double pitch = count > 1 ? Math.Min(PITCH_MAX, (finalSize.Height - PITCH_MAX) / (count - 1)) : 0;

    for (int i = 0; i < count; i++)
    {
      Size size = Children[i].DesiredSize;
      double yCenter = finalSize.Height / 2 + (i - (count - 1) / 2.0) * pitch;

      Children[i].Arrange(new Rect(new Point((finalSize.Width - size.Width) / 2, yCenter - size.Height / 2), size));
    }

    return finalSize;
  }
}
