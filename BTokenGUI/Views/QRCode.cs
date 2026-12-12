using System.Collections;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using QRCoder;

namespace BTokenGUI.Views;

public class QRCode : Control
{
  public static readonly StyledProperty<string> TextProperty = AvaloniaProperty.Register<QRCode, string>(nameof(Text));

  public string Text
  {
    get { return GetValue(TextProperty); }
    set { SetValue(TextProperty, value); }
  }

  List<BitArray> Modules;


  static QRCode()
  {
    AffectsRender<QRCode>(TextProperty);
  }

  protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
  {
    base.OnPropertyChanged(change);

    if (change.Property == TextProperty)
      Modules = string.IsNullOrEmpty(Text) ? null : new QRCodeGenerator().CreateQrCode(Text, QRCodeGenerator.ECCLevel.M).ModuleMatrix;
  }

  public override void Render(DrawingContext context)
  {
    double size = System.Math.Min(Bounds.Width, Bounds.Height);

    context.FillRectangle(Brushes.White, new Rect(0, 0, size, size));

    if (Modules == null)
      return;

    double sizeModule = size / Modules.Count;

    for (int row = 0; row < Modules.Count; row++)
      for (int column = 0; column < Modules[row].Count; column++)
        if (Modules[row][column])
          context.FillRectangle(Brushes.Black, new Rect(column * sizeModule, row * sizeModule, sizeModule, sizeModule));
  }
}
