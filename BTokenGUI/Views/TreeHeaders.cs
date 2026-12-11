using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using BTokenGUI.Models;

namespace BTokenGUI.Views;

public class TreeHeaders : Control
{
  const double WIDTH_BLOCK = 24;
  const double HEIGHT_HEADER = 8;
  const double HEIGHT_BODY = 24;
  const double SPACING_COLUMNS = 16;
  const double SPACING_ROWS = 14;
  const double PITCH_COLUMNS = WIDTH_BLOCK + SPACING_COLUMNS;
  const double PITCH_ROWS = HEIGHT_HEADER + HEIGHT_BODY + SPACING_ROWS;
  const double HEIGHT_LABELS = 16;
  const double SIZE_FONT_LABELS = 9;
  const double OPACITY_BODY = 0.58;

  public static readonly StyledProperty<IReadOnlyList<Blockchain.Block>> HeadersProperty = AvaloniaProperty.Register<TreeHeaders, IReadOnlyList<Blockchain.Block>>(nameof(Headers));

  static readonly IBrush BrushBitcoin = new SolidColorBrush(Color.Parse("#F7931A"));
  static readonly IBrush BrushLabels = new SolidColorBrush(Color.Parse("#9AA3AC"));
  static readonly IPen PenLinks = new Pen(new SolidColorBrush(Color.Parse("#6E7888")), 1.5, lineJoin: PenLineJoin.Round);

  Dictionary<Blockchain.Block, Point> Positions = [];


  static TreeHeaders()
  {
    AffectsMeasure<TreeHeaders>(HeadersProperty);
    AffectsRender<TreeHeaders>(HeadersProperty);
  }

  public IReadOnlyList<Blockchain.Block> Headers
  {
    get { return GetValue(HeadersProperty); }
    set { SetValue(HeadersProperty, value); }
  }

  protected override Size MeasureOverride(Size availableSize)
  {
    Positions.Clear();

    if (Headers == null || Headers.Count == 0)
      return new Size();

    int heightMin = Headers.Min(header => header.Height);
    Dictionary<Blockchain.Block, int> rows = [];
    List<int> heightsLastOfRows = [];

    foreach (Blockchain.Block header in Headers)
    {
      int row;

      if (header.BlockPrevious != null && heightsLastOfRows[rows[header.BlockPrevious]] == header.BlockPrevious.Height)
        row = rows[header.BlockPrevious];
      else
      {
        row = header.BlockPrevious == null ? 0 : rows[header.BlockPrevious] + 1;

        while (row < heightsLastOfRows.Count && heightsLastOfRows[row] >= header.Height - 1)
          row += 1;

        if (row == heightsLastOfRows.Count)
          heightsLastOfRows.Add(header.Height);
      }

      heightsLastOfRows[row] = header.Height;
      rows[header] = row;
      Positions[header] = new Point(SPACING_COLUMNS / 2 + (header.Height - heightMin) * PITCH_COLUMNS, HEIGHT_LABELS + row * PITCH_ROWS);
    }

    return new Size(
      (Headers.Max(header => header.Height) - heightMin + 1) * PITCH_COLUMNS,
      HEIGHT_LABELS + heightsLastOfRows.Count * PITCH_ROWS - SPACING_ROWS);
  }

  public override void Render(DrawingContext context)
  {
    foreach ((Blockchain.Block header, Point position) in Positions.DistinctBy(entry => entry.Key.Height))
    {
      FormattedText label = new(header.Height.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, SIZE_FONT_LABELS, BrushLabels);
      context.DrawText(label, new Point(position.X + (WIDTH_BLOCK - label.Width) / 2, 0));
    }

    StreamGeometry links = new();

    using (StreamGeometryContext geometry = links.Open())
      foreach ((Blockchain.Block header, Point position) in Positions.Where(entry => entry.Key.BlockPrevious != null))
      {
        Point positionPrevious = Positions[header.BlockPrevious];
        double xBend = positionPrevious.X + WIDTH_BLOCK + SPACING_COLUMNS / 2;

        geometry.BeginFigure(new Point(positionPrevious.X + WIDTH_BLOCK, positionPrevious.Y + HEIGHT_HEADER / 2), false);
        geometry.LineTo(new Point(xBend, positionPrevious.Y + HEIGHT_HEADER / 2));
        geometry.LineTo(new Point(xBend, position.Y + HEIGHT_HEADER / 2));
        geometry.LineTo(new Point(position.X, position.Y + HEIGHT_HEADER / 2));
        geometry.EndFigure(false);
      }

    context.DrawGeometry(null, PenLinks, links);

    foreach ((Blockchain.Block header, Point position) in Positions)
    {
      IBrush brush = header.BrushPair ?? BrushBitcoin;

      if (header.HasBody)
        using (context.PushOpacity(OPACITY_BODY))
          context.DrawRectangle(brush, null, new Rect(position.X, position.Y + HEIGHT_HEADER, WIDTH_BLOCK, HEIGHT_BODY));

      context.DrawRectangle(brush, null, new Rect(position.X, position.Y, WIDTH_BLOCK, HEIGHT_HEADER));
    }
  }
}
