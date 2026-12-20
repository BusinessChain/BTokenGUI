using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using BTokenGUI.Models;

namespace BTokenGUI.Views;

public partial class Flap
{
  const double LEFT_CHAMBER = LEFT_FUNCTION + 9;
  const double RIGHT_CHAMBER = RIGHT_FUNCTION - 9;
  const double TOP_CHAMBER = -HALF_HEIGHT_HOUSING + 14;
  const double BOTTOM_CHAMBER = HALF_HEIGHT_HOUSING - 10;
  const double BACK_CHAMBER = 3;
  const double DEPTH_PRESS = 11;
  const double RATIO_PRESS = 0.2857;
  const double RATIO_COIN = 0.4;
  const int COUNT_POINTS_PRESS = 64;
  const double RADIUS_ANVIL = 16.5;
  const double TOP_FOOT = BOTTOM_CHAMBER - 4;
  const double TOP_ANVIL = BOTTOM_CHAMBER - 11;
  const double RADIUS_COIN = 13.2;
  const double TOP_COIN = TOP_ANVIL - 2.2;
  const double WIDTH_RIM_COIN = 1.4;
  const double RADIUS_FIELD_COIN = RADIUS_COIN - WIDTH_RIM_COIN;
  const double RELIEF_COIN = 0.5;
  const double SCALE_LOGO = 0.565;
  const double HEIGHT_LOGO_B = 29.92;
  const double BOTTOM_STAMP = 5;
  const double TOP_STAMP = BOTTOM_STAMP - 9;
  const double RADIUS_RAM = 16.5;
  const double TOP_RAM = TOP_STAMP - 7;
  const double RADIUS_SPINDLE = 7;
  const double PITCH_SPINDLE = 2.6;
  const double SECONDS_LOWERING = 0.4;
  const double SECONDS_REST = 0.2;
  const double SECONDS_RAISING = 0.9;

  static readonly Point CenterLogo = new(14.15, 13.8);
  static readonly Geometry GeometryFieldCoin = new EllipseGeometry(new Rect(0, 0, 2 * RADIUS_FIELD_COIN, 2 * RADIUS_FIELD_COIN));
  static readonly Point CenterLogoB = new(13.909, 15.121);
  static readonly IBrush BrushSteelShaded = new SolidColorBrush(Color.Parse("#4A525C"));
  static readonly IBrush BrushReliefCoin = new SolidColorBrush(Color.Parse("#76808F"));
  static readonly IBrush BrushShadowAnvil = new SolidColorBrush(Colors.Black, 0.6);
  static readonly IBrush BrushMintTop = new LinearGradientBrush
  {
    StartPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
    EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
    GradientStops = { new GradientStop(Color.Parse("#A5ABB4"), 0), new GradientStop(Color.Parse("#5A6270"), 1) }
  };
  static readonly IBrush BrushMintSide = new LinearGradientBrush
  {
    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
    EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
    GradientStops = { new GradientStop(Color.Parse("#58616E"), 0), new GradientStop(Color.Parse("#3D434B"), 1) }
  };
  static readonly IBrush BrushMintFront = new LinearGradientBrush
  {
    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
    EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
    GradientStops = { new GradientStop(Color.Parse("#5A6270"), 0), new GradientStop(Color.Parse("#B9BEC4"), 0.7), new GradientStop(Color.Parse("#717986"), 1) }
  };
  static readonly IBrush BrushShadowCrown = new LinearGradientBrush
  {
    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
    EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
    GradientStops = { new GradientStop(Color.FromArgb(0xA0, 0, 0, 0), 0), new GradientStop(Color.FromArgb(0, 0, 0, 0), 1) }
  };
  static readonly IBrush BrushAnvil = new LinearGradientBrush
  {
    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
    EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
    GradientStops = { new GradientStop(Color.Parse("#14181E"), 0), new GradientStop(Color.Parse("#3C434D"), 0.35), new GradientStop(Color.Parse("#6B7686"), 0.7), new GradientStop(Color.Parse("#1E232B"), 1) }
  };
  static readonly IBrush BrushAnvilTop = new LinearGradientBrush
  {
    StartPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
    EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
    GradientStops = { new GradientStop(Color.Parse("#7C8796"), 0), new GradientStop(Color.Parse("#3C434D"), 1) }
  };
  static readonly IBrush BrushCoinEdge = new LinearGradientBrush
  {
    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
    EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
    GradientStops = { new GradientStop(Color.Parse("#6E7888"), 0), new GradientStop(Color.Parse("#AEB7C3"), 0.35), new GradientStop(Color.Parse("#F4F7FA"), 0.7), new GradientStop(Color.Parse("#8A94A3"), 1) }
  };
  static readonly IBrush BrushCoinTop = new LinearGradientBrush
  {
    StartPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
    EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
    GradientStops = { new GradientStop(Color.Parse("#FFFFFF"), 0.3), new GradientStop(Color.Parse("#B4BDC9"), 1) }
  };
  static readonly IBrush BrushCoinField = new LinearGradientBrush
  {
    StartPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
    EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
    GradientStops = { new GradientStop(Color.Parse("#6E7888"), 0), new GradientStop(Color.Parse("#8A94A3"), 0.5), new GradientStop(Color.Parse("#BCC5D0"), 0.68), new GradientStop(Color.Parse("#8A94A3"), 0.86) }
  };
  static readonly IBrush BrushLogoB = new LinearGradientBrush
  {
    StartPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
    EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
    GradientStops = { new GradientStop(Color.Parse("#BCC5D0"), 0), new GradientStop(Color.Parse("#E6ECF3"), 0.45), new GradientStop(Color.Parse("#FFFFFF"), 0.65), new GradientStop(Color.Parse("#DCE3EA"), 1) }
  };
  static readonly IPen PenShineMint = new Pen(new SolidColorBrush(Colors.White, 0.5), 0.4, lineCap: PenLineCap.Round);
  static readonly IPen PenShineCoin = new Pen(Brushes.White, 0.25, lineCap: PenLineCap.Round);

  async Task StrikeCoin(Mint.Coin coin, Task strikeEarlier)
  {
    await strikeEarlier;
    await MiningView.Animate(this, 0, SECONDS_LOWERING, new CubicEaseIn(), (LoweringStampProperty, [0, 1]));

    CoinShown = coin;

    await MiningView.Animate(this, SECONDS_REST, SECONDS_RAISING, new CubicEaseInOut(), (LoweringStampProperty, [1, 0]));
  }

  void DrawMint(DrawingContext context, double degrees)
  {
    Projection projection = CreateProjection(degrees, SLANT, 0, SLANT_HOUSING, SLANT_HOUSING);
    Projection projectionRound = projection with { SlantDepthX = 0 };
    bool isSeenFromAbove = SLANT_HOUSING * projection.Cos > projection.Sin;
    double lowering = LoweringStamp * (TOP_COIN - BOTTOM_STAMP);
    double topRam = TOP_RAM + lowering;

    Point P(double x, double y, double z)
    {
      return Project(x, y, z, projection);
    }

    Point R(double x, double y, double z, double ratio)
    {
      return P(CENTER_FUNCTION, y, DEPTH_PRESS) + (Project(x, 0, z * ratio / SLANT_HOUSING, projectionRound) - new Point(0, AXIS));
    }

    List<Point> Rectangle(double y, double yEnd, double z, double zEnd)
    {
      return [P(LEFT_CHAMBER, y, z), P(RIGHT_CHAMBER, y, z), P(RIGHT_CHAMBER, yEnd, zEnd), P(LEFT_CHAMBER, yEnd, zEnd)];
    }

    List<Point> Circle(double y, double radius, double ratio = RATIO_PRESS)
    {
      return [.. Enumerable.Range(0, COUNT_POINTS_PRESS)
        .Select(i => 2 * Math.PI * i / COUNT_POINTS_PRESS)
        .Select(angle => R(radius * Math.Cos(angle), y, radius * Math.Sin(angle), ratio))];
    }

    void DrawRound(double bottom, double radiusBottom, double top, double radiusTop, IBrush brush, IBrush brushTop, double ratioBottom = RATIO_PRESS, double ratioTop = RATIO_PRESS)
    {
      List<Point> circleBottom = Circle(bottom, radiusBottom, ratioBottom);
      List<Point> circleTop = Circle(top, radiusTop, ratioTop);

      context.DrawGeometry(brush, PenStrokeThin, CreatePolygon([Nozzle.FindHull(circleBottom.Concat(circleTop))]));
      context.DrawGeometry(isSeenFromAbove ? brushTop : BrushFrameBack, PenStrokeThin, CreatePolygon([isSeenFromAbove ? circleTop : circleBottom]));
    }

    void DrawCoin()
    {
      DrawRound(TOP_ANVIL, RADIUS_COIN, TOP_COIN, RADIUS_COIN, BrushCoinEdge, BrushCoinTop, RATIO_COIN, RATIO_COIN);

      if (!isSeenFromAbove)
        return;

      Geometry opening = CreatePolygon([Circle(TOP_COIN, RADIUS_FIELD_COIN, RATIO_COIN)]);
      Geometry field = CreatePolygon([Circle(TOP_COIN + RELIEF_COIN, RADIUS_FIELD_COIN, RATIO_COIN)]);

      using (context.PushGeometryClip(opening))
      {
        context.DrawGeometry(BrushReliefCoin, null, opening);
        context.DrawGeometry(BrushSteelShaded, null, field);

        using (context.PushGeometryClip(field))
        using (context.PushTransform(Matrix.CreateTranslation(-0.4, 0.2)))
        {
          context.DrawGeometry(BrushCoinField, null, field);

          if (CoinShown?.Logo is Logos.Logo logo)
            using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality }))
            using (context.PushTransform(Matrix.CreateTranslation(-RADIUS_FIELD_COIN, -RADIUS_FIELD_COIN) * CreateMatrixCoin(0)))
              context.DrawGeometry(new ImageBrush(logo.Picture), null, GeometryFieldCoin);
        }

        if (CoinShown == null)
        {
          DrawLogo(GeometryLogoB, BrushSteelShaded, 0, -0.4, 0.2);

          for (double height = 0; height < RELIEF_COIN; height += 0.1)
            DrawLogo(GeometryLogoB, BrushReliefCoin, height);

          DrawLogo(GeometryLogoB, Brushes.White, RELIEF_COIN, 0.1, -0.06);
          DrawLogo(GeometryLogoB, BrushLogoB, RELIEF_COIN);
          DrawLogo(GeometryLogoT, Brushes.Black, RELIEF_COIN);
        }
      }

      context.DrawGeometry(null, PenShineCoin, CreatePolyline([Circle(TOP_COIN, RADIUS_FIELD_COIN + 0.1, RATIO_COIN)[10..28]]));
    }

    Matrix CreateMatrixCoin(double height)
    {
      return CreateMatrix((x, z) => R(x, TOP_COIN + RELIEF_COIN - height, z, RATIO_COIN), 0, 0);
    }

    void DrawLogo(Geometry geometry, IBrush brush, double height, double dx = 0, double dy = 0)
    {
      using (context.PushTransform(Matrix.CreateTranslation(-CenterLogo) * Matrix.CreateScale(SCALE_LOGO, SCALE_LOGO) * CreateMatrixCoin(height) * Matrix.CreateTranslation(dx, dy)))
        context.DrawGeometry(brush, null, geometry);
    }

    void DrawRam()
    {
      DrawRound(TOP_STAMP + lowering, RADIUS_RAM, topRam, RADIUS_RAM, BrushMetal, BrushMetalTop);

      if (isSeenFromAbove)
        context.DrawGeometry(null, PenShineMint, CreatePolyline([Circle(topRam - 0.35, RADIUS_RAM - 0.6)[4..13]]));
    }

    void DrawSpindle()
    {
      List<List<Point>> threads = [];

      for (double y = topRam - PITCH_SPINDLE; y > TOP_CHAMBER; y -= PITCH_SPINDLE)
        threads.Add([.. Enumerable.Range(0, COUNT_POINTS_PRESS / 2 + 1).Select(i => Circle(y + PITCH_SPINDLE * i / COUNT_POINTS_PRESS, RADIUS_SPINDLE)[i])]);

      DrawRound(topRam, RADIUS_SPINDLE, TOP_CHAMBER, RADIUS_SPINDLE, BrushMetal, BrushMetalTop);
      context.DrawGeometry(null, PenStrokeDrum, CreatePolyline(threads));
    }

    void DrawChamber()
    {
      context.DrawGeometry(BrushHousing, null, CreatePolygon([Rectangle(TOP_CHAMBER, BOTTOM_CHAMBER, BACK_CHAMBER, BACK_CHAMBER)]));
      context.DrawGeometry(BrushSteelShaded, PenStrokeThin, CreatePolygon([[P(LEFT_CHAMBER, TOP_CHAMBER, DEPTH_HOUSING), P(LEFT_CHAMBER, TOP_CHAMBER, BACK_CHAMBER), P(LEFT_CHAMBER, BOTTOM_CHAMBER, BACK_CHAMBER), P(LEFT_CHAMBER, BOTTOM_CHAMBER, DEPTH_HOUSING)]]));

      double yShown = isSeenFromAbove ? BOTTOM_CHAMBER : TOP_CHAMBER;

      context.DrawGeometry(isSeenFromAbove ? BrushMintTop : BrushFrameBack, PenStrokeThin, CreatePolygon([Rectangle(yShown, yShown, BACK_CHAMBER, DEPTH_HOUSING)]));

      if (isSeenFromAbove)
      {
        Geometry shadowAnvil = CreatePolygon([Circle(BOTTOM_CHAMBER, RADIUS_ANVIL)]);

        using (context.PushTransform(Matrix.CreateTranslation(-3, 0.6)))
        using (context.PushEffect(new BlurEffect { Radius = 2 }, shadowAnvil.Bounds))
          context.DrawGeometry(BrushShadowAnvil, null, shadowAnvil);
      }

      List<Action> parts =
      [
        () => DrawRound(BOTTOM_CHAMBER, RADIUS_ANVIL, TOP_FOOT, RADIUS_ANVIL, BrushAnvil, BrushAnvilTop),
        () => DrawRound(TOP_FOOT, RADIUS_ANVIL - 0.8, TOP_ANVIL, RADIUS_ANVIL - 2, BrushAnvil, BrushAnvilTop, ratioTop: RATIO_COIN),
        DrawCoin,
        () => DrawRound(BOTTOM_STAMP + lowering, RADIUS_COIN, TOP_STAMP + lowering, RADIUS_COIN, BrushMetal, BrushMetalTop, RATIO_PRESS + LoweringStamp * (RATIO_COIN - RATIO_PRESS)),
        DrawRam,
        DrawSpindle
      ];

      if (!isSeenFromAbove)
        parts.Reverse();

      parts.ForEach(drawPart => drawPart());

      context.DrawGeometry(BrushShadowCrown, null, CreatePolygon([Rectangle(TOP_CHAMBER, TOP_CHAMBER + 10, DEPTH_HOUSING, DEPTH_HOUSING)]));
    }

    DrawHousing(context, degrees, projection, BrushMintTop, BrushMintSide, () =>
    {
      List<Point> opening = Rectangle(TOP_CHAMBER, BOTTOM_CHAMBER, DEPTH_HOUSING, DEPTH_HOUSING);

      using (context.PushGeometryClip(CreatePolygon([opening])))
        DrawChamber();

      context.DrawGeometry(BrushMintFront, PenStrokeHousing, CreatePolygon([[P(LEFT_FUNCTION, -HALF_HEIGHT_HOUSING, DEPTH_HOUSING), P(RIGHT_FUNCTION, -HALF_HEIGHT_HOUSING, DEPTH_HOUSING), P(RIGHT_FUNCTION, HALF_HEIGHT_HOUSING, DEPTH_HOUSING), P(LEFT_FUNCTION, HALF_HEIGHT_HOUSING, DEPTH_HOUSING)], opening], FillRule.EvenOdd));
      context.DrawGeometry(null, PenShineMint, CreatePolyline([[P(LEFT_CHAMBER - 0.3, BOTTOM_CHAMBER + 0.3, DEPTH_HOUSING), P(RIGHT_CHAMBER + 0.3, BOTTOM_CHAMBER + 0.3, DEPTH_HOUSING), P(RIGHT_CHAMBER + 0.3, TOP_CHAMBER - 0.3, DEPTH_HOUSING)]]));
    });
  }
}
