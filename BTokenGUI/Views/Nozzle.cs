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
  const float RADIUS_FLANGE = 5.8f;
  const float HEIGHT_FLANGE = 2.2f;
  const float RADIUS_COLLAR = 3.6f;
  const float HEIGHT_COLLAR = 4f;
  const float HEIGHT_BALL = 4.4f;
  const float RADIUS_BALL = 3.4f;
  const float RADIUS_NECK = 1.9f;
  const float DISTANCE_NECK = 3.9f;
  const float RADIUS_BODY = 4.75f;
  const float DISTANCE_BODY = 11.6f;
  const float DISTANCE_CONE = 17.6f;
  const float RADIUS_MOUTH = 3.75f;
  const float DISTANCE_MOUTH = 23.6f;
  const float DISTANCE_BOX = 10f;
  const float HALF_HEIGHT_BOX = 4.5f;
  const float HALF_WIDTH_BOX = 3f;
  const float INSET_WINDOW = 1.4f;
  const int COUNT_SEGMENTS_NECK = 8;
  const int COUNT_POINTS_CURVE = 12;
  const float RADIUS_FITTING = 0.65f;
  const float RADIUS_COUPLING = 0.95f;
  const float RADIUS_BELLOWS = 0.85f;
  const int COUNT_RIBS = 5;
  const float HANDLE_BELLOWS = 0.8f;
  const float RADIUS_PUMP = 1.7f;
  const float THICKNESS_PUMP = 0.7f;
  const float RADIUS_HUB = 0.6f;
  const float RADIUS_SPIRAL_START = 0.72f;
  const float RADIUS_SPIRAL_END = 1.5f;
  const float ANGLE_SPIRAL_START = MathF.PI / 4;
  const float ANGLE_SPIRAL_SWEEP = 2.5f * MathF.PI;
  const int COUNT_POINTS_SPIRAL = 32;
  const float DISTANCE_FLANGE_OUTLET = 8.733f;
  const float RADIUS_FLANGE_OUTLET = 0.95f;
  const float HEIGHT_FLANGE_OUTLET = 0.3f;
  const float HANDLE_FLANGE_OUTLET = 0.9f;

  static readonly Vector2[] ProfileNeck = [new(11.6f, RADIUS_BODY), new(8.5f, 3.35f), new(5.2f, RADIUS_NECK), new(DISTANCE_NECK, RADIUS_NECK)];
  static readonly Vector2 PointFitting = new(2.2f, -4.6f);
  static readonly Vector2 PointCoupling = new(0.9f, -4.6f);
  static readonly Vector2 PointBellowsFixed = new(0.45f, -4.6f);
  static readonly Vector2 PointBellowsSwivel = new(-2f, -4.6f);
  static readonly Vector2 PointCollarSwivel = new(-2.45f, -4.6f);
  static readonly Vector2[] CurveFeed = [new(-2.3f, -4.6f), new(-3.6f, -4.6f), new(-4.4f, -4.9f), new(-5f, -5.5f)];
  static readonly Vector2 CenterPump = new(-6.2f, -6.4f);
  static readonly Vector2 PointOutlet = new(-7.4f, -5.2f);
  static readonly Vector2 HandleOutlet = new(-7.9f, -4.75f);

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
  static readonly (IBrush Brush, double Thickness, double Offset)[] LayersPipe =
  [
    (new SolidColorBrush(Color.Parse("#1E232B")), 1.3, 0),
    (new SolidColorBrush(Color.Parse("#6B7686")), 1.05, 0),
    (new SolidColorBrush(Color.Parse("#A9B3BF")), 0.55, -0.17),
    (new SolidColorBrush(Color.Parse("#E2E8EF"), 0.8), 0.18, -0.33)
  ];
  static readonly (IBrush Brush, double Thickness, double Offset)[] LayersBellows =
  [
    (new SolidColorBrush(Color.Parse("#1E232B")), 2 * RADIUS_BELLOWS + 0.15, 0),
    (new SolidColorBrush(Color.Parse("#6B7686")), 2 * RADIUS_BELLOWS, 0),
    (new SolidColorBrush(Color.Parse("#C9D1DC")), 0.6, -0.35)
  ];
  static readonly IBrush BrushRib = new SolidColorBrush(Color.Parse("#1E232B"), 0.75);
  static readonly IPen PenSpiral = new Pen(new SolidColorBrush(Color.Parse("#1E232B"), 0.8), 0.15, lineJoin: PenLineJoin.Round);

  public static readonly StyledProperty<double> AimXProperty = AvaloniaProperty.Register<Nozzle, double>(nameof(AimX));
  public static readonly StyledProperty<double> AimYProperty = AvaloniaProperty.Register<Nozzle, double>(nameof(AimY));
  public static readonly StyledProperty<double> AimZProperty = AvaloniaProperty.Register<Nozzle, double>(nameof(AimZ), 1);
  public static readonly StyledProperty<bool> IsLitProperty = AvaloniaProperty.Register<Nozzle, bool>(nameof(IsLit));
  public static readonly StyledProperty<bool> IsBlockProperty = AvaloniaProperty.Register<Nozzle, bool>(nameof(IsBlock));
  public static readonly StyledProperty<bool> IsShadowProperty = AvaloniaProperty.Register<Nozzle, bool>(nameof(IsShadow));
  public static readonly StyledProperty<double> TiltProperty = AvaloniaProperty.Register<Nozzle, double>(nameof(Tilt));


  static Nozzle()
  {
    AffectsRender<Nozzle>(AimXProperty, AimYProperty, AimZProperty, IsLitProperty, IsBlockProperty, IsShadowProperty, TiltProperty);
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

  public double Tilt
  {
    get { return GetValue(TiltProperty); }
    set { SetValue(TiltProperty, value); }
  }

  public static Matrix CreateMatrixFace(double tilt)
  {
    Vector3 axisFaceX = Orient(Vector3.UnitX, tilt);
    Vector3 axisFaceY = Orient(Vector3.UnitY, tilt);

    return new Matrix(Vector3.Dot(AxisScreenX, axisFaceX), Vector3.Dot(AxisScreenY, axisFaceX), Vector3.Dot(AxisScreenX, axisFaceY), Vector3.Dot(AxisScreenY, axisFaceY), 0, 0);
  }

  static Vector3 Orient(Vector3 vectorFace, double tilt)
  {
    return Vector3.Transform(vectorFace, System.Numerics.Matrix4x4.CreateRotationX((float)(tilt * Math.PI / 180)));
  }

  public void Aim(Vector? aimScreen)
  {
    Vector3 aim = Orient(Vector3.UnitZ, Tilt);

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

    Vector3 center = HEIGHT_BALL * Orient(Vector3.UnitZ, Tilt);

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

  static Vector3 MapSide(Vector3 center, Vector3 axis, Vector3 up, Vector2 pointSide)
  {
    return center - pointSide.X * axis - pointSide.Y * up;
  }

  static IEnumerable<Vector3> SampleBezier(Vector3 start, Vector3 handleStart, Vector3 handleEnd, Vector3 end)
  {
    return Enumerable.Range(0, COUNT_POINTS_CURVE + 1)
      .Select(i => (float)i / COUNT_POINTS_CURVE)
      .Select(t => (1 - t) * (1 - t) * (1 - t) * start + 3 * (1 - t) * (1 - t) * t * handleStart + 3 * (1 - t) * t * t * handleEnd + t * t * t * end);
  }

  List<Vector2> SampleProfileNeck()
  {
    if (IsBlock)
      return [new Vector2(DISTANCE_NECK, RADIUS_NECK), new Vector2(DISTANCE_BOX, RADIUS_NECK)];

    return Enumerable.Range(0, COUNT_SEGMENTS_NECK + 1)
      .Select(i => 1 - (float)i / COUNT_SEGMENTS_NECK)
      .Select(t => (1 - t) * (1 - t) * (1 - t) * ProfileNeck[0] + 3 * (1 - t) * (1 - t) * t * ProfileNeck[1] + 3 * (1 - t) * t * t * ProfileNeck[2] + t * t * t * ProfileNeck[3])
      .ToList();
  }

  static (Vector3 Point, Vector3 Normal) FindPointNeck(Vector3 center, List<Vector2> profile, float distance, Vector3 aim, Vector3 up)
  {
    int index = Math.Clamp(profile.FindLastIndex(point => point.X <= distance), 0, profile.Count - 2);
    Vector2 start = profile[index];
    Vector2 end = profile[index + 1];
    float slope = (end.Y - start.Y) / (end.X - start.X);
    float radius = start.Y + slope * (distance - start.X);

    return (center + distance * aim + radius * up, Vector3.Normalize(up - slope * aim));
  }

  static Geometry CreatePolyline(IList<Point> points)
  {
    StreamGeometry geometry = new();

    using (StreamGeometryContext context = geometry.Open())
    {
      context.BeginFigure(points[0], false);

      foreach (Point point in points.Skip(1))
        context.LineTo(point);

      context.EndFigure(false);
    }

    return geometry;
  }

  void DrawTube(DrawingContext context, IEnumerable<Vector3> points, (IBrush Brush, double Thickness, double Offset)[] layers)
  {
    double scale = IsBlock ? SCALE_BLOCK : 1;
    Geometry geometry = CreatePolyline(points.Select(Project).ToList());

    foreach ((IBrush brush, double thickness, double offset) in IsShadow ? layers.Take(1) : layers)
      using (context.PushTransform(Matrix.CreateTranslation(0, offset * scale)))
        context.DrawGeometry(null, new Pen(IsShadow ? Brushes.Black : brush, thickness * scale, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), geometry);
  }

  void DrawBellows(DrawingContext context, Vector3 start, Vector3 directionStart, Vector3 end, Vector3 directionEnd)
  {
    List<Vector3> points = SampleBezier(start, start + HANDLE_BELLOWS * directionStart, end - HANDLE_BELLOWS * directionEnd, end).ToList();

    DrawTube(context, points, LayersBellows);

    if (IsShadow)
      return;

    double scale = IsBlock ? SCALE_BLOCK : 1;
    Pen penRib = new(BrushRib, 0.18 * scale);

    for (int i = 1; i <= COUNT_RIBS; i++)
    {
      int index = i * (points.Count - 1) / (COUNT_RIBS + 1);
      Vector along = Project(points[index + 1]) - Project(points[index - 1]);
      Vector across = new Vector(-along.Y, along.X) / Math.Max(along.Length, 1e-6) * RADIUS_BELLOWS * scale;
      Point point = Project(points[index]);

      context.DrawLine(penRib, point - across, point + across);
    }
  }

  void DrawPump(DrawingContext context, Vector3 center, Vector3 aim, Vector3 up, Vector3 side)
  {
    Vector3 axis = Vector3.Dot(side, TowardViewer) >= 0 ? side : -side;
    Vector3 centerPump = MapSide(center, aim, up, CenterPump);
    Vector3 front = centerPump + THICKNESS_PUMP / 2 * axis;
    IBrush brushFace = IsShadow ? Brushes.Black : new RadialGradientBrush
    {
      Center = new RelativePoint(0.65, 0.3, RelativeUnit.Relative),
      GradientOrigin = new RelativePoint(0.75, 0.2, RelativeUnit.Relative),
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

    DrawFrustum(context, centerPump - THICKNESS_PUMP / 2 * axis, RADIUS_PUMP, front, RADIUS_PUMP, axis, ColorsMetal);
    DrawDisk(context, front, axis, RADIUS_PUMP, brushFace, PenEdge);

    if (IsShadow)
      return;

    List<Point> spiral = Enumerable.Range(0, COUNT_POINTS_SPIRAL + 1)
      .Select(i => (float)i / COUNT_POINTS_SPIRAL)
      .Select(t => (Radius: RADIUS_SPIRAL_START + (RADIUS_SPIRAL_END - RADIUS_SPIRAL_START) * t, Angle: ANGLE_SPIRAL_START + ANGLE_SPIRAL_SWEEP * t))
      .Select(turn => Project(front - turn.Radius * MathF.Cos(turn.Angle) * aim - turn.Radius * MathF.Sin(turn.Angle) * up))
      .ToList();

    context.DrawGeometry(null, PenSpiral, CreatePolyline(spiral));
    DrawDisk(context, front, axis, RADIUS_HUB, CreateBrushAcross(front + RADIUS_HUB * up, front - RADIUS_HUB * up, RADIUS_HUB, ColorsMetal), PenEdge);
  }

  void DrawNeck(DrawingContext context, Vector3 center, List<Vector2> profile, Vector3 aim)
  {
    float radiusMax = profile.Max(point => point.Y);
    Vector along = Project(center + aim) - Project(center);
    Vector across = along.Length < 1e-6 ? new Vector(1, 0) : new Vector(-along.Y, along.X) / along.Length;
    List<List<Point>> circles = profile.Select(point => ProjectCircle(center + point.X * aim, aim, point.Y)).ToList();
    IBrush brush = CreateBrushAcross(center + profile[0].X * aim, center + profile[^1].X * aim, radiusMax, ColorsZinc);

    for (int i = 0; i < circles.Count - 1; i++)
      context.DrawGeometry(brush, IsShadow ? null : new Pen(brush, 0.3), CreatePolygon(FindHull(circles[i].Concat(circles[i + 1]))));

    if (IsShadow)
      return;

    foreach (int sign in new[] { 1, -1 })
      context.DrawGeometry(null, PenEdge, CreatePolyline(circles.Select(circle => circle.MaxBy(point => sign * (point.X * across.X + point.Y * across.Y))).ToList()));
  }

  void DrawMachinery(DrawingContext context, Vector3 center, Vector3 aim, Vector3 up, Vector3 side, List<Vector2> profile)
  {
    (Vector3 pointFlange, Vector3 normalFlange) = FindPointNeck(center, profile, DISTANCE_FLANGE_OUTLET, aim, up);
    Vector3 topFlange = pointFlange + HEIGHT_FLANGE_OUTLET * normalFlange;
    Vector3 outlet = MapSide(center, aim, up, PointOutlet);

    DrawTube(context, SampleBezier(MapSide(center, aim, up, CurveFeed[0]), MapSide(center, aim, up, CurveFeed[1]), MapSide(center, aim, up, CurveFeed[2]), MapSide(center, aim, up, CurveFeed[3])), LayersPipe);
    DrawPump(context, center, aim, up, side);
    DrawTube(context, SampleBezier(outlet, MapSide(center, aim, up, HandleOutlet), topFlange + HANDLE_FLANGE_OUTLET * normalFlange, topFlange), LayersPipe);
    DrawFrustum(context, pointFlange, RADIUS_FLANGE_OUTLET, topFlange, RADIUS_FLANGE_OUTLET, normalFlange, ColorsMetal);
    DrawDisk(context, topFlange, normalFlange, RADIUS_FLANGE_OUTLET, CreateBrushFace(normalFlange), PenEdge);
  }

  public override void Render(DrawingContext context)
  {
    Vector3 aim = GetAim();
    Vector3 normal = Orient(Vector3.UnitZ, Tilt);
    Vector3 center = HEIGHT_BALL * normal;
    (Vector3 up, Vector3 side) = FindBasis(aim);
    (Vector3 upRest, _) = FindBasis(normal);
    List<Vector2> profile = SampleProfileNeck();

    DrawFrustum(context, Vector3.Zero, RADIUS_FLANGE, HEIGHT_FLANGE * normal, RADIUS_FLANGE, normal, ColorsMetal);
    DrawDisk(context, HEIGHT_FLANGE * normal, normal, RADIUS_FLANGE, CreateBrushFace(normal), PenEdge);
    DrawFrustum(context, HEIGHT_FLANGE * normal, RADIUS_COLLAR, HEIGHT_COLLAR * normal, RADIUS_COLLAR, normal, ColorsMetal);
    DrawBall(context, center, RADIUS_BALL);
    DrawFrustum(context, MapSide(center, normal, upRest, PointFitting), RADIUS_FITTING, MapSide(center, normal, upRest, PointCoupling), RADIUS_FITTING, normal, ColorsMetal);
    DrawFrustum(context, MapSide(center, normal, upRest, PointCoupling), RADIUS_COUPLING, MapSide(center, normal, upRest, PointBellowsFixed), RADIUS_COUPLING, normal, ColorsMetal);
    DrawBellows(context, MapSide(center, normal, upRest, PointBellowsFixed), normal, MapSide(center, aim, up, PointBellowsSwivel), aim);
    DrawFrustum(context, MapSide(center, aim, up, PointBellowsSwivel), RADIUS_COUPLING, MapSide(center, aim, up, PointCollarSwivel), RADIUS_COUPLING, aim, ColorsMetal);
    DrawNeck(context, center, profile, aim);
    DrawMachinery(context, center, aim, up, side, profile);

    if (IsBlock)
    {
      DrawBox(context, center, aim);
      return;
    }

    DrawFrustum(context, center + DISTANCE_BODY * aim, RADIUS_BODY, center + DISTANCE_CONE * aim, RADIUS_BODY, aim, ColorsZinc);

    if (Vector3.Dot(aim, TowardViewer) > 0)
      DrawDisk(context, center + DISTANCE_CONE * aim, aim, RADIUS_BODY, CreateBrushFace(aim), PenEdge);

    DrawMouth(context, center, aim);
  }
}
