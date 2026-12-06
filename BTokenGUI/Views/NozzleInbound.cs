using System;
using System.Collections.Generic;
using System.Linq;
using Vector3 = System.Numerics.Vector3;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace BTokenGUI.Views;

public class NozzleInbound : Control
{
  static readonly Vector3 AxisScreenX = new(0.866f, 0, -0.5f);
  static readonly Vector3 AxisScreenY = new(0.1f, 1, 0.17f);
  static readonly Vector3 TowardViewer = Vector3.Normalize(Vector3.Cross(AxisScreenX, AxisScreenY));
  static readonly Vector3 TowardLight = Vector3.Normalize(0.7f * AxisScreenX - AxisScreenY - 0.3f * TowardViewer);
  public static readonly Matrix MatrixFace = new(AxisScreenX.X, AxisScreenY.X, AxisScreenX.Y, AxisScreenY.Y, 0, 0);

  const double SCALE_BLOCK = 0.7;
  const int COUNT_POINTS_CIRCLE = 40;
  const int COUNT_FINS = 14;
  const float RADIUS_FLANGE = 5.8f;
  const float HEIGHT_FLANGE = 1.6f;
  const float RADIUS_COLLAR = 3.6f;
  const float HEIGHT_COLLAR = 4f;
  const float HEIGHT_BALL = 4.4f;
  const float RADIUS_BALL = 3.4f;
  const float RADIUS_NECK = 1.9f;
  const float DISTANCE_NECK = 3.9f;
  const float RADIUS_WAIST = 2.3f;
  const float DISTANCE_WAIST = 7f;
  const float RADIUS_BODY = 4.75f;
  const float DISTANCE_BODY = 11.6f;
  const float DISTANCE_CONE = 17.6f;
  const float RADIUS_MOUTH = 3.75f;
  const float DISTANCE_MOUTH = 23.6f;
  const float DISTANCE_BOX = 10f;
  const float HALF_HEIGHT_BOX = 4.5f;
  const float HALF_WIDTH_BOX = 3f;
  const float INSET_WINDOW = 1.4f;

  static readonly Color[] ColorsMetal = [Color.Parse("#1E232B"), Color.Parse("#6B7686"), Color.Parse("#C9D1DC"), Color.Parse("#2A303A")];
  static readonly Color[] ColorsZinc = [Color.Parse("#5C646E"), Color.Parse("#8A939C"), Color.Parse("#C6CDD4"), Color.Parse("#7A838D")];
  static readonly Color[] ColorsMouth = [Color.Parse("#15191E"), Color.Parse("#3C434C"), Color.Parse("#8C96A3"), Color.Parse("#2A3038")];
  static readonly Color ColorFaceDark = Color.Parse("#3A414B");
  static readonly Color ColorFaceBright = Color.Parse("#E6ECF3");
  static readonly IPen PenEdge = new Pen(new SolidColorBrush(Color.Parse("#1E232B")), 0.2);
  static readonly IPen PenFin = new Pen(new SolidColorBrush(Color.Parse("#0E1116"), 0.7), 0.25);
  static readonly IPen PenRim = new Pen(new SolidColorBrush(Color.Parse("#0A0C0F")), 0.35);
  static readonly IPen PenRimInner = new Pen(new SolidColorBrush(Color.Parse("#C9D1DC"), 0.5), 0.2);
  static readonly IPen PenLit = new Pen(new SolidColorBrush(Color.Parse("#2A8BE6")), 0.15);
  static readonly IBrush BrushOpening = new SolidColorBrush(Color.Parse("#05070A"));
  static readonly IBrush BrushWindow = new SolidColorBrush(Color.Parse("#15191E"));
  static readonly IBrush BrushLit = new SolidColorBrush(Color.Parse("#8AD6FF"));
  static readonly IBrush BrushGlow = new SolidColorBrush(Color.Parse("#3AA6FF"), 0.55);
  static readonly IBrush BrushSteel = new SolidColorBrush(Color.Parse("#AEB7C2"));

  public static readonly StyledProperty<double> AimXProperty = AvaloniaProperty.Register<NozzleInbound, double>(nameof(AimX));
  public static readonly StyledProperty<double> AimYProperty = AvaloniaProperty.Register<NozzleInbound, double>(nameof(AimY));
  public static readonly StyledProperty<double> AimZProperty = AvaloniaProperty.Register<NozzleInbound, double>(nameof(AimZ), 1);
  public static readonly StyledProperty<bool> IsLitProperty = AvaloniaProperty.Register<NozzleInbound, bool>(nameof(IsLit));
  public static readonly StyledProperty<bool> IsBlockProperty = AvaloniaProperty.Register<NozzleInbound, bool>(nameof(IsBlock));
  public static readonly StyledProperty<bool> IsShadowProperty = AvaloniaProperty.Register<NozzleInbound, bool>(nameof(IsShadow));


  static NozzleInbound()
  {
    AffectsRender<NozzleInbound>(AimXProperty, AimYProperty, AimZProperty, IsLitProperty, IsBlockProperty, IsShadowProperty);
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

  public void Aim(Vector? aimScreen)
  {
    Vector3 aim = Vector3.UnitZ;

    if (aimScreen is Vector vector)
      aim = Vector3.Normalize((float)vector.X * AxisScreenX / AxisScreenX.LengthSquared() + (float)vector.Y * AxisScreenY / AxisScreenY.LengthSquared());

    IsLit = aimScreen != null;
    AimX = aim.X;
    AimY = aim.Y;
    AimZ = aim.Z;
  }

  public (Point Center, Vector Direction) GetMouth()
  {
    Vector3 aim = GetAim();
    Vector3 center = new(0, 0, HEIGHT_BALL);

    return (Project(center + DISTANCE_MOUTH * aim), Project(center + aim) - Project(center));
  }

  Vector3 GetAim()
  {
    return Vector3.Normalize(new Vector3((float)AimX, (float)AimY, (float)AimZ));
  }

  Point Project(Vector3 point)
  {
    double scale = IsBlock ? SCALE_BLOCK : 1;

    return new Point(Vector3.Dot(AxisScreenX, point) * scale, Vector3.Dot(AxisScreenY, point) * scale);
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

  static Geometry CreatePolygon(IList<Point> points)
  {
    StreamGeometry geometry = new();

    using (StreamGeometryContext context = geometry.Open())
    {
      context.BeginFigure(points[0], true);

      foreach (Point point in points.Skip(1))
        context.LineTo(point);

      context.EndFigure(true);
    }

    return geometry;
  }

  static List<Point> FindHull(IEnumerable<Point> points)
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

    double light = Math.Max(0, Vector3.Dot(normal, TowardLight));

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

  void DrawDisk(DrawingContext context, Vector3 center, Vector3 axis, float radius, IBrush brush, IPen pen)
  {
    context.DrawGeometry(IsShadow ? Brushes.Black : brush, IsShadow ? null : pen, CreatePolygon(ProjectCircle(center, axis, radius)));
  }

  void DrawBall(DrawingContext context, Vector3 center, float radius)
  {
    Point point = Project(center);
    double radiusScreen = radius * (IsBlock ? SCALE_BLOCK : 1);
    IBrush brush = IsShadow ? Brushes.Black : new RadialGradientBrush
    {
      Center = new RelativePoint(0.6, 0.3, RelativeUnit.Relative),
      GradientOrigin = new RelativePoint(0.68, 0.22, RelativeUnit.Relative),
      RadiusX = new RelativeScalar(0.65, RelativeUnit.Relative),
      RadiusY = new RelativeScalar(0.65, RelativeUnit.Relative),
      GradientStops =
      {
        new GradientStop(Color.Parse("#F4F7FA"), 0),
        new GradientStop(Color.Parse("#C9D1DC"), 0.25),
        new GradientStop(Color.Parse("#6B7686"), 0.7),
        new GradientStop(Color.Parse("#2A303A"), 1)
      }
    };

    context.DrawEllipse(brush, IsShadow ? null : PenEdge, point, radiusScreen, radiusScreen);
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
      if (Vector3.Dot(normal, TowardViewer) > 0)
      {
        List<Point> corners = signU != 0
          ? [Project(Corner(DISTANCE_BOX, signU, 1, 0)), Project(Corner(DISTANCE_MOUTH, signU, 1, 0)), Project(Corner(DISTANCE_MOUTH, signU, -1, 0)), Project(Corner(DISTANCE_BOX, signU, -1, 0))]
          : [Project(Corner(DISTANCE_BOX, 1, signV, 0)), Project(Corner(DISTANCE_MOUTH, 1, signV, 0)), Project(Corner(DISTANCE_MOUTH, -1, signV, 0)), Project(Corner(DISTANCE_BOX, -1, signV, 0))];

        context.DrawGeometry(CreateBrushFace(normal), IsShadow ? null : PenEdge, CreatePolygon(corners));
      }

    if (Vector3.Dot(aim, TowardViewer) <= 0)
      return;

    context.DrawGeometry(IsShadow ? Brushes.Black : BrushSteel, IsShadow ? null : PenEdge, CreatePolygon(Quad(DISTANCE_MOUTH, 0)));

    if (IsShadow)
      return;

    if (IsLit)
      context.DrawGeometry(BrushGlow, null, CreatePolygon(Quad(DISTANCE_MOUTH, INSET_WINDOW / 2)));

    context.DrawGeometry(IsLit ? BrushLit : BrushWindow, IsLit ? PenLit : PenEdge, CreatePolygon(Quad(DISTANCE_MOUTH, INSET_WINDOW)));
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

      if (Vector3.Dot(radial, TowardViewer) > 0)
        context.DrawLine(PenFin, Project(start + RADIUS_BODY * radial), Project(end + RADIUS_MOUTH * radial));
    }

    if (Vector3.Dot(aim, TowardViewer) <= 0)
      return;

    if (IsLit)
      DrawDisk(context, end, aim, RADIUS_MOUTH * 1.25f, BrushGlow, null);

    DrawDisk(context, end, aim, RADIUS_MOUTH, IsLit ? BrushLit : BrushOpening, IsLit ? PenLit : PenRim);
    DrawDisk(context, end, aim, RADIUS_MOUTH * 0.9f, null, IsLit ? null : PenRimInner);
  }

  public override void Render(DrawingContext context)
  {
    Vector3 aim = GetAim();
    Vector3 center = new(0, 0, HEIGHT_BALL);

    DrawFrustum(context, Vector3.Zero, RADIUS_FLANGE, new Vector3(0, 0, HEIGHT_FLANGE), RADIUS_FLANGE, Vector3.UnitZ, ColorsMetal);
    DrawDisk(context, new Vector3(0, 0, HEIGHT_FLANGE), Vector3.UnitZ, RADIUS_FLANGE, CreateBrushFace(Vector3.UnitZ), PenEdge);
    DrawFrustum(context, new Vector3(0, 0, HEIGHT_FLANGE), RADIUS_COLLAR, new Vector3(0, 0, HEIGHT_COLLAR), RADIUS_COLLAR, Vector3.UnitZ, ColorsMetal);
    DrawBall(context, center, RADIUS_BALL);

    if (IsBlock)
    {
      DrawFrustum(context, center + DISTANCE_NECK * aim, RADIUS_NECK, center + DISTANCE_BOX * aim, RADIUS_NECK, aim, ColorsZinc);
      DrawBox(context, center, aim);
      return;
    }

    DrawFrustum(context, center + DISTANCE_NECK * aim, RADIUS_NECK, center + DISTANCE_WAIST * aim, RADIUS_WAIST, aim, ColorsZinc);
    DrawFrustum(context, center + DISTANCE_WAIST * aim, RADIUS_WAIST, center + DISTANCE_BODY * aim, RADIUS_BODY, aim, ColorsZinc);
    DrawFrustum(context, center + DISTANCE_BODY * aim, RADIUS_BODY, center + DISTANCE_CONE * aim, RADIUS_BODY, aim, ColorsZinc);

    if (Vector3.Dot(aim, TowardViewer) > 0)
      DrawDisk(context, center + DISTANCE_CONE * aim, aim, RADIUS_BODY, CreateBrushFace(aim), PenEdge);

    DrawMouth(context, center, aim);
  }
}
