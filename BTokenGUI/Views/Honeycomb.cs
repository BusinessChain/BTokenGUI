using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace BTokenGUI.Views;

public class Honeycomb : Control
{
  const int COUNT_CELLS = 250;
  const double PITCH_CELLS = 3.2;
  const double WIDTH_WALLS = 0.5;
  const double RADIUS_HALOS = 3.2;
  const int DIGITS_DISTANCE = 6;

  public static readonly StyledProperty<int> CountCellsLitProperty = AvaloniaProperty.Register<Honeycomb, int>(nameof(CountCellsLit));

  static readonly Point[] CentersCells = CreateCentersCells();
  static readonly Geometry GeometryCell = CreateGeometryCell();
  static readonly IBrush BrushCellDark = new LinearGradientBrush
  {
    StartPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
    EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
    GradientStops = { new GradientStop(Color.Parse("#04060A"), 0), new GradientStop(Color.Parse("#1E232B"), 1) }
  };
  static readonly IBrush BrushCellLit = new SolidColorBrush(Color.Parse("#8AD6FF"));
  static readonly IPen PenCellLit = new Pen(new SolidColorBrush(Color.Parse("#2A8BE6")), 0.2);
  static readonly IBrush BrushHalo = new RadialGradientBrush
  {
    GradientStops = { new GradientStop(Color.Parse("#993AA6FF"), 0), new GradientStop(Color.Parse("#003AA6FF"), 1) }
  };


  static Honeycomb()
  {
    AffectsRender<Honeycomb>(CountCellsLitProperty);
  }

  public int CountCellsLit
  {
    get { return GetValue(CountCellsLitProperty); }
    set { SetValue(CountCellsLitProperty, value); }
  }

  static Point[] CreateCentersCells()
  {
    int extent = (int)Math.Sqrt(COUNT_CELLS);
    double pitchRows = PITCH_CELLS * Math.Sqrt(3) / 2;

    return Enumerable.Range(-extent, 2 * extent + 1)
      .SelectMany(row => Enumerable.Range(-extent, 2 * extent + 1).Select(column => new Point((column + (row & 1) / 2.0) * PITCH_CELLS, row * pitchRows)))
      .OrderBy(center => Math.Round(Math.Sqrt(center.X * center.X + center.Y * center.Y), DIGITS_DISTANCE))
      .ThenBy(center => Math.Atan2(center.Y, center.X))
      .Take(COUNT_CELLS)
      .ToArray();
  }

  static Geometry CreateGeometryCell()
  {
    double radius = (PITCH_CELLS - WIDTH_WALLS) / Math.Sqrt(3);
    StreamGeometry geometry = new();

    using (StreamGeometryContext context = geometry.Open())
    {
      for (int i = 0; i < 6; i++)
      {
        double angle = Math.PI / 6 + i * Math.PI / 3;
        Point corner = new(radius * Math.Cos(angle), radius * Math.Sin(angle));

        if (i == 0)
          context.BeginFigure(corner, true);
        else
          context.LineTo(corner);
      }

      context.EndFigure(true);
    }

    return geometry;
  }

  public override void Render(DrawingContext context)
  {
    int countCellsLit = Math.Min(CountCellsLit, COUNT_CELLS);
    Point center = new(Bounds.Width / 2, Bounds.Height / 2);

    for (int i = 0; i < countCellsLit; i++)
      context.DrawEllipse(BrushHalo, null, center + CentersCells[i], RADIUS_HALOS, RADIUS_HALOS);

    for (int i = 0; i < COUNT_CELLS; i++)
      using (context.PushTransform(Matrix.CreateTranslation(center + CentersCells[i])))
        if (i < countCellsLit)
          context.DrawGeometry(BrushCellLit, PenCellLit, GeometryCell);
        else
          context.DrawGeometry(BrushCellDark, null, GeometryCell);
  }
}
