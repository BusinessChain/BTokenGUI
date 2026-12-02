using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace BTokenGUI.Views;

public class PlotLuck : Control
{
  const double LOG_LUCK_BOTTOM_MAX = -1;
  const double PADDING_TOP = 4;
  const double THICKNESS_CURVE = 1.5;
  const double THICKNESS_BASELINE = 0.5;

  static readonly IPen PenBaseline = new Pen(new SolidColorBrush(Color.Parse("#6E7888")), THICKNESS_BASELINE);

  public static readonly StyledProperty<List<(DateTime Time, double Luck)>> LucksProperty = AvaloniaProperty.Register<PlotLuck, List<(DateTime Time, double Luck)>>(nameof(Lucks));


  static PlotLuck()
  {
    AffectsRender<PlotLuck>(LucksProperty);
  }

  public List<(DateTime Time, double Luck)> Lucks
  {
    get { return GetValue(LucksProperty); }
    set { SetValue(LucksProperty, value); }
  }

  public override void Render(DrawingContext context)
  {
    if (Lucks == null || Lucks.Count == 0)
      return;

    DateTime timeStart = Lucks[0].Time;
    double secondsSpan = Math.Max(1, (Lucks[^1].Time - timeStart).TotalSeconds);
    double logLuckBottom = Math.Min(LOG_LUCK_BOTTOM_MAX, Lucks.Min(sample => Math.Log10(sample.Luck)));
    double yBaseline = Bounds.Height - THICKNESS_BASELINE / 2;
    List<Point> pointsCurve = [];

    foreach ((DateTime time, double luck) in Lucks)
    {
      double x = Bounds.Width * (time - timeStart).TotalSeconds / secondsSpan;

      if (pointsCurve.Count > 0)
        pointsCurve.Add(new Point(x, pointsCurve[^1].Y));

      pointsCurve.Add(new Point(x, yBaseline - (yBaseline - PADDING_TOP) * (1 - Math.Log10(luck) / logLuckBottom)));
    }

    pointsCurve.Add(new Point(Bounds.Width, pointsCurve[^1].Y));

    Color colorAccent = (Color)this.FindResource(ActualThemeVariant, "SystemAccentColor");
    IBrush brushFill = new LinearGradientBrush
    {
      StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
      EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
      GradientStops =
      {
        new GradientStop(Color.FromArgb(0x80, colorAccent.R, colorAccent.G, colorAccent.B), 0),
        new GradientStop(Color.FromArgb(0x10, colorAccent.R, colorAccent.G, colorAccent.B), 1)
      }
    };

    context.DrawGeometry(brushFill, null, CreateGeometry(pointsCurve.Prepend(new Point(0, yBaseline)).Append(new Point(Bounds.Width, yBaseline)), true));
    context.DrawGeometry(null, new Pen(new SolidColorBrush(colorAccent), THICKNESS_CURVE, lineJoin: PenLineJoin.Round), CreateGeometry(pointsCurve, false));
    context.DrawLine(PenBaseline, new Point(0, yBaseline), new Point(Bounds.Width, yBaseline));
  }

  static StreamGeometry CreateGeometry(IEnumerable<Point> points, bool isClosed)
  {
    StreamGeometry geometry = new();

    using StreamGeometryContext contextGeometry = geometry.Open();

    contextGeometry.BeginFigure(points.First(), isClosed);

    foreach (Point point in points.Skip(1))
      contextGeometry.LineTo(point);

    contextGeometry.EndFigure(isClosed);

    return geometry;
  }
}
