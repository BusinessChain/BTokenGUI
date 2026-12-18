using System;
using System.Collections.Generic;
using System.Linq;
using Vector2 = System.Numerics.Vector2;
using Vector3 = System.Numerics.Vector3;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace BTokenGUI.Views;

public class Nozzle : Control
{
  static readonly Vector3 AxisScreenX = new(0.866f, 0, -0.5f);
  static readonly Vector3 AxisScreenY = new(0.1f, 1, 0.17f);
  static readonly Vector3 TowardViewer = Vector3.Normalize(Vector3.Cross(AxisScreenX, AxisScreenY));
  static readonly Vector3 TowardLight = Vector3.Normalize(0.7f * AxisScreenX - AxisScreenY - 0.3f * TowardViewer);

  const double SCALE_BLOCK = 0.7;
  const int COUNT_POINTS_CIRCLE = 40;
  const int COUNT_FINS = 14;
  const float RADIUS_CORNER_HOUSING = 1.5f;
  const float HEIGHT_PLATE = 0.6f;
  const float RADIUS_LUG = 1.3f;
  const float HEIGHT_LUGS = 1.3f;
  const float RADIUS_HOLE = 0.6f;
  const float RADIUS_RING_BASE = 4.8f;
  const float RADIUS_RING_TOP = 4.4f;
  const float HEIGHT_RING = 3.2f;
  const float RADIUS_SEAM = 3.3f;
  const float HEIGHT_BALL = 4.4f;
  const float RADIUS_BALL = 3.4f;
  const float RADIUS_NECK = 1.9f;
  const float DISTANCE_NECK = 3.9f;
  const float RADIUS_BODY = 4.75f;
  const float DISTANCE_BODY = 8.52f;
  const float DISTANCE_CONE = 12.12f;
  const float RADIUS_MOUTH = 3.75f;
  const float DISTANCE_MOUTH = 15.72f;
  const float DISTANCE_BOX = 10.28f;
  const float DISTANCE_MOUTH_BOX = 12.98f;
  const float SCALE_SHAFT_BLOCK = 0.7f;
  const float HALF_HEIGHT_BOX = 3.5f;
  const float HALF_WIDTH_BOX = 3f;
  const float INSET_WINDOW = 1.4f;
  const int COUNT_SEGMENTS_NECK = 8;
  const float DISTANCE_STEM = 2f;
  const int COUNT_LAYERS_STEM = 16;

  static readonly Vector2[] ProfileNeck = [new(DISTANCE_BODY, RADIUS_BODY), new(6.66f, 3.35f), new(4.68f, RADIUS_NECK), new(DISTANCE_NECK, RADIUS_NECK)];
  static readonly Vector2[] CentersLug = [new(4.3f, 4.3f), new(-4.3f, 4.3f), new(-4.3f, -4.3f), new(4.3f, -4.3f)];
  static readonly Vector3 CenterBall = HEIGHT_BALL * Vector3.UnitZ;

  static readonly Color[] ColorsHousing = [Color.Parse("#23282F"), Color.Parse("#2C323A"), Color.Parse("#3A414B"), Color.Parse("#2C323A")];
  static readonly Color[] ColorsHousingWall = [Color.Parse("#121519"), Color.Parse("#1A1E24"), Color.Parse("#2E343C"), Color.Parse("#1A1E24")];
  static readonly Color[] ColorsZinc = [Color.Parse("#5C646E"), Color.Parse("#8A939C"), Color.Parse("#C6CDD4"), Color.Parse("#7A838D")];
  static readonly Color[] ColorsMouth = [Color.Parse("#15191E"), Color.Parse("#3C434C"), Color.Parse("#8C96A3"), Color.Parse("#2A3038")];
  static readonly Color ColorFaceDark = Color.Parse("#3A414B");
  static readonly Color ColorFaceBright = Color.Parse("#E6ECF3");
  static readonly IPen PenEdge = new Pen(new SolidColorBrush(Color.Parse("#1E232B")), 0.2);
  static readonly IPen PenFin = new Pen(new SolidColorBrush(Color.Parse("#0E1116"), 0.7), 0.25);
  static readonly IPen PenRim = new Pen(new SolidColorBrush(Color.Parse("#0A0C0F")), 0.35);
  static readonly IPen PenRimInner = new Pen(new SolidColorBrush(Color.Parse("#C9D1DC"), 0.5), 0.2);
  static readonly IBrush BrushOpening = new SolidColorBrush(Color.Parse("#05070A"));
  static readonly IBrush BrushWindow = new SolidColorBrush(Color.Parse("#15191E"));
  static readonly IBrush BrushSteel = new SolidColorBrush(Color.Parse("#AEB7C2"));

  public static readonly StyledProperty<double> AimXProperty = AvaloniaProperty.Register<Nozzle, double>(nameof(AimX));
  public static readonly StyledProperty<double> AimYProperty = AvaloniaProperty.Register<Nozzle, double>(nameof(AimY));
  public static readonly StyledProperty<double> AimZProperty = AvaloniaProperty.Register<Nozzle, double>(nameof(AimZ), 1);
  public static readonly StyledProperty<bool> IsLitProperty = AvaloniaProperty.Register<Nozzle, bool>(nameof(IsLit));
  public static readonly StyledProperty<bool> IsBlockProperty = AvaloniaProperty.Register<Nozzle, bool>(nameof(IsBlock));
  public static readonly StyledProperty<bool> IsShadowProperty = AvaloniaProperty.Register<Nozzle, bool>(nameof(IsShadow));
  public static readonly StyledProperty<double> TurnProperty = AvaloniaProperty.Register<Nozzle, double>(nameof(Turn));
  public static readonly StyledProperty<IBrush> BrushLitProperty = AvaloniaProperty.Register<Nozzle, IBrush>(nameof(BrushLit));

  Vector3 axisX = AxisScreenX;
  Vector3 axisY = AxisScreenY;
  Vector3 towardViewer = TowardViewer;
  Vector3 towardLight = TowardLight;
  IBrush brushGlow;
  IBrush brushShine;
  IPen penLit;


  static Nozzle()
  {
    AffectsRender<Nozzle>(AimXProperty, AimYProperty, AimZProperty, IsLitProperty, IsBlockProperty, IsShadowProperty, BrushLitProperty);
  }

  public double AimX
  {
    get { return GetValue(AimXProperty); }
    set { SetValue(AimXProperty, value); }
  }

  public double AimY
  {
    get { return GetValue(AimYProperty); }
    set { SetValue(AimYProperty, value); }
  }

  public double AimZ
  {
    get { return GetValue(AimZProperty); }
    set { SetValue(AimZProperty, value); }
  }

  public bool IsLit
  {
    get { return GetValue(IsLitProperty); }
    set { SetValue(IsLitProperty, value); }
  }

  public bool IsBlock
  {
    get { return GetValue(IsBlockProperty); }
    set { SetValue(IsBlockProperty, value); }
  }

  public bool IsShadow
  {
    get { return GetValue(IsShadowProperty); }
    set { SetValue(IsShadowProperty, value); }
  }

  public double Turn
  {
    get { return GetValue(TurnProperty); }
    set { SetValue(TurnProperty, value); }
  }

  public IBrush BrushLit
  {
    get { return GetValue(BrushLitProperty); }
    set { SetValue(BrushLitProperty, value); }
  }

  protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
  {
    base.OnPropertyChanged(change);

    if (change.Property == BrushLitProperty)
    {
      Color color = ((ISolidColorBrush)BrushLit).Color;
      HsvColor hsv = color.ToHsv();

      brushGlow = new SolidColorBrush(color, 0.55);
      brushShine = new SolidColorBrush(HsvColor.ToRgb(hsv.H, hsv.S * 0.6, hsv.V));
      penLit = new Pen(BrushLit, 0.15);
    }

    if (change.Property != TurnProperty)
      return;

    System.Numerics.Matrix4x4 rotation = System.Numerics.Matrix4x4.CreateRotationY((float)(Turn * Math.PI / 180));

    axisX = Vector3.TransformNormal(AxisScreenX, rotation);
    axisY = Vector3.TransformNormal(AxisScreenY, rotation);
    towardViewer = Vector3.TransformNormal(TowardViewer, rotation);
    towardLight = Vector3.TransformNormal(TowardLight, rotation);
  }

  public double Aim(Vector? offsetPeer)
  {
    Vector3 aim = Vector3.UnitZ;
    double lengthBeam = 0;

    if (offsetPeer is Vector offset)
    {
      Vector toPeer = offset - Project(CenterBall);
      Vector3 across = Vector3.Normalize((float)toPeer.X * Vector3.Cross(axisY, towardViewer) + (float)toPeer.Y * Vector3.Cross(towardViewer, axisX));

      aim = Vector3.Normalize(towardViewer.Z * towardViewer + across.Z * across);
      lengthBeam = toPeer.Length - ((Vector)Project((IsBlock ? DISTANCE_MOUTH_BOX : DISTANCE_MOUTH) * aim)).Length;
    }

    IsLit = offsetPeer != null;
    AimX = aim.X;
    AimY = aim.Y;
    AimZ = aim.Z;

    return lengthBeam;
  }

  public (Point Center, Vector Direction) GetMouth()
  {
    Vector3 aim = GetAim();

    return (Project(CenterBall + (IsBlock ? DISTANCE_MOUTH_BOX : DISTANCE_MOUTH) * aim), Project(CenterBall + aim) - Project(CenterBall));
  }

  Vector3 GetAim()
  {
    return Vector3.Normalize(new Vector3((float)AimX, (float)AimY, (float)AimZ));
  }

  Point Project(Vector3 point)
  {
    double scale = IsBlock ? SCALE_BLOCK : 1;

    return new Point(Vector3.Dot(axisX, point) * scale, Vector3.Dot(axisY, point) * scale);
  }

  static (Vector3 U, Vector3 V) FindBasis(Vector3 axis)
  {
    Vector3 up = -Vector3.UnitY - Vector3.Dot(-Vector3.UnitY, axis) * axis;
    Vector3 u = up.LengthSquared() < 1e-6f ? Vector3.UnitX : Vector3.Normalize(up);

    return (u, Vector3.Cross(axis, u));
  }

  List<Point> ProjectCircle(Vector3 center, Vector3 axis, float radius)
  {
    (Vector3 u, Vector3 v) = FindBasis(axis);

    return Enumerable.Range(0, COUNT_POINTS_CIRCLE)
      .Select(i => 2 * MathF.PI * i / COUNT_POINTS_CIRCLE)
      .Select(angle => Project(center + radius * (MathF.Cos(angle) * u + MathF.Sin(angle) * v)))
      .ToList();
  }

  static Geometry CreatePolygon(params IList<Point>[] polygons)
  {
    StreamGeometry geometry = new();

    using (StreamGeometryContext context = geometry.Open())
    {
      context.SetFillRule(FillRule.NonZero);

      foreach (IList<Point> points in polygons)
      {
        context.BeginFigure(points[0], true);

        foreach (Point point in points.Skip(1))
          context.LineTo(point);

        context.EndFigure(true);
      }
    }

    return geometry;
  }

  internal static List<Point> FindHull(IEnumerable<Point> points)
  {
    List<Point> sorted = points.OrderBy(point => point.X).ThenBy(point => point.Y).ToList();
    List<Point> hull = [];

    foreach (IEnumerable<Point> pass in new[] { sorted, sorted.AsEnumerable().Reverse() })
    {
      int countStart = hull.Count;

      foreach (Point point in pass)
      {
        while (hull.Count >= countStart + 2 && Cross(hull[^2], hull[^1], point) <= 0)
          hull.RemoveAt(hull.Count - 1);

        hull.Add(point);
      }

      hull.RemoveAt(hull.Count - 1);
    }

    return hull;
  }

  static double Cross(Point origin, Point a, Point b)
  {
    return (a.X - origin.X) * (b.Y - origin.Y) - (a.Y - origin.Y) * (b.X - origin.X);
  }

  IBrush CreateBrushAcross(Vector3 start, Vector3 end, float radius, Color[] colors)
  {
    if (IsShadow)
      return Brushes.Black;

    Point pointStart = Project(start);
    Vector along = Project(end) - pointStart;
    Vector across = along.Length < 1e-3 ? new Vector(1, -1) : new Vector(-along.Y, along.X);

    if (across.X - across.Y < 0)
      across = -across;

    across = across / across.Length * radius * (IsBlock ? SCALE_BLOCK : 1);

    Point middle = pointStart + along / 2;

    return new LinearGradientBrush
    {
      StartPoint = new RelativePoint(middle - across, RelativeUnit.Absolute),
      EndPoint = new RelativePoint(middle + across, RelativeUnit.Absolute),
      GradientStops =
      {
        new GradientStop(colors[0], 0),
        new GradientStop(colors[1], 0.35),
        new GradientStop(colors[2], 0.7),
        new GradientStop(colors[3], 1)
      }
    };
  }

  IBrush CreateBrushFace(Vector3 normal)
  {
    if (IsShadow)
      return Brushes.Black;

    double light = Math.Max(0, Vector3.Dot(normal, towardLight));

    return new SolidColorBrush(new Color(
      255,
      (byte)(ColorFaceDark.R + (ColorFaceBright.R - ColorFaceDark.R) * light),
      (byte)(ColorFaceDark.G + (ColorFaceBright.G - ColorFaceDark.G) * light),
      (byte)(ColorFaceDark.B + (ColorFaceBright.B - ColorFaceDark.B) * light)));
  }

  void DrawFrustum(DrawingContext context, Vector3 start, float radiusStart, Vector3 end, float radiusEnd, Vector3 axis, Color[] colors)
  {
    List<Point> hull = FindHull(ProjectCircle(start, axis, radiusStart).Concat(ProjectCircle(end, axis, radiusEnd)));

    context.DrawGeometry(CreateBrushAcross(start, end, Math.Max(radiusStart, radiusEnd), colors), IsShadow ? null : PenEdge, CreatePolygon(hull));
  }

  void DrawHousingPart(DrawingContext context, Vector2[] centers, float radiusBottom, float radiusTop, float heightBottom, float heightTop)
  {
    Vector2 middle = centers.Aggregate((sum, center) => sum + center) / centers.Length;
    float extent = centers.Max(center => Vector2.Distance(center, middle)) + radiusBottom;
    Vector3 bottom = new(middle, heightBottom);
    Vector3 top = new(middle, heightTop);

    List<Point> Outline(float height, float radius)
    {
      return centers.SelectMany(center => ProjectCircle(new Vector3(center, height), Vector3.UnitZ, radius)).ToList();
    }

    List<Point> outlineTop = FindHull(Outline(heightTop, radiusTop));

    context.DrawGeometry(CreateBrushAcross(bottom, top, extent, ColorsHousingWall), IsShadow ? null : PenEdge, CreatePolygon(FindHull(Outline(heightBottom, radiusBottom).Concat(outlineTop))));
    context.DrawGeometry(CreateBrushAcross(bottom, top, extent, ColorsHousing), IsShadow ? null : PenEdge, CreatePolygon(outlineTop));
  }

  void DrawDisk(DrawingContext context, Vector3 center, Vector3 axis, float radius, IBrush brush, IPen pen)
  {
    context.DrawGeometry(IsShadow ? Brushes.Black : brush, IsShadow ? null : pen, CreatePolygon(ProjectCircle(center, axis, radius)));
  }

  IBrush CreateBrushBall(Vector3 center)
  {
    Point point = Project(center);
    double radius = RADIUS_BALL * (IsBlock ? SCALE_BLOCK : 1);

    return IsShadow ? Brushes.Black : new RadialGradientBrush
    {
      Center = new RelativePoint(point.X + 0.2 * radius, point.Y - 0.4 * radius, RelativeUnit.Absolute),
      GradientOrigin = new RelativePoint(point.X + 0.36 * radius, point.Y - 0.56 * radius, RelativeUnit.Absolute),
      RadiusX = new RelativeScalar(1.3 * radius, RelativeUnit.Absolute),
      RadiusY = new RelativeScalar(1.3 * radius, RelativeUnit.Absolute),
      GradientStops =
      {
        new GradientStop(Color.Parse("#F4F7FA"), 0),
        new GradientStop(Color.Parse("#C9D1DC"), 0.25),
        new GradientStop(Color.Parse("#6B7686"), 0.7),
        new GradientStop(Color.Parse("#2A303A"), 1)
      }
    };
  }

  void DrawBall(DrawingContext context, Vector3 center)
  {
    double radius = RADIUS_BALL * (IsBlock ? SCALE_BLOCK : 1);

    context.DrawEllipse(CreateBrushBall(center), IsShadow ? null : PenEdge, Project(center), radius, radius);
  }

  void DrawBox(DrawingContext context, Vector3 center, Vector3 aim)
  {
    (Vector3 u, Vector3 v) = FindBasis(aim);

    Vector3 Corner(float distance, float signU, float signV, float inset)
    {
      return center + distance * aim + signU * (HALF_HEIGHT_BOX - inset) * u + signV * (HALF_WIDTH_BOX - inset) * v;
    }

    List<Point> Quad(float distance, float inset)
    {
      return [Project(Corner(distance, 1, 1, inset)), Project(Corner(distance, 1, -1, inset)), Project(Corner(distance, -1, -1, inset)), Project(Corner(distance, -1, 1, inset))];
    }

    foreach ((Vector3 normal, float signU, float signV) in new[] { (u, 1f, 0f), (-u, -1f, 0f), (v, 0f, 1f), (-v, 0f, -1f) })
      if (Vector3.Dot(normal, towardViewer) > 0)
      {
        List<Point> corners = signU != 0
          ? [Project(Corner(DISTANCE_BOX, signU, 1, 0)), Project(Corner(DISTANCE_MOUTH_BOX, signU, 1, 0)), Project(Corner(DISTANCE_MOUTH_BOX, signU, -1, 0)), Project(Corner(DISTANCE_BOX, signU, -1, 0))]
          : [Project(Corner(DISTANCE_BOX, 1, signV, 0)), Project(Corner(DISTANCE_MOUTH_BOX, 1, signV, 0)), Project(Corner(DISTANCE_MOUTH_BOX, -1, signV, 0)), Project(Corner(DISTANCE_BOX, -1, signV, 0))];

        context.DrawGeometry(CreateBrushFace(normal), IsShadow ? null : PenEdge, CreatePolygon(corners));
      }

    if (Vector3.Dot(aim, towardViewer) <= 0)
      return;

    context.DrawGeometry(IsShadow ? Brushes.Black : BrushSteel, IsShadow ? null : PenEdge, CreatePolygon(Quad(DISTANCE_MOUTH_BOX, 0)));

    if (IsShadow)
      return;

    if (IsLit)
      context.DrawGeometry(brushGlow, null, CreatePolygon(Quad(DISTANCE_MOUTH_BOX, INSET_WINDOW / 2)));

    context.DrawGeometry(IsLit ? brushShine : BrushWindow, IsLit ? penLit : PenEdge, CreatePolygon(Quad(DISTANCE_MOUTH_BOX, INSET_WINDOW)));
  }

  void DrawMouth(DrawingContext context, Vector3 center, Vector3 aim)
  {
    Vector3 start = center + DISTANCE_CONE * aim;
    Vector3 end = center + DISTANCE_MOUTH * aim;
    (Vector3 u, Vector3 v) = FindBasis(aim);

    DrawFrustum(context, start, RADIUS_BODY, end, RADIUS_MOUTH, aim, ColorsMouth);

    if (IsShadow)
      return;

    for (int i = 0; i < COUNT_FINS; i++)
    {
      float angle = 2 * MathF.PI * i / COUNT_FINS;
      Vector3 radial = MathF.Cos(angle) * u + MathF.Sin(angle) * v;

      if (Vector3.Dot(radial, towardViewer) > 0)
        context.DrawLine(PenFin, Project(start + RADIUS_BODY * radial), Project(end + RADIUS_MOUTH * radial));
    }

    if (Vector3.Dot(aim, towardViewer) <= 0)
      return;

    if (IsLit)
      DrawDisk(context, end, aim, RADIUS_MOUTH * 1.25f, brushGlow, null);

    DrawDisk(context, end, aim, RADIUS_MOUTH, IsLit ? brushShine : BrushOpening, IsLit ? penLit : PenRim);
    DrawDisk(context, end, aim, RADIUS_MOUTH * 0.9f, null, IsLit ? null : PenRimInner);
  }

  List<Vector2> SampleProfileNeck()
  {
    float radiusCollar = IsBlock ? HALF_WIDTH_BOX : RADIUS_BODY;
    float scaleLength = IsBlock ? SCALE_SHAFT_BLOCK : 1;

    return Enumerable.Range(0, COUNT_SEGMENTS_NECK + 1)
      .Select(i => 1 - (float)i / COUNT_SEGMENTS_NECK)
      .Select(t => (1 - t) * (1 - t) * (1 - t) * ProfileNeck[0] + 3 * (1 - t) * (1 - t) * t * ProfileNeck[1] + 3 * (1 - t) * t * t * ProfileNeck[2] + t * t * t * ProfileNeck[3])
      .Select(point => new Vector2(DISTANCE_NECK + (point.X - DISTANCE_NECK) * scaleLength, RADIUS_NECK + (point.Y - RADIUS_NECK) * (radiusCollar - RADIUS_NECK) / (RADIUS_BODY - RADIUS_NECK)))
      .Append(new Vector2(IsBlock ? DISTANCE_BOX : DISTANCE_CONE, radiusCollar))
      .ToList();
  }

  void DrawNeck(DrawingContext context, Vector3 center, Vector3 aim)
  {
    List<Vector2> profile = SampleProfileNeck();
    float radiusMax = profile.Max(point => point.Y);
    List<List<Point>> circles = profile.Select(point => ProjectCircle(center + point.X * aim, aim, point.Y)).ToList();
    IBrush brush = CreateBrushAcross(center + profile[0].X * aim, center + profile[^1].X * aim, radiusMax, ColorsZinc);

    List<Point> Stem(int layer)
    {
      return FindHull(ProjectCircle(center + (DISTANCE_STEM + (DISTANCE_NECK - DISTANCE_STEM) * layer / COUNT_LAYERS_STEM) * aim, aim, RADIUS_NECK).Concat(circles[0]));
    }

    context.DrawGeometry(CreateBrushBall(center), null, CreatePolygon(Stem(0)));

    for (int i = 0; i < COUNT_LAYERS_STEM - 1; i++)
      using (context.PushOpacity(1.0 / (COUNT_LAYERS_STEM - i)))
        context.DrawGeometry(brush, null, CreatePolygon(Stem(i)));

    context.DrawGeometry(brush, null, CreatePolygon([Stem(COUNT_LAYERS_STEM - 1), .. Enumerable.Range(0, circles.Count - 1).Select(i => FindHull(circles[i].Concat(circles[i + 1])))]));
  }

  public override void Render(DrawingContext context)
  {
    Vector3 aim = GetAim();

    DrawHousingPart(context, CentersLug, RADIUS_CORNER_HOUSING, RADIUS_CORNER_HOUSING, 0, HEIGHT_PLATE);

    for (int i = 0; i < 2; i++)
      DrawHousingPart(context, [CentersLug[i], CentersLug[i + 2]], RADIUS_LUG, RADIUS_LUG, HEIGHT_PLATE, HEIGHT_LUGS);

    foreach (Vector2 centerLug in CentersLug)
      DrawDisk(context, new Vector3(centerLug, HEIGHT_LUGS), Vector3.UnitZ, RADIUS_HOLE, BrushOpening, PenEdge);

    DrawHousingPart(context, [Vector2.Zero], RADIUS_RING_BASE, RADIUS_RING_TOP, HEIGHT_LUGS, HEIGHT_RING);
    DrawDisk(context, HEIGHT_RING * Vector3.UnitZ, Vector3.UnitZ, RADIUS_SEAM, BrushOpening, null);
    DrawBall(context, CenterBall);
    DrawNeck(context, CenterBall, aim);

    if (IsBlock)
    {
      DrawBox(context, CenterBall, aim);
      return;
    }

    DrawMouth(context, CenterBall, aim);
  }
}
