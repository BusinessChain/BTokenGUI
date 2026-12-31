using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Vector3 = System.Numerics.Vector3;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using BTokenGUI.Models;

namespace BTokenGUI.Views;

public partial class Flap : Decorator
{
  enum Function { Miner, Locker, Mint }

  enum Side { Front, Top, Bottom, Right }

  readonly record struct Projection(double Sin, double Cos, double SlantX, double SlantY, double SlantDepthX, double SlantDepthY);

  readonly record struct Face(Side Side, Vector3 Normal, List<Point> Points);

  record Boss(double Left, double Right, double FaceLeft, double FaceRight, double Back, IBrush BrushCap);

  const double AXIS = 70;
  const double SLANT = 0.2;
  const double SLANT_HOUSING = 12.0 / 28;
  const double DEGREES_PER_UNIT = 180.0 / (BOTTOM_OPENING - TOP_OPENING);
  const double SHARE_SWIPE = 1.0 / 3;
  const double SPEED_FLICK = 200;
  const double DISTANCE_DRAG = 2;
  const ulong MILLISECONDS_SAMPLES = 80;
  const double SECONDS_SETTLE = 0.4;
  const int COUNT_FUNCTIONS = 3;
  const int COUNT_POINTS_SECTION = 36;
  const int COUNT_POINTS_BOSS = 48;
  const int COUNT_STEPS_ARC = 48;
  const int COUNT_STEPS_FLARE = 8;
  const double LEFT_OPENING = 76.5;
  const double RIGHT_OPENING = 176;
  const double TOP_OPENING = -BOTTOM_OPENING;
  const double BOTTOM_OPENING = RADIUS_MINER + RIGHT_OPENING - DEPTH_FRAME - RIGHT_FUNCTION;
  const double RADIUS_OPENING = 6.5;
  const double WIDTH_FRAME = 3.5;
  const double DEPTH_FRAME = 1.5;
  const double THICKNESS_PLATE = 1.2;
  const double RADIUS_BOSS = 18;
  const double RADIUS_PIPE = 15;
  const double RADIUS_MINER = 40;
  const double RADIUS_DRUM = 9;
  const double RADIUS_RING_PLASMA = 24;
  internal const double LEFT_FUNCTION = 94.25;
  internal const double RIGHT_FUNCTION = 158.25;
  internal const double CENTER_FUNCTION = (LEFT_FUNCTION + RIGHT_FUNCTION) / 2;
  const double LEFT_DRUM = LEFT_FUNCTION + 6;
  const double THICKNESS_PLASMA = 14;
  const double HALF_HEIGHT_HOUSING = 42;
  const double DEPTH_HOUSING = 21;
  const double LEFT_DISPLAY = 102;
  const double RIGHT_DISPLAY = 146;
  const double CENTER_BUTTONS = CENTER_FUNCTION + 0.85;
  const double DISTANCE_BUTTON = 13.5;
  const double Y_BUTTONS = 29.65;
  const double HEIGHT_BUTTON = 4;
  const double RIGHT_DUCT = 176.5;
  const double HALF_HEIGHT_FLANGE = 16.45;
  const double HALF_HEIGHT_DUCT = 11.2;
  const double RADIUS_BLUR_SHADOW = 8;
  const double RADIUS_BLUR_HALO = 16;
  const double RADIUS_BLUR_GLOW = 6;
  const double RADIUS_BLUR_PLASMA = 4;
  const double RADIUS_BLUR_FILLET = 1.35;
  const double RADIUS_BLUR_BUTTON = 1.6;
  const double RADIUS_FLARE = 1.2;
  const double SPREAD_FLARE = 2.4;
  const double ABOVE_FLARE = 2.7;
  const double BELOW_FLARE = 4;
  const double HEIGHT_TINT = 3;
  const string PICKAXE = "M122.71,86.56 L124.51,88.02 L123.10,90.51 L121.74,92.9 L120.40,95.17 L119.10,97.32 L117.83,99.33 L116.58,101.18 L115.36,102.89 A1.34,1.34 0 0 1 112.98,101.7 L114.28,99.92 L115.61,98 L116.97,95.94 L118.35,93.76 L119.77,91.46 L121.22,89.05 Z M112.32,82.79 L114.49,82.46 L116.44,82.5 L118.28,82.76 L120.00,83.22 L121.60,83.85 L123.12,84.68 L124.52,85.69 L125.81,86.9 L126.98,88.29 L128.08,89.83 L129.08,91.49 L130.00,93.28 L130.83,95.18 L131.49,97.26 L130.24,96.12 L129.03,94.87 L127.81,93.63 L126.56,92.41 L125.27,91.24 L123.95,90.12 L122.59,89.03 L121.22,87.98 L119.82,86.97 L118.38,86.04 L116.89,85.17 L115.36,84.38 L113.82,83.62 Z M123.24,84.62 L125.80,86.74 Q126.24,87.1 125.98,87.55 L125.09,89.09 L124.21,90.6 Q123.95,91.03 123.52,90.7 L120.91,88.69 Q120.48,88.34 120.73,87.89 L121.63,86.32 L122.55,84.73 Q122.82,84.25 123.24,84.62 Z";

  static readonly Vector3 TowardLight = Vector3.Normalize(new Vector3(0.45f, -0.55f, 0.7f));
  static readonly Projection Rest = CreateProjection(0, SLANT, 0, SLANT, 0);
  static readonly List<Point> OutlineFrame = CreateRoundedRect(73, TOP_OPENING - WIDTH_FRAME, 179.5, BOTTOM_OPENING + WIDTH_FRAME, 10, 8);
  static readonly List<Point> OutlineOpening = CreateRoundedRect(LEFT_OPENING, TOP_OPENING, RIGHT_OPENING, BOTTOM_OPENING, RADIUS_OPENING, 8);
  static readonly List<Point> OutlinePlate = CreateRoundedRect(LEFT_OPENING, TOP_OPENING + 0.8, RIGHT_OPENING, BOTTOM_OPENING - 0.8, 5.7, 6);
  static readonly List<Point> OutlineCast = CreateRoundedRect(LEFT_OPENING - 0.75, TOP_OPENING - 0.75, RIGHT_OPENING + 0.75, BOTTOM_OPENING + 0.75, RADIUS_OPENING + 0.75, 6);
  static readonly List<Point> OutlineButton = CreateRoundedRect(-7.5, -5, 7.5, 5, 2, 6);
  static readonly (double Y, double Z)[] SectionPipe = CreateSection(RADIUS_PIPE, 0, COUNT_POINTS_SECTION);
  static readonly (double Y, double Z)[] SectionGlass = CreateSection(RADIUS_MINER, 0, COUNT_POINTS_SECTION);
  static readonly (double Y, double Z)[] SectionHalo = CreateSection(44, 0, COUNT_POINTS_SECTION);
  static readonly (double Y, double Z)[] SectionFlange = CreateSection(21, 0, COUNT_POINTS_SECTION);
  static readonly (double Y, double Z)[] SectionMouth = CreateSection(14, 0, COUNT_POINTS_SECTION);
  static readonly (double Y, double Z)[] SectionDrum = CreateSection(RADIUS_DRUM, 0, COUNT_POINTS_SECTION);
  static readonly (double Y, double Z)[] SectionBoss = CreateSection(RADIUS_BOSS, 1, COUNT_POINTS_BOSS);
  static readonly (double Y, double Z)[] SectionBossHalf = CreateSection(RADIUS_BOSS, 0, COUNT_POINTS_BOSS);
  static readonly (double X, double Y)[] HolesFlange = [(0.28, -2.905), (4.2, -6.825), (0.28, 24.745), (4.2, 20.825), (0.28, 10.92)];
  static readonly (double Offset, double Alpha)[] FadeFlare = [(0, 1), (0.12, 1), (0.3, 0.88), (0.5, 0.6), (0.7, 0.3), (0.88, 0.08), (1, 0)];
  static readonly Color ColorStroke = Color.Parse("#1E232B");
  static readonly Color ColorRampBright = Color.Parse("#D0D8E2");
  static readonly IBrush BrushStroke = new SolidColorBrush(ColorStroke);
  static readonly IBrush BrushOpening = new SolidColorBrush(Color.Parse("#05070A"));
  static readonly IBrush BrushBolt = new SolidColorBrush(Color.Parse("#9AA4B2"));
  static readonly IBrush BrushHole = new SolidColorBrush(Color.Parse("#1A1E25"));
  static readonly IBrush BrushShadow = new SolidColorBrush(Colors.Black, 0.35);
  static readonly IBrush BrushFrameBack = new SolidColorBrush(Color.Parse("#2E343C"));
  static readonly IBrush BrushBar = new SolidColorBrush(Color.Parse("#555E6A"));
  static readonly IBrush BrushSideLocker = new SolidColorBrush(Color.Parse("#1A1E24"));
  static readonly IBrush BrushFrame = new LinearGradientBrush
  {
    StartPoint = new RelativePoint(73, 0, RelativeUnit.Absolute),
    EndPoint = new RelativePoint(181, 0, RelativeUnit.Absolute),
    GradientStops = { new GradientStop(Color.Parse("#2A3038"), 0), new GradientStop(Color.Parse("#3C434D"), 0.35), new GradientStop(Color.Parse("#57606C"), 0.7), new GradientStop(Color.Parse("#343A43"), 1) }
  };
  static readonly IBrush BrushDisplay = new SolidColorBrush(Color.Parse("#F4F7FA"));
  static readonly IBrush BrushDisplayDim = new SolidColorBrush(Color.Parse("#AEB7C3"));
  static readonly IBrush BrushDisplayWaiting = new SolidColorBrush(Color.Parse("#FFC83D"));
  static readonly IBrush BrushDisplayPaid = new SolidColorBrush(Color.Parse("#3DDC84"));
  static readonly IBrush BrushFadeStub = new LinearGradientBrush
  {
    StartPoint = new RelativePoint(80.25, 0, RelativeUnit.Absolute),
    EndPoint = new RelativePoint(82.25, 0, RelativeUnit.Absolute),
    GradientStops = { new GradientStop(Colors.White, 0), new GradientStop(Colors.Transparent, 1) }
  };
  static readonly IPen PenStrokeHair = new Pen(BrushStroke, 0.15);
  static readonly IPen PenStrokeThin = new Pen(BrushStroke, 0.3);
  static readonly IPen PenStrokeRound = new Pen(BrushStroke, 0.3, lineJoin: PenLineJoin.Round);
  static readonly IPen PenStrokeBox = new Pen(BrushStroke, 0.4, lineJoin: PenLineJoin.Round);
  static readonly IPen PenStrokeDrum = new Pen(BrushStroke, 0.5);
  static readonly IPen PenStrokeHousing = new Pen(BrushOpening, 0.3, lineJoin: PenLineJoin.Round);
  static readonly IPen PenStrokePlate = new Pen(new SolidColorBrush(Color.Parse("#14171B")), 0.25, lineJoin: PenLineJoin.Round);
  static readonly IPen PenFillet = new Pen(BrushBar, 1);
  static readonly IPen PenShinePipe = new Pen(new SolidColorBrush(Colors.White, 0.35), 0.5, lineCap: PenLineCap.Round);
  static readonly IPen PenShineHousing = new Pen(new SolidColorBrush(Colors.White, 0.3), 0.4);
  static readonly IPen PenGlowBlurred = new Pen(Brushes.White, 4, lineCap: PenLineCap.Round);
  static readonly IPen PenGlow = new Pen(Brushes.White, 1.5, lineCap: PenLineCap.Round);
  static readonly IPen PenGlowPickaxe = new Pen(Brushes.White, 2.5, lineJoin: PenLineJoin.Round);
  static readonly Geometry GeometryHit = StreamGeometry.Parse("M64,5.25 H189 V131.75 H64 Z");
  static readonly Geometry GeometryPipeTXPool = StreamGeometry.Parse("M43.562,55 H101.45 V85 H43.562 Q41.362,85 41.362,86 A3.2,16 0 0 1 41.362,54 Q41.362,55 43.562,55 Z");
  static readonly Geometry GeometryEdgePipeTXPool = StreamGeometry.Parse("M101.45,55 H43.562 Q41.362,55 41.362,54 M101.45,85 H43.562 Q41.362,85 41.362,86");
  static readonly Geometry GeometryStubLeft = StreamGeometry.Parse("M82.25,55 H76.5 A3,15 0 0 0 76.5,85 H82.25 Z");
  static readonly Geometry GeometryEdgeStubLeft = StreamGeometry.Parse("M82.25,55 H76.5 A3,15 0 0 0 76.5,85 H82.25");
  static readonly Geometry GeometryArrow = StreamGeometry.Parse("M-2.75,-2.6 A1,1 0 0 1 -1.25,-3.45 L3.25,-0.87 A1,1 0 0 1 3.25,0.87 L-1.25,3.45 A1,1 0 0 1 -2.75,2.6 Z");
  static readonly List<Point> RectStubRight = [new(176, 55), new(209.7, 55), new(209.7, 85), new(176, 85)];

  public static readonly StyledProperty<double> AngleProperty = AvaloniaProperty.Register<Flap, double>(nameof(Angle));
  public static readonly StyledProperty<bool> IsMiningProperty = AvaloniaProperty.Register<Flap, bool>(nameof(IsMining));
  public static readonly StyledProperty<string> LevelAlarmProperty = AvaloniaProperty.Register<Flap, string>(nameof(LevelAlarm));
  public static readonly StyledProperty<double> OpacityGlowProperty = AvaloniaProperty.Register<Flap, double>(nameof(OpacityGlow));
  public static readonly StyledProperty<double> OpacityPlasmaProperty = AvaloniaProperty.Register<Flap, double>(nameof(OpacityPlasma));
  public static readonly StyledProperty<IBrush> BrushGlowProperty = AvaloniaProperty.Register<Flap, IBrush>(nameof(BrushGlow));
  public static readonly StyledProperty<bool> IsShadowProperty = AvaloniaProperty.Register<Flap, bool>(nameof(IsShadow));
  public static readonly StyledProperty<Locker> LockerProperty = AvaloniaProperty.Register<Flap, Locker>(nameof(Locker));
  public static readonly StyledProperty<Mint> MintProperty = AvaloniaProperty.Register<Flap, Mint>(nameof(Mint));
  public static readonly StyledProperty<double> LoweringStampProperty = AvaloniaProperty.Register<Flap, double>(nameof(LoweringStamp));
  public static readonly DirectProperty<Flap, Geometry> GeometryMinerProperty = AvaloniaProperty.RegisterDirect<Flap, Geometry>(nameof(GeometryMiner), flap => flap.GeometryMiner);
  public static readonly DirectProperty<Flap, Geometry> GeometryLockerProperty = AvaloniaProperty.RegisterDirect<Flap, Geometry>(nameof(GeometryLocker), flap => flap.GeometryLocker);
  public static readonly DirectProperty<Flap, Geometry> GeometryMintProperty = AvaloniaProperty.RegisterDirect<Flap, Geometry>(nameof(GeometryMint), flap => flap.GeometryMint);
  public static readonly DirectProperty<Flap, Geometry> GeometryButtonsLockerProperty = AvaloniaProperty.RegisterDirect<Flap, Geometry>(nameof(GeometryButtonsLocker), flap => flap.GeometryButtonsLocker);

  static (double X, double Angle)[][] PartsPickaxe;

  readonly Transitions TransitionsSettle = [new DoubleTransition { Property = AngleProperty, Duration = TimeSpan.FromSeconds(SECONDS_SETTLE), Easing = new CubicEaseOut() }];
  double AngleRest;
  double AngleStart;
  double YStart;
  bool IsPressed;
  bool IsDragging;
  List<(ulong Time, double Y)> SamplesPointer = [];
  Geometry geometryMiner;
  Geometry geometryLocker = new StreamGeometry();
  Geometry geometryMint = new StreamGeometry();
  Geometry geometryButtonsLocker = new StreamGeometry();
  IBrush BrushMetal;
  IBrush BrushMetalLying;
  IBrush BrushMetalTop;
  IBrush BrushSteel;
  IBrush BrushEdge;
  IBrush BrushRailLip;
  IBrush BrushHousing;
  IBrush BrushPlasma;
  IBrush BrushHighlightLying;
  IBrush BrushPipe;
  IBrush BrushDrum;
  IBrush BrushGlassMiner;
  IBrush BrushTintGlass;
  IBrush BrushWindow;
  IBrush BrushRimBoss;
  Boss BossLeft;
  Boss BossRight;
  DrawingGroup FaceLocker;
  DrawingGroup DisplayLocker = new();
  Geometry GeometryLogoB;
  Geometry GeometryLogoT;
  Mint.Coin CoinShown;
  Task StrikeLast = Task.CompletedTask;


  static Flap()
  {
    AffectsRender<Flap>(AngleProperty, LevelAlarmProperty, OpacityGlowProperty, OpacityPlasmaProperty, BrushGlowProperty, IsShadowProperty, LoweringStampProperty);
  }

  public Flap()
  {
    GeometryMiner = CreatePolygon([FindGlass(Rest)]);
    AddHandler(PointerPressedEvent, Press, handledEventsToo: true);
    AddHandler(PointerMovedEvent, Drag, handledEventsToo: true);
    AddHandler(PointerReleasedEvent, (_, _) => Release(), handledEventsToo: true);
    AddHandler(PointerCaptureLostEvent, (_, e) =>
    {
      if (e.Source == this)
        Release();
    });
  }

  public double Angle
  {
    get { return GetValue(AngleProperty); }
    set { SetValue(AngleProperty, value); }
  }

  public bool IsMining
  {
    get { return GetValue(IsMiningProperty); }
    set { SetValue(IsMiningProperty, value); }
  }

  public string LevelAlarm
  {
    get { return GetValue(LevelAlarmProperty); }
    set { SetValue(LevelAlarmProperty, value); }
  }

  public double OpacityGlow
  {
    get { return GetValue(OpacityGlowProperty); }
    set { SetValue(OpacityGlowProperty, value); }
  }

  public double OpacityPlasma
  {
    get { return GetValue(OpacityPlasmaProperty); }
    set { SetValue(OpacityPlasmaProperty, value); }
  }

  public IBrush BrushGlow
  {
    get { return GetValue(BrushGlowProperty); }
    set { SetValue(BrushGlowProperty, value); }
  }

  public bool IsShadow
  {
    get { return GetValue(IsShadowProperty); }
    set { SetValue(IsShadowProperty, value); }
  }

  public Locker Locker
  {
    get { return GetValue(LockerProperty); }
    set { SetValue(LockerProperty, value); }
  }

  public Mint Mint
  {
    get { return GetValue(MintProperty); }
    set { SetValue(MintProperty, value); }
  }

  public double LoweringStamp
  {
    get { return GetValue(LoweringStampProperty); }
    set { SetValue(LoweringStampProperty, value); }
  }

  public Geometry GeometryMiner
  {
    get { return geometryMiner; }
    private set { SetAndRaise(GeometryMinerProperty, ref geometryMiner, value); }
  }

  public Geometry GeometryLocker
  {
    get { return geometryLocker; }
    private set { SetAndRaise(GeometryLockerProperty, ref geometryLocker, value); }
  }

  public Geometry GeometryMint
  {
    get { return geometryMint; }
    private set { SetAndRaise(GeometryMintProperty, ref geometryMint, value); }
  }

  public Geometry GeometryButtonsLocker
  {
    get { return geometryButtonsLocker; }
    private set { SetAndRaise(GeometryButtonsLockerProperty, ref geometryButtonsLocker, value); }
  }

  public bool IsMinerInFront()
  {
    return FindFunction(isFront: true).Function == Function.Miner;
  }

  (Function Function, double Degrees) FindFunction(bool isFront)
  {
    int countHalfTurns = (int)Math.Round(Angle / 180);

    if (!isFront)
      countHalfTurns += Angle < 180 * countHalfTurns ? -1 : 1;

    return ((Function)((countHalfTurns % COUNT_FUNCTIONS + COUNT_FUNCTIONS) % COUNT_FUNCTIONS), Angle - 180 * countHalfTurns);
  }

  protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
  {
    base.OnPropertyChanged(change);

    if (change.Property == IsMiningProperty)
      PseudoClasses.Set(":mining", IsMining);
    else if (change.Property == LevelAlarmProperty)
    {
      PseudoClasses.Set(":sos", LevelAlarm != null);
      PseudoClasses.Set(":red", LevelAlarm == "red");
    }
    else if (change.Property == LockerProperty && Locker != null)
    {
      Locker.ShiftAtomicSwapCommand.CanExecuteChanged += (_, _) => UpdateDisplay();
      UpdateDisplay();
    }
    else if (change.Property == MintProperty && Mint != null)
    {
      CoinShown = Mint.CoinStruck;
      Mint.PropertyChanged += (_, e) =>
      {
        if (e.PropertyName == nameof(Mint.CoinStruck) && Mint != null)
          StrikeLast = StrikeCoin(Mint.CoinStruck, StrikeLast);
      };
    }
    else if (change.Property == AngleProperty)
    {
      (Function function, double degrees) = FindFunction(isFront: true);
      Geometry outline = CreatePolygon(FindOutlines(function, degrees));

      GeometryMiner = function == Function.Miner ? outline : new StreamGeometry();
      GeometryLocker = function == Function.Locker ? outline : new StreamGeometry();
      GeometryMint = function == Function.Mint ? outline : new StreamGeometry();
      GeometryButtonsLocker = function == Function.Locker ? CreatePolygon([FindAreaButtons(CreateProjection(degrees, SLANT, 0, SLANT_HOUSING, SLANT_HOUSING))]) : new StreamGeometry();
    }
  }

  protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
  {
    base.OnAttachedToLogicalTree(e);

    BrushMetal = (IBrush)this.FindResource("BrushMetal");
    BrushMetalLying = (IBrush)this.FindResource("BrushMetalLying");
    BrushMetalTop = (IBrush)this.FindResource("BrushMetalTop");
    BrushSteel = (IBrush)this.FindResource("BrushSteel");
    BrushEdge = (IBrush)this.FindResource("BrushEdge");
    BrushRailLip = (IBrush)this.FindResource("BrushRailLip");
    BrushHousing = (IBrush)this.FindResource("BrushHousing");
    BrushPlasma = (IBrush)this.FindResource("BrushPlasma");
    BrushHighlightLying = (IBrush)this.FindResource("BrushHighlightLying");
    BrushTintGlass = (IBrush)this.FindResource("BrushTintGlass");
    BrushWindow = (IBrush)this.FindResource("BrushWindowBackground");
    BrushPipe = CreateBrushAlong("BrushMetal", new Point(0, 85), new Point(0, 55));
    BrushDrum = CreateBrushAlong("BrushMetal", new Point(0, 79), new Point(0, 61));
    BrushGlassMiner = CreateBrushAlong("BrushGlassLying", new Point(0, 30), new Point(0, 110));
    BrushRimBoss = CreateBrushAlong("BrushMetal", new Point(0, AXIS + RADIUS_BOSS), new Point(0, AXIS - RADIUS_BOSS));
    GeometryLogoT = (Geometry)this.FindResource("GeometryLogoT");
    GeometryLogoB = ((Geometry)this.FindResource("GeometryLogoBitcoin")).Clone();
    GeometryLogoB.Transform = new MatrixTransform(Matrix.CreateTranslation(-GeometryLogoB.Bounds.Center) * Matrix.CreateScale(HEIGHT_LOGO_B / GeometryLogoB.Bounds.Height, HEIGHT_LOGO_B / GeometryLogoB.Bounds.Height) * Matrix.CreateTranslation(CenterLogoB));
    BossLeft = new Boss(71.5, LEFT_OPENING, 73, LEFT_OPENING, 0, CreateBrushAlong("BrushMetal", new Point(LEFT_OPENING - SLANT * RADIUS_BOSS, 0), new Point(LEFT_OPENING + SLANT * RADIUS_BOSS, 0)));
    BossRight = new Boss(174.25, 179.25, RIGHT_OPENING, 179.5, DEPTH_FRAME, CreateBrushAlong("BrushMetal", new Point(179.25 - SLANT * RADIUS_BOSS, 0), new Point(179.25 + SLANT * RADIUS_BOSS, 0)));

    Geometry window = StreamGeometry.Parse("M99,52 H149 V98 H99 Z");

    FaceLocker = new DrawingGroup
    {
      Children =
      {
        new GeometryDrawing { Geometry = StreamGeometry.Parse("M92,34 H156 V118 H92 Z"), Brush = BrushHousing, Pen = new Pen(BrushOpening, 0.3) },
        new GeometryDrawing { Geometry = window, Brush = BrushWindow },
        new GeometryDrawing { Geometry = StreamGeometry.Parse("M95,37 H153 V115 H95 Z M99,52 H149 V98 H99 Z"), Brush = BrushSteel, Pen = PenStrokeRound },
        new GeometryDrawing { Geometry = StreamGeometry.Parse("M98.7,98.3 H149.3 V51.7"), Pen = new Pen(new SolidColorBrush(Colors.White, 0.5), 0.4) },
        new GeometryDrawing { Geometry = StreamGeometry.Parse("M96.6,39.5 A0.9,0.9 0 1 1 98.4,39.5 A0.9,0.9 0 1 1 96.6,39.5 Z M149.6,39.5 A0.9,0.9 0 1 1 151.4,39.5 A0.9,0.9 0 1 1 149.6,39.5 Z"), Brush = BrushBolt, Pen = PenStrokeThin },
        new GeometryDrawing { Geometry = StreamGeometry.Parse("F1 M116.86,38.15 A2.64,5.8 0 0 1 116.86,49.75 A2.64,5.8 0 0 1 116.86,38.15 Z M116.54,38.75 A1.96,5.2 0 0 0 116.54,49.15 A1.96,5.2 0 0 0 116.54,38.75 Z M121.64,46.99 A2.64,5.8 120 0 1 111.6,41.19 A2.64,5.8 120 0 1 121.64,46.99 Z M121.28,46.41 A1.96,5.2 120 0 0 112.28,41.21 A1.96,5.2 120 0 0 121.28,46.41 Z M111.6,46.71 A2.64,5.8 -120 0 1 121.64,40.91 A2.64,5.8 -120 0 1 111.6,46.71 Z M112.28,46.69 A1.96,5.2 -120 0 0 121.28,41.49 A1.96,5.2 -120 0 0 112.28,46.69 Z M115.7,43.95 A1,1 0 0 1 117.7,43.95 A1,1 0 0 1 115.7,43.95 Z M116.98,39.16 A0.85,0.85 0 0 1 118.68,39.16 A0.85,0.85 0 0 1 116.98,39.16 Z M111.14,45.37 A0.85,0.85 0 0 1 112.84,45.37 A0.85,0.85 0 0 1 111.14,45.37 Z"), Brush = BrushStroke },
        new GeometryDrawing { Geometry = StreamGeometry.Parse("M125.47,41.67 H136.25 M134.18,39.6 L136.25,41.67 L134.18,43.74 M136.25,46.23 H125.47 M127.54,44.16 L125.47,46.23 L127.54,48.3"), Pen = new Pen(BrushStroke, 1.215, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round) },
        DisplayLocker,
        new GeometryDrawing { Geometry = window, Brush = new SolidColorBrush(((ISolidColorBrush)BrushTintGlass).Color, 0.12) },
        new GeometryDrawing { Geometry = window, Brush = (IBrush)this.FindResource("BrushGlass") }
      }
    };
  }

  void UpdateDisplay()
  {
    DisplayLocker.Children.Clear();

    if (Locker?.AtomicSwapShown is AtomicSwap atomicSwap)
    {
      (string caption, string unit, IBrush brush) = atomicSwap.State switch
      {
        AtomicSwap.StateAtomicSwap.Open => ("refund in", "Bitcoin", BrushDisplayWaiting),
        AtomicSwap.StateAtomicSwap.Reserved => ("to pay at least", "Bitcoin", BrushDisplayWaiting),
        AtomicSwap.StateAtomicSwap.Paid => ("paid", null, BrushDisplayPaid),
        AtomicSwap.StateAtomicSwap.Released => ("released", null, BrushDisplayPaid),
        AtomicSwap.StateAtomicSwap.Refunded => ("refunded", null, BrushDisplay),
        AtomicSwap.StateAtomicSwap.Deleted => ("deleted", null, BrushDisplay),
        _ => ("refund in", "BToken", BrushDisplayWaiting)
      };

      string iD = atomicSwap.IDCustomToken;
      string textValue = iD == null ? $"{UnitBToken.FormatNumberBTK(atomicSwap.Value)} BTK" : atomicSwap.TextValue().Replace(iD, $"{iD[..4]}...{iD[^4..]}");

      WriteDisplay(textValue, LEFT_DISPLAY, 60, 8, FontWeight.Bold, BrushDisplay);
      WriteDisplay($"{Locker.FormatCoins(atomicSwap.AmountBitcoin)} BTC", LEFT_DISPLAY, 68.2, 8, FontWeight.Bold, BrushDisplay);
      WriteDisplay($"block {atomicSwap.HeightCreated}", LEFT_DISPLAY, 75, 6, FontWeight.Normal, BrushDisplayDim);
      WriteDisplay(caption, LEFT_DISPLAY, 83.2, 6, FontWeight.Normal, brush);

      if (atomicSwap.Countdown is int countdown)
      {
        double right = WriteDisplay(countdown.ToString(), LEFT_DISPLAY, 95.6, 13.5, FontWeight.Bold, brush);

        WriteDisplay(unit, right + 2, 89.8, 5.8, FontWeight.Normal, brush);
        WriteDisplay(countdown == 1 ? "block" : "blocks", right + 2, 95.6, 5.8, FontWeight.Normal, brush);
      }
    }

    InvalidateVisual();
  }

  double WriteDisplay(string text, double x, double yBaseline, double size, FontWeight weight, IBrush brush)
  {
    FormattedText formattedText = new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(TextElement.GetFontFamily(this), weight: weight), size, brush);

    if (formattedText.Width > RIGHT_DISPLAY - x)
      formattedText.SetFontSize(size * (RIGHT_DISPLAY - x) / formattedText.Width);

    DisplayLocker.Children.Add(new GeometryDrawing { Geometry = formattedText.BuildGeometry(new Point(x, yBaseline - formattedText.Baseline)), Brush = brush });

    return x + formattedText.Width;
  }

  IBrush CreateBrushAlong(string keyPattern, Point start, Point end)
  {
    LinearGradientBrush brush = new()
    {
      StartPoint = new RelativePoint(start, RelativeUnit.Absolute),
      EndPoint = new RelativePoint(end, RelativeUnit.Absolute)
    };

    brush.GradientStops.AddRange(((LinearGradientBrush)this.FindResource(keyPattern)).GradientStops.Select(stop => new GradientStop(stop.Color, stop.Offset)));

    return brush;
  }

  void Press(object sender, PointerPressedEventArgs e)
  {
    YStart = e.GetPosition(this).Y;
    SamplesPointer = [(e.Timestamp, YStart)];
    IsPressed = true;
    IsDragging = false;
  }

  void Drag(object sender, PointerEventArgs e)
  {
    if (!IsPressed)
      return;

    double y = e.GetPosition(this).Y;

    SamplesPointer.Add((e.Timestamp, y));

    while (SamplesPointer.Count > 2 && e.Timestamp - SamplesPointer[0].Time > MILLISECONDS_SAMPLES)
      SamplesPointer.RemoveAt(0);

    if (IsDragging)
    {
      Angle = Math.Clamp(AngleStart - (y - YStart) * DEGREES_PER_UNIT, AngleRest - 180, AngleRest + 180);
      return;
    }

    if (Math.Abs(y - YStart) < DISTANCE_DRAG)
      return;

    IsDragging = true;
    YStart = y;
    AngleStart = Angle;
    Transitions = null;
    Angle = AngleStart;
    e.Pointer.Capture(this);
  }

  void Release()
  {
    if (!IsPressed)
      return;

    IsPressed = false;

    if (!IsDragging)
      return;

    (ulong timeFirst, double yFirst) = SamplesPointer[0];
    (ulong timeLast, double yLast) = SamplesPointer[^1];
    double speed = timeLast > timeFirst ? (yFirst - yLast) * 1000 / (timeLast - timeFirst) : 0;
    double offset = Angle - AngleRest;
    int direction = Math.Sign(offset);

    IsDragging = false;

    if (Math.Abs(offset) > SHARE_SWIPE * 180 || direction * speed > SPEED_FLICK)
      AngleRest += direction * 180;

    Transitions = TransitionsSettle;
    Angle = AngleRest;
  }

  static Projection CreateProjection(double degrees, double slantX, double slantY, double slantDepthX, double slantDepthY)
  {
    double radians = degrees * Math.PI / 180;

    return new Projection(Math.Sin(radians), Math.Cos(radians), slantX, slantY, slantDepthX, slantDepthY);
  }

  static Point Project(double x, double y, double z, Projection projection)
  {
    double turnY = y * projection.Sin;
    double turnZ = z * projection.Cos;

    return new Point(
      x - projection.SlantX * turnY - projection.SlantDepthX * turnZ,
      AXIS + y * projection.Cos - z * projection.Sin + projection.SlantY * turnY + projection.SlantDepthY * turnZ);
  }

  static Point ProjectBody(double x, double y, double depth, Projection projection)
  {
    return new Point(
      x - projection.SlantX * y * projection.Sin - depth * projection.Cos,
      AXIS + y * projection.Cos + projection.SlantY * y * projection.Sin + depth * (projection.Cos - projection.Sin) - DEPTH_FRAME * Math.Abs(projection.Cos));
  }

  static Point ProjectCylinder(double x, double radius, double angle, Projection projection)
  {
    return Project(x, radius * Math.Sin(angle), radius * Math.Cos(angle), projection);
  }

  static Vector3 TurnNormal(Vector3 normal, Projection projection)
  {
    return new Vector3(normal.X, (float)(normal.Y * projection.Cos - normal.Z * projection.Sin), (float)(normal.Y * projection.Sin + normal.Z * projection.Cos));
  }

  static double Shade(Vector3 normal)
  {
    return Vector3.Dot(normal, TowardLight);
  }

  static Matrix CreateMatrix(Func<double, double, Point> map, double x, double y)
  {
    Point origin = map(x, y);
    Vector alongX = map(x + 1, y) - origin;
    Vector alongY = map(x, y + 1) - origin;

    return new Matrix(alongX.X, alongX.Y, alongY.X, alongY.Y, origin.X - alongX.X * x - alongY.X * y, origin.Y - alongX.Y * x - alongY.Y * y);
  }

  static List<Point> CreateRoundedRect(double left, double top, double right, double bottom, double radius, int countSteps)
  {
    List<Point> points = [];

    foreach ((double x, double y, double angleStart) in new[] { (right - radius, top + radius, -Math.PI / 2), (right - radius, bottom - radius, 0), (left + radius, bottom - radius, Math.PI / 2), (left + radius, top + radius, Math.PI) })
      for (int i = 0; i <= countSteps; i++)
      {
        double angle = angleStart + Math.PI / 2 * i / countSteps;
        points.Add(new Point(x + radius * Math.Cos(angle), y + radius * Math.Sin(angle)));
      }

    return points;
  }

  static (double Y, double Z)[] CreateSection(double radius, double scaleBack, int count)
  {
    return Enumerable.Range(0, count)
      .Select(i => -Math.PI / 2 + 2 * Math.PI * i / count)
      .Select(angle => (radius * Math.Sin(angle), radius * Math.Cos(angle) * (Math.Cos(angle) < 0 ? scaleBack : 1)))
      .ToArray();
  }

  static List<Point> ProjectSection(double x, (double Y, double Z)[] section, Projection projection)
  {
    return section.Select(point => Project(x, point.Y, point.Z, projection)).ToList();
  }

  static List<Point> FindHullPrism(double left, double right, (double Y, double Z)[] section, Projection projection)
  {
    return Nozzle.FindHull(ProjectSection(left, section, projection).Concat(ProjectSection(right, section, projection)));
  }

  static List<Point> ClipRight(List<Point> points, double xMax)
  {
    List<Point> pointsClipped = [];

    for (int i = 0; i < points.Count; i++)
    {
      Point a = points[i];
      Point b = points[(i + 1) % points.Count];

      if (a.X <= xMax)
        pointsClipped.Add(a);

      if (a.X <= xMax != b.X <= xMax)
        pointsClipped.Add(new Point(xMax, a.Y + (b.Y - a.Y) * (xMax - a.X) / (b.X - a.X)));
    }

    return pointsClipped;
  }

  static double MeasureArea(List<Point> points)
  {
    double area = 0;

    for (int i = 0; i < points.Count; i++)
      area += points[i].X * points[(i + 1) % points.Count].Y - points[(i + 1) % points.Count].X * points[i].Y;

    return area / 2;
  }

  static Geometry CreatePolygon(IEnumerable<IList<Point>> polygons, FillRule fillRule = FillRule.NonZero)
  {
    StreamGeometry geometry = new();

    using (StreamGeometryContext context = geometry.Open())
    {
      context.SetFillRule(fillRule);

      foreach (IList<Point> points in polygons.Where(points => points.Count > 1))
      {
        context.BeginFigure(points[0], true);

        foreach (Point point in points.Skip(1))
          context.LineTo(point);

        context.EndFigure(true);
      }
    }

    return geometry;
  }

  static Geometry CreatePolyline(IEnumerable<IList<Point>> lines)
  {
    StreamGeometry geometry = new();

    using (StreamGeometryContext context = geometry.Open())
      foreach (IList<Point> points in lines.Where(points => points.Count > 1))
      {
        context.BeginFigure(points[0], false);

        foreach (Point point in points.Skip(1))
          context.LineTo(point);

        context.EndFigure(false);
      }

    return geometry;
  }

  static Geometry CreateExcluded(IList<Point> polygon)
  {
    return CreatePolygon([[new Point(-50, -50), new Point(310, -50), new Point(310, 210), new Point(-50, 210)], polygon], FillRule.EvenOdd);
  }

  static IBrush CreateBrushRamp(double value)
  {
    double share = Math.Clamp((value + 0.4) / 1.3, 0, 1);

    byte Mix(byte dark, byte bright)
    {
      return (byte)Math.Round(dark + (bright - dark) * share, MidpointRounding.AwayFromZero);
    }

    return new SolidColorBrush(Color.FromRgb(Mix(ColorStroke.R, ColorRampBright.R), Mix(ColorStroke.G, ColorRampBright.G), Mix(ColorStroke.B, ColorRampBright.B)));
  }

  static IBrush CreateBrushMask(Matrix transform, double yStart, double yEnd, params (double Y, double Alpha)[] stops)
  {
    LinearGradientBrush brush = new()
    {
      StartPoint = new RelativePoint(0, yStart, RelativeUnit.Absolute),
      EndPoint = new RelativePoint(0, yEnd, RelativeUnit.Absolute),
      Transform = new MatrixTransform(transform),
      TransformOrigin = new RelativePoint(0, 0, RelativeUnit.Absolute)
    };

    brush.GradientStops.AddRange(stops.Select(stop => new GradientStop(Color.FromArgb((byte)Math.Round(255 * stop.Alpha), 255, 255, 255), (stop.Y - yStart) / (yEnd - yStart))));

    return brush;
  }

  static void DrawShade(DrawingContext context, Geometry geometry, double delta)
  {
    if (Math.Abs(delta) < 0.01)
      return;

    context.DrawGeometry(delta > 0 ? new SolidColorBrush(Colors.White, delta * 0.35) : new SolidColorBrush(Colors.Black, -delta * 0.45), null, geometry);
  }

  static IEnumerable<Face> FindFacesBox(double left, double right, double top, double bottom, double back, double front, Projection projection)
  {
    Point P(double x, double y, double z)
    {
      return Project(x, y, z, projection);
    }

    Face[] faces =
    [
      new(Side.Front, Vector3.UnitZ, [P(left, top, front), P(right, top, front), P(right, bottom, front), P(left, bottom, front)]),
      new(Side.Top, -Vector3.UnitY, [P(left, top, back), P(right, top, back), P(right, top, front), P(left, top, front)]),
      new(Side.Bottom, Vector3.UnitY, [P(left, bottom, front), P(right, bottom, front), P(right, bottom, back), P(left, bottom, back)]),
      new(Side.Right, Vector3.UnitX, [P(right, top, front), P(right, top, back), P(right, bottom, back), P(right, bottom, front)])
    ];

    return faces.Where(face => MeasureArea(face.Points) > 0.01);
  }

  static List<Point> FindGlass(Projection projection)
  {
    return FindHullPrism(LEFT_FUNCTION, RIGHT_FUNCTION, SectionGlass, projection);
  }

  static IEnumerable<Face> FindFacesHousing(Projection projection)
  {
    return FindFacesBox(LEFT_FUNCTION, RIGHT_FUNCTION, -HALF_HEIGHT_HOUSING, HALF_HEIGHT_HOUSING, 0, DEPTH_HOUSING, projection);
  }

  static IEnumerable<List<Point>> FindOutlines(Function function, double degrees)
  {
    return function == Function.Miner
      ? [FindGlass(CreateProjection(degrees, SLANT, 0, SLANT, 0))]
      : FindFacesHousing(CreateProjection(degrees, SLANT, 0, SLANT_HOUSING, SLANT_HOUSING)).Select(face => face.Points);
  }

  static List<Point> FindAreaButtons(Projection projection)
  {
    return [.. new[] { new Point(77.25, 9), new Point(175.25, 9), new Point(175.25, 58), new Point(77.25, 58) }.Select(point => Project(point.X, point.Y, DEPTH_HOUSING, projection))];
  }

  static (List<Point> Outer, List<Point> Inner) FindRing(Projection projection, double depth, double depthInner)
  {
    return (
      OutlineFrame.Select(point => ProjectBody(point.X, point.Y, depth, projection)).ToList(),
      OutlineOpening.AsEnumerable().Reverse().Select(point => ProjectBody(point.X, point.Y, depthInner, projection)).ToList());
  }

  static List<Point> FindOutlinePlate(Projection projection)
  {
    return Nozzle.FindHull(OutlineCast.SelectMany(point => new[] { Project(point.X, point.Y, THICKNESS_PLATE, projection), Project(point.X, point.Y, -THICKNESS_PLATE, projection) }));
  }

  static List<Point> FindNear(Projection projection, double distanceMin)
  {
    if (Math.Abs(projection.Sin) <= 0.001)
      return [];

    List<Point> points = OutlinePlate
      .Where(point => point.Y * projection.Sin > 0 && Math.Abs(point.Y) >= distanceMin)
      .Concat([new Point(LEFT_OPENING, distanceMin * Math.Sign(projection.Sin)), new Point(RIGHT_OPENING, distanceMin * Math.Sign(projection.Sin))])
      .SelectMany(point => new[] { Project(point.X, point.Y, THICKNESS_PLATE, projection), Project(point.X, point.Y, -THICKNESS_PLATE, projection) })
      .ToList();

    return points.Count > 2 ? Nozzle.FindHull(points) : [];
  }

  static List<List<Point>> FindArcs(double x, double radius, double angleTurn, Projection projection, bool isFar)
  {
    List<List<Point>> arcs = [];
    List<Point> arc = null;

    for (int i = 0; i <= COUNT_STEPS_ARC; i++)
    {
      double angle = -Math.PI / 2 + Math.PI * i / COUNT_STEPS_ARC;

      if (Math.Cos(angle - angleTurn) >= 0 != isFar)
      {
        if (arc == null)
          arcs.Add(arc = []);

        arc.Add(ProjectCylinder(x, radius, angle, projection));
      }
      else
        arc = null;
    }

    return arcs;
  }

  static (double X, double Angle)[][] SamplePickaxe()
  {
    return PICKAXE.Split('M', StringSplitOptions.RemoveEmptyEntries)
      .Select(part =>
      {
        Geometry geometry = StreamGeometry.Parse("M" + part);
        double length = geometry.ContourLength;
        int count = Math.Max(24, (int)Math.Round(length * 1.5, MidpointRounding.AwayFromZero));

        return Enumerable.Range(0, count)
          .Select(i =>
          {
            geometry.TryGetPointAtDistance(length * i / count, out Point point);
            double angle = Math.Asin(Math.Clamp((point.Y - AXIS) / RADIUS_MINER, -1, 1));

            return (point.X + SLANT * RADIUS_MINER * Math.Cos(angle), angle);
          })
          .ToArray();
      })
      .ToArray();
  }

  static double FindWeightSide(int sign, Projection projection)
  {
    return sign * projection.Sin >= 0 ? 1 : Math.Max(0, 1 - Math.Abs(projection.Sin) / 0.35);
  }

  public override void Render(DrawingContext context)
  {
    (Function functionFront, double degreesFront) = FindFunction(isFront: true);
    (Function functionBack, double degreesBack) = FindFunction(isFront: false);
    Projection body = CreateProjection(Angle, SLANT, 0, SLANT, 0);
    double level = LevelAlarm == null ? 0 : OpacityGlow;
    Color colorGlow = BrushGlow is ISolidColorBrush brushGlow ? brushGlow.Color : Colors.Transparent;

    if (IsShadow)
    {
      RenderShadow(context, body, FindOutlines(functionFront, degreesFront).Concat(FindOutlines(functionBack, degreesBack)), level, colorGlow);
      return;
    }

    DrawingGroup frame = CreateFrame(body, level, colorGlow);
    Geometry excludedNear = CreateExcluded(FindNear(body, 0));
    Geometry excludedNearOuter = CreateExcluded(FindNear(body, RADIUS_BOSS));

    void DrawFunction(Function function, double degrees)
    {
      switch (function)
      {
        case Function.Miner:
          DrawMiner(context, degrees);
          break;

        case Function.Locker:
          DrawLocker(context, degrees);
          break;

        default:
          DrawMint(context, degrees);
          break;
      }
    }

    context.DrawGeometry(Brushes.Transparent, null, GeometryHit);

    using (context.PushClip(new Rect(34.562, 40, 39.438, 60)))
    {
      context.DrawGeometry(BrushPipe, null, GeometryPipeTXPool);
      context.DrawGeometry(null, PenStrokeThin, GeometryEdgePipeTXPool);
      context.DrawLine(PenShinePipe, new Point(42.962, 58.4), new Point(101.45, 58.4));
    }

    DrawFunction(functionBack, degreesBack);
    DrawBossBody(context, BossLeft, Rest, SectionBoss);
    DrawPlate(context, body, functionFront == Function.Miner ? level : 0, colorGlow);
    frame.Draw(context);
    DrawFunction(functionFront, degreesFront);

    using (context.PushGeometryClip(excludedNear))
      DrawBoss(context, BossLeft, body, CreateProjection(degreesFront, SLANT, 0, SLANT, 0));

    using (context.PushGeometryClip(excludedNearOuter))
      DrawBoss(context, BossRight, body, null);

    if (Math.Abs(body.Sin) >= 1e-4)
    {
      int side = Math.Sign(body.Sin);
      List<Point> pointsNear = [];

      foreach (double y in new[] { 19.5, 80 })
        foreach (double x in new[] { 0.0, 260 })
          foreach (double depth in new[] { -DEPTH_FRAME, DEPTH_FRAME })
            pointsNear.Add(ProjectBody(x, side * y, depth, body));

      using (context.PushGeometryClip(CreatePolygon([Nozzle.FindHull(pointsNear)])))
        frame.Draw(context);
    }

    using (context.PushGeometryClip(excludedNear))
      DrawJunction(context, BossLeft, body, frame, level, colorGlow);

    using (context.PushGeometryClip(excludedNearOuter))
      DrawJunction(context, BossRight, body, frame, level, colorGlow);

    using (context.PushGeometryClip(excludedNear))
    using (context.PushOpacityMask(BrushFadeStub, GeometryStubLeft.Bounds.Inflate(1)))
    {
      context.DrawGeometry(BrushPipe, null, GeometryStubLeft);
      context.DrawGeometry(null, PenStrokeThin, GeometryEdgeStubLeft);
      context.DrawLine(PenShinePipe, new Point(77.5, 58.4), new Point(82.25, 58.4));
    }

    DrawBoxMetal(context, 179.25, 211.5, HALF_HEIGHT_DUCT, 1, CreateProjection(0, SLANT, SLANT, SLANT, SLANT));
  }

  void RenderShadow(DrawingContext context, Projection body, IEnumerable<List<Point>> outlines, double level, Color colorGlow)
  {
    (List<Point> outer, List<Point> inner) = FindRing(body, 0, 0);
    Geometry silhouette = CreatePolygon(new List<IList<Point>> { outer, inner, FindOutlinePlate(body), RectStubRight }.Concat(outlines));

    using (context.PushTransform(Matrix.CreateTranslation(-10, 10)))
    using (context.PushEffect(new BlurEffect { Radius = RADIUS_BLUR_SHADOW }, silhouette.Bounds))
      context.DrawGeometry(BrushShadow, null, silhouette);

    if (level <= 0)
      return;

    Geometry halo = CreatePolygon([outer]);

    using (context.PushEffect(new BlurEffect { Radius = RADIUS_BLUR_HALO }, halo.Bounds))
      context.DrawGeometry(new SolidColorBrush(colorGlow, level * 0.6), null, halo);
  }

  DrawingGroup CreateFrame(Projection projection, double level, Color colorGlow)
  {
    int sign = projection.Cos >= 0 ? 1 : -1;
    DrawingGroup frame = new();

    Geometry CreateRing(double depth, double depthInner)
    {
      (List<Point> outer, List<Point> inner) = FindRing(projection, depth, depthInner);

      return CreatePolygon([outer, inner], FillRule.EvenOdd);
    }

    List<Point> CreateLine(double x, double yStart, double yEnd)
    {
      int count = (int)Math.Ceiling(Math.Abs(yEnd - yStart) / 2);

      return Enumerable.Range(0, count + 1).Select(i => ProjectBody(x, yStart + (yEnd - yStart) * i / count, sign * DEPTH_FRAME, projection)).ToList();
    }

    for (int i = 0; i <= 8; i++)
    {
      double depth = -sign * (DEPTH_FRAME - 2 * DEPTH_FRAME * i / 8);

      frame.Children.Add(new GeometryDrawing { Geometry = CreateRing(depth, depth * sign < 0 ? 0 : depth), Brush = i == 0 ? BrushFrameBack : BrushBar });
    }

    Geometry front = CreateRing(sign * DEPTH_FRAME, sign * DEPTH_FRAME);
    double delta = Shade(TurnNormal(new Vector3(0, 0, sign), projection)) - Shade(Vector3.UnitZ);

    frame.Children.Add(new GeometryDrawing { Geometry = front, Brush = BrushFrame, Pen = PenStrokeRound });

    if (Math.Abs(delta) >= 0.01)
      frame.Children.Add(new GeometryDrawing { Geometry = front, Brush = delta > 0 ? new SolidColorBrush(Colors.White, delta * 0.35) : new SolidColorBrush(Colors.Black, -delta * 0.45) });

    frame.Children.Add(new GeometryDrawing
    {
      Geometry = CreatePolyline([CreateLine(179.5 - 0.3, TOP_OPENING - WIDTH_FRAME + 10, BOTTOM_OPENING + WIDTH_FRAME - 10), CreateLine(LEFT_OPENING + 0.3, TOP_OPENING + RADIUS_OPENING, BOTTOM_OPENING - RADIUS_OPENING)]),
      Pen = new Pen(new SolidColorBrush(Colors.White, 0.3 * Math.Abs(projection.Cos)), 0.4, lineCap: PenLineCap.Round)
    });

    if (level > 0)
    {
      (List<Point> outer, List<Point> inner) = FindRing(projection, 0, 0);
      (List<Point> outerFront, List<Point> innerFront) = FindRing(projection, sign * DEPTH_FRAME, sign * DEPTH_FRAME);

      frame.Children.Add(new GeometryDrawing { Geometry = CreatePolygon([outer, inner, outerFront, innerFront]), Brush = new SolidColorBrush(colorGlow, level * 0.85) });
    }

    return frame;
  }

  void DrawPlate(DrawingContext context, Projection projection, double level, Color colorGlow)
  {
    List<Point> faceFront = OutlineCast.Select(point => Project(point.X, point.Y, THICKNESS_PLATE, projection)).ToList();
    List<Point> faceBack = OutlineCast.Select(point => Project(point.X, point.Y, -THICKNESS_PLATE, projection)).ToList();
    bool isFrontShown = projection.Cos >= 0;
    Geometry outline = CreatePolygon([Nozzle.FindHull(faceFront.Concat(faceBack))]);
    Geometry face = CreatePolygon([isFrontShown ? faceFront : faceBack]);
    Geometry rim = CreatePolygon([OutlineOpening.Select(point => ProjectBody(point.X, point.Y, 0, projection)).ToList()]);

    context.DrawGeometry(CreateBrushRamp(Shade(TurnNormal(new Vector3(0, projection.Sin >= 0 ? 1 : -1, 0), projection)) * 0.8), PenStrokePlate, outline);
    context.DrawGeometry(BrushFrame, null, face);
    DrawShade(context, face, Shade(TurnNormal(new Vector3(0, 0, isFrontShown ? 1 : -1), projection)) - Shade(Vector3.UnitZ));

    using (context.PushGeometryClip(rim))
    using (context.PushEffect(new BlurEffect { Radius = RADIUS_BLUR_FILLET }, rim.Bounds))
      context.DrawGeometry(null, PenFillet, rim);

    if (level > 0)
      context.DrawGeometry(new SolidColorBrush(colorGlow, level * 0.4), null, outline);
  }

  void DrawBoxMetal(DrawingContext context, double left, double right, double halfHeight, double scaleBack, Projection projection)
  {
    foreach (Face face in FindFacesBox(left, right, -halfHeight, halfHeight, -halfHeight * scaleBack, halfHeight, projection))
    {
      Vector3 normal = TurnNormal(face.Normal, projection);
      Geometry geometry = CreatePolygon([face.Points]);

      context.DrawGeometry(face.Side == Side.Right ? BrushMetalTop : CreateBrushRamp(Shade(normal)), PenStrokeBox, geometry);

      if (face.Side == Side.Right)
        continue;

      double weightLying = Math.Clamp((normal.Z - 0.55) / 0.4, 0, 1);
      double weightTop = Math.Clamp((-normal.Y - 0.55) / 0.4, 0, 1);

      if (weightLying > 0)
        using (context.PushOpacity(weightLying))
          context.DrawGeometry(BrushMetalLying, null, geometry);

      if (weightTop > 0)
        using (context.PushOpacity(weightTop))
          context.DrawGeometry(BrushMetalTop, null, geometry);
    }
  }

  void DrawFlangeDuct(DrawingContext context, double xFlange, double degrees)
  {
    Projection projection = CreateProjection(degrees, SLANT, 0, SLANT, SLANT);

    DrawBoxMetal(context, xFlange - 1, xFlange, HALF_HEIGHT_FLANGE, 0, projection);

    foreach ((double xHole, double yHole) in HolesFlange)
    {
      double z = HALF_HEIGHT_FLANGE - 2 * HALF_HEIGHT_FLANGE * (xHole + 1.05) / 6.58;
      double y = 61.04 + yHole - AXIS - SLANT * z;

      if (z < 0)
        continue;

      context.DrawGeometry(BrushHole, null, CreatePolygon([Enumerable.Range(0, 10)
        .Select(k => 2 * Math.PI * k / 10)
        .Select(angle => Project(xFlange, y + 1.08 * Math.Sin(angle), z + 1.08 * Math.Cos(angle) * 0.9, projection))
        .ToList()]));
    }

    DrawBoxMetal(context, xFlange, RIGHT_DUCT, HALF_HEIGHT_DUCT, 0, projection);
  }

  void DrawPipe(DrawingContext context, double right, double degrees, double xShineEnd, double xCut)
  {
    Projection projection = CreateProjection(degrees, SLANT, 0, SLANT, 0);
    List<Point> hull = ClipRight(FindHullPrism(74, right, SectionPipe, projection), xCut);
    double fade = Math.Clamp((57 - hull.Min(point => point.Y)) / 1.5, 0, 1);

    context.DrawGeometry(BrushPipe, PenStrokeThin, CreatePolygon([hull]));

    if (fade > 0)
      using (context.PushOpacity(fade))
        context.DrawLine(PenShinePipe, new Point(77, 58.4), new Point(xShineEnd, 58.4));
  }

  void DrawMiner(DrawingContext context, double degrees)
  {
    Projection projection = CreateProjection(degrees, SLANT, 0, SLANT, 0);
    double glow = OpacityGlow * Math.Max(0, projection.Cos);
    double angleTurn = degrees * Math.PI / 180;
    List<Point> glass = FindGlass(projection);
    List<Point> capRight = ProjectSection(RIGHT_FUNCTION, SectionGlass, projection);
    List<Point> faceFlange = ProjectSection(LEFT_FUNCTION, SectionFlange, projection);
    double[] xsBand = [LEFT_FUNCTION + 8, RIGHT_FUNCTION - 8];
    Geometry geometryGlass = CreatePolygon([glass]);
    Geometry bands = CreatePolyline(xsBand.SelectMany(x => FindArcs(x, RADIUS_MINER, angleTurn, projection, false)));
    Geometry bandsFar = CreatePolyline(xsBand.SelectMany(x => FindArcs(x, RADIUS_MINER, angleTurn, projection, true)));

    PartsPickaxe ??= SamplePickaxe();

    double shareNear = PartsPickaxe.SelectMany(part => part).Average(point => Math.Cos(point.Angle - angleTurn) > 0 ? 1 : 0);
    Geometry pickaxe = CreatePolygon(PartsPickaxe.Select(part => (IList<Point>)part.Select(point => ProjectCylinder(point.X, RADIUS_MINER, point.Angle, projection)).ToList()));

    void DrawPlasma(bool isFar)
    {
      if (OpacityPlasma <= 0)
        return;

      Geometry ring = CreatePolyline(FindArcs(CENTER_FUNCTION, RADIUS_RING_PLASMA, angleTurn, projection, isFar));

      using (context.PushGeometryClip(geometryGlass))
      using (context.PushOpacity(OpacityPlasma))
      using (context.PushEffect(new BlurEffect { Radius = RADIUS_BLUR_PLASMA }, ring.Bounds.Inflate(THICKNESS_PLASMA / 2)))
        context.DrawGeometry(null, new Pen(BrushPlasma, THICKNESS_PLASMA), ring);
    }

    if (glow > 0)
    {
      Geometry halo = CreatePolygon([FindHullPrism(LEFT_FUNCTION - 4, RIGHT_FUNCTION + 4, SectionHalo, projection)]);

      using (context.PushEffect(new BlurEffect { Radius = RADIUS_BLUR_HALO }, halo.Bounds))
      using (context.PushOpacity(glow))
        context.DrawGeometry(BrushGlow, null, halo);
    }

    DrawPipe(context, LEFT_FUNCTION - 4, degrees, LEFT_FUNCTION - 4.25, LEFT_FUNCTION - 4.25);
    context.DrawGeometry(BrushMetalLying, PenStrokeRound, CreatePolygon([Nozzle.FindHull(ProjectSection(LEFT_FUNCTION - 2.4, SectionFlange, projection).Concat(faceFlange)), faceFlange], FillRule.EvenOdd));
    context.DrawGeometry(BrushMetal, PenStrokeThin, CreatePolygon([faceFlange]));
    context.DrawGeometry(BrushOpening, null, CreatePolygon([ProjectSection(LEFT_FUNCTION, SectionMouth, projection)]));

    for (int i = 0; i < 8; i++)
    {
      double angle = Math.PI * i / 4;
      double y = -18 * Math.Cos(angle);
      double z = -16.5 * Math.Sin(angle);

      if (z < 0)
        continue;

      context.DrawGeometry(BrushBolt, PenStrokeHair, CreatePolygon([Enumerable.Range(0, 8)
        .Select(k => 2 * Math.PI * k / 8)
        .Select(angleBolt => Project(LEFT_FUNCTION, y + 1.1 * Math.Sin(angleBolt), z + 1.5 * Math.Cos(angleBolt), projection))
        .ToList()]));
    }

    using (context.PushOpacity(0.6))
      context.DrawGeometry(BrushWindow, null, geometryGlass);

    using (context.PushOpacity(0.12))
      context.DrawGeometry(BrushTintGlass, null, geometryGlass);

    DrawPlasma(isFar: true);
    context.DrawGeometry(BrushDrum, null, CreatePolygon([FindHullPrism(LEFT_DRUM, RIGHT_FUNCTION, SectionDrum, projection)]));

    List<List<Point>> linesDrum = [.. new[] { -Math.PI / 4, 0, Math.PI / 4 }
      .Where(angle => Math.Cos(angle - angleTurn) > 0.05)
      .Select(angle => new List<Point> { ProjectCylinder(LEFT_DRUM, RADIUS_DRUM, angle, projection), ProjectCylinder(RIGHT_FUNCTION, RADIUS_DRUM, angle, projection) })];

    for (double x = LEFT_DRUM; x < RIGHT_FUNCTION; x += 10)
      linesDrum.AddRange(FindArcs(x, RADIUS_DRUM, angleTurn, projection, false));

    context.DrawGeometry(null, PenStrokeDrum, CreatePolyline(linesDrum));
    context.DrawGeometry(BrushMetal, null, CreatePolygon([ProjectSection(RIGHT_FUNCTION, SectionDrum, projection)]));
    DrawPlasma(isFar: false);
    context.DrawGeometry(BrushGlassMiner, null, CreatePolygon([glass, capRight], FillRule.EvenOdd));

    double shine = Math.Clamp((33 - glass.Min(point => point.Y)) / 2, 0, 1);

    if (shine > 0)
      using (context.PushOpacity(0.35 * shine))
        context.DrawLine(new Pen(BrushHighlightLying, 1.5, lineCap: PenLineCap.Round), new Point(LEFT_FUNCTION + 6, 36), new Point(RIGHT_FUNCTION - 6, 36));

    using (context.PushOpacity(0.25))
      context.DrawGeometry(null, new Pen(BrushSteel, 1.5), bandsFar);

    using (context.PushOpacity(0.7))
      context.DrawGeometry(null, new Pen(BrushSteel, 1.5), bands);

    using (context.PushOpacity(0.6))
      context.DrawGeometry(null, new Pen(BrushEdge, 0.5, lineCap: PenLineCap.Round), geometryGlass);

    using (context.PushOpacity(0.7 * shareNear + 0.25 * (1 - shareNear)))
      context.DrawGeometry(BrushSteel, null, pickaxe);

    context.DrawGeometry(BrushMetal, null, CreatePolygon([capRight]));

    using (context.PushOpacity(0.6))
      context.DrawGeometry(null, new Pen(BrushEdge, 0.5, lineCap: PenLineCap.Round), CreatePolyline(FindArcs(RIGHT_FUNCTION, RADIUS_MINER, angleTurn, projection, false)));

    DrawFlangeDuct(context, RIGHT_FUNCTION + 0.5, degrees);

    if (glow <= 0)
      return;

    using (context.PushOpacity(glow))
    {
      using (context.PushEffect(new BlurEffect { Radius = RADIUS_BLUR_GLOW }, bands.Bounds.Inflate(2)))
        context.DrawGeometry(null, PenGlowBlurred, bands);

      context.DrawGeometry(null, PenGlow, bands);
    }

    if (shareNear <= 0)
      return;

    using (context.PushRenderOptions(new RenderOptions { RequiresFullOpacityHandling = true }))
    using (context.PushOpacity(glow * shareNear))
    using (context.PushEffect(new BlurEffect { Radius = RADIUS_BLUR_GLOW }, pickaxe.Bounds.Inflate(1.25)))
      context.DrawGeometry(Brushes.White, PenGlowPickaxe, pickaxe);

    using (context.PushOpacity(glow * shareNear))
      context.DrawGeometry(Brushes.White, null, pickaxe);
  }

  void DrawHousing(DrawingContext context, double degrees, Projection projection, IBrush brushTop, IBrush brushSide, Action drawFront)
  {
    DrawPipe(context, LEFT_FUNCTION, degrees, LEFT_FUNCTION - SLANT_HOUSING * DEPTH_HOUSING, double.PositiveInfinity);

    foreach (Face face in FindFacesHousing(projection))
    {
      Geometry geometry = CreatePolygon([face.Points]);
      double delta = Shade(TurnNormal(face.Normal, projection)) - Shade(face.Side switch { Side.Front => Vector3.UnitZ, Side.Right => Vector3.UnitX, _ => -Vector3.UnitY });

      switch (face.Side)
      {
        case Side.Front:
          drawFront();
          break;

        case Side.Right:
          context.DrawGeometry(brushSide, PenStrokeHousing, geometry);
          context.DrawLine(PenShineHousing, Project(RIGHT_FUNCTION, -HALF_HEIGHT_HOUSING + 0.5, 0.5, projection), Project(RIGHT_FUNCTION, HALF_HEIGHT_HOUSING - 0.5, 0.5, projection));
          break;

        default:
          context.DrawGeometry(brushTop, PenStrokeHousing, geometry);
          break;
      }

      DrawShade(context, geometry, delta);
    }

    DrawFlangeDuct(context, RIGHT_FUNCTION + 1, degrees);
  }

  void DrawLocker(DrawingContext context, double degrees)
  {
    Projection projection = CreateProjection(degrees, SLANT, 0, SLANT_HOUSING, SLANT_HOUSING);
    bool isFrontShown = projection.Cos > 0;

    if (!isFrontShown)
      DrawButtons(context, projection, isFrontShown);

    DrawHousing(context, degrees, projection, BrushRailLip, BrushSideLocker, () =>
    {
      using (context.PushTransform(CreateMatrix((x, y) => Project(x + 2.25, y - 76, DEPTH_HOUSING, projection), 0, 0)))
        FaceLocker.Draw(context);
    });

    if (isFrontShown)
      DrawButtons(context, projection, isFrontShown);
  }

  void DrawButtons(DrawingContext context, Projection projection, bool isFrontShown)
  {
    foreach (int step in new[] { -1, 1 })
    {
      Point P(double x, double y, double height)
      {
        return Project(CENTER_BUTTONS + step * DISTANCE_BUTTON + x, Y_BUTTONS + y, DEPTH_HOUSING + height, projection);
      }

      List<Point> outlineFace = [.. OutlineButton.Select(point => P(point.X, point.Y, HEIGHT_BUTTON))];
      Geometry body = CreatePolygon([Nozzle.FindHull(OutlineButton.Select(point => P(point.X, point.Y, 0)).Concat(outlineFace))]);

      if (isFrontShown)
        using (context.PushTransform(Matrix.CreateTranslation(-2, 2)))
        using (context.PushEffect(new BlurEffect { Radius = RADIUS_BLUR_BUTTON }, body.Bounds))
          context.DrawGeometry(BrushShadow, null, body);

      context.DrawGeometry(BrushRailLip, PenStrokeHousing, body);

      if (!isFrontShown)
        continue;

      Geometry face = CreatePolygon([outlineFace]);

      context.DrawGeometry(BrushHousing, PenStrokeHousing, face);

      using (context.PushTransform(CreateMatrix((x, y) => P(step * x, y, HEIGHT_BUTTON), 0, 0)))
        context.DrawGeometry(Locker.ShiftAtomicSwapCommand.CanExecute(step) ? BrushDisplay : BrushBar, null, GeometryArrow);

      DrawShade(context, face, Shade(TurnNormal(Vector3.UnitZ, projection)) - Shade(Vector3.UnitZ));
    }
  }

  void DrawBossBody(DrawingContext context, Boss boss, Projection projection, (double Y, double Z)[] section)
  {
    context.DrawGeometry(BrushRimBoss, null, CreatePolygon([FindHullPrism(boss.Left, boss.Right, section, projection)]));
    context.DrawGeometry(boss.BrushCap, null, CreatePolygon([ProjectSection(boss.Right, section, projection)]));
  }

  void DrawBoss(DrawingContext context, Boss boss, Projection body, Projection? turn)
  {
    (double Y, double Z)[] section = turn == null ? SectionBoss : SectionBossHalf;
    Projection projection = turn ?? Rest;
    Geometry outline = CreatePolygon([FindHullPrism(boss.Left, boss.Right, section, projection), ProjectSection(boss.Right, section, projection)]);
    double xLeft = boss.FaceLeft - DEPTH_FRAME - RADIUS_FLARE + 0.1;
    double xRight = boss.FaceRight + boss.Back + RADIUS_FLARE - 0.1;
    Matrix matrix = CreateMatrix((x, y) => Project(x, y - AXIS, 0, body), boss.Right, AXIS);
    List<Point> band = [.. new[] { new Point(xLeft, -500), new Point(xRight, -500), new Point(xRight, 500), new Point(xLeft, 500) }.Select(point => point.Transform(matrix))];
    IBrush brushMask = CreateBrushMask(matrix, AXIS - 13, AXIS + 13, (AXIS - 13, 1 - FindWeightSide(-1, body)), (AXIS - 10, 1), (AXIS + 10, 1), (AXIS + 13, 1 - FindWeightSide(1, body)));

    DrawBossBody(context, boss, projection, section);

    using (context.PushGeometryClip(CreateExcluded(band)))
      context.DrawGeometry(null, PenStrokeRound, outline);

    using (context.PushGeometryClip(CreatePolygon([band])))
    using (context.PushOpacityMask(brushMask, outline.Bounds.Inflate(1)))
      context.DrawGeometry(null, PenStrokeRound, outline);
  }

  void DrawJunction(DrawingContext context, Boss boss, Projection body, DrawingGroup frame, double level, Color colorGlow)
  {
    double shareTurn = (body.Cos >= 0 ? 1 : -1) * Math.Min(1, Math.Abs(body.Cos) / 0.3);
    double widthCap = SLANT * RADIUS_BOSS;
    double edgeLeft = boss.FaceLeft - DEPTH_FRAME;
    double edgeRight = boss.FaceRight + boss.Back;
    double xSide = boss.FaceRight - DEPTH_FRAME;
    double xLeft = edgeLeft - RADIUS_FLARE;
    double xRight = edgeRight + RADIUS_FLARE;
    double low = RADIUS_BOSS - BELOW_FLARE;
    double shareLow = Math.Sqrt(1 - low * low / (RADIUS_BOSS * RADIUS_BOSS));
    double xLowLeft = Math.Min(xLeft, boss.Left - widthCap * shareLow);
    double xLowRight = Math.Max(xRight, boss.Right + widthCap * shareLow);

    (double Height, double Slope) Rise(double x)
    {
      if (x >= boss.Left && x <= boss.Right)
        return (RADIUS_BOSS, 0);

      double share = Math.Clamp((x - (x < boss.Left ? boss.Left : boss.Right)) / widthCap, -1, 1);
      double root = Math.Sqrt(1 - share * share);

      return (RADIUS_BOSS * root, Math.Abs(share) < 1 ? RADIUS_BOSS * share / (widthCap * root) : 0);
    }

    Point F(double x, double y)
    {
      return ProjectBody(x + DEPTH_FRAME, y - AXIS, DEPTH_FRAME * shareTurn, body);
    }

    Point S(double x, double y)
    {
      double depth = shareTurn * (boss.FaceRight - x);

      return ProjectBody(boss.FaceRight, y - AXIS + DEPTH_FRAME * shareTurn - depth, depth, body);
    }

    Point B(double x, double y)
    {
      double xBoss = Math.Clamp(x, boss.Left, boss.Right);

      return Project(xBoss, y - AXIS, shareTurn * (xBoss - x) / SLANT, body);
    }

    Matrix matrixFace = CreateMatrix(F, boss.Right, AXIS);
    double fadeTint = 1 - 0.2 / HEIGHT_TINT;
    IBrush brushTint = CreateBrushMask(matrixFace, AXIS - RADIUS_BOSS + 0.2, AXIS + RADIUS_BOSS - 0.2,
      (AXIS - RADIUS_BOSS + 0.2, 1), (AXIS - RADIUS_BOSS + 0.2, fadeTint), (AXIS - RADIUS_BOSS + HEIGHT_TINT, 0), (AXIS + RADIUS_BOSS - HEIGHT_TINT, 0), (AXIS + RADIUS_BOSS - 0.2, fadeTint), (AXIS + RADIUS_BOSS - 0.2, 1));

    foreach (int sign in new[] { -1, 1 })
    {
      double weight = FindWeightSide(sign, body);

      if (weight <= 0)
        continue;

      double Y(double height)
      {
        return AXIS + sign * height;
      }

      double yTop = Y(RADIUS_BOSS + ABOVE_FLARE - 0.3);
      double yOuter = Y(RADIUS_BOSS + ABOVE_FLARE);
      double yInner = Y(low);
      (double Height, double Slope) riseLeft = Rise(xLeft);
      (double Height, double Slope) riseRight = Rise(xRight);
      double controlLeft = Math.Min(RADIUS_BOSS + SPREAD_FLARE, riseLeft.Height - riseLeft.Slope * (edgeLeft - xLeft));
      double controlRight = Math.Min(RADIUS_BOSS + SPREAD_FLARE, riseRight.Height + riseRight.Slope * (edgeRight - xRight));
      Point startLeft = F(edgeLeft, Y(RADIUS_BOSS + SPREAD_FLARE));
      Point startRight = S(edgeRight, Y(RADIUS_BOSS + SPREAD_FLARE));
      Point endLeft = B(xLeft, Y(riseLeft.Height));
      Point endRight = B(xRight, Y(riseRight.Height));
      StreamGeometry rim = new();
      StreamGeometry cap = new();
      StreamGeometry flareFront = new();
      StreamGeometry flareBack = new();
      StreamGeometry lineLeft = new();
      StreamGeometry lineRight = new();

      using (StreamGeometryContext path = rim.Open())
      {
        path.SetFillRule(FillRule.NonZero);
        path.BeginFigure(F(edgeLeft, yTop), true);
        path.LineTo(F(xSide, yTop));
        path.LineTo(F(xSide, Y(RADIUS_BOSS - 1)));
        path.LineTo(F(edgeLeft, Y(RADIUS_BOSS - 1)));
        path.EndFigure(true);
        path.BeginFigure(startLeft, true);
        path.QuadraticBezierTo(F(edgeLeft, Y(controlLeft)), endLeft);
        path.LineTo(B(xLeft, Y(riseLeft.Height - 1)));
        path.LineTo(B(edgeLeft, Y(Rise(edgeLeft).Height - 1)));
        path.EndFigure(true);
      }

      using (StreamGeometryContext path = cap.Open())
      {
        path.BeginFigure(S(xSide, yTop), true);
        path.LineTo(S(edgeRight, yTop));

        if (boss.Back == 0)
          path.LineTo(S(edgeRight, Y(RADIUS_BOSS)));
        else
        {
          path.LineTo(startRight);
          path.QuadraticBezierTo(S(edgeRight, Y(controlRight)), endRight);

          for (int i = 0; i <= COUNT_STEPS_FLARE; i++)
          {
            double x = xRight + (boss.Right - xRight) * i / COUNT_STEPS_FLARE;
            path.LineTo(B(x, Y(Rise(x).Height - 1)));
          }
        }

        path.LineTo(B(boss.Right, Y(RADIUS_BOSS - HEIGHT_TINT)));
        path.LineTo(S(xSide, Y(RADIUS_BOSS - HEIGHT_TINT)));
        path.EndFigure(true);
      }

      using (StreamGeometryContext path = flareFront.Open())
      {
        path.BeginFigure(F(edgeLeft + 0.2, Y(RADIUS_BOSS + SPREAD_FLARE)), true);
        path.LineTo(startLeft);
        path.QuadraticBezierTo(F(edgeLeft, Y(controlLeft)), endLeft);

        for (int i = 0; i <= COUNT_STEPS_FLARE; i++)
        {
          double x = xLeft + (xLowLeft - xLeft) * i / COUNT_STEPS_FLARE;
          path.LineTo(B(x, Y(Rise(x).Height)));
        }

        path.LineTo(F(edgeLeft + 0.2, yInner));
        path.EndFigure(true);
      }

      using (StreamGeometryContext path = flareBack.Open())
      {
        path.BeginFigure(S(edgeRight, Y(RADIUS_BOSS)), true);
        path.LineTo(startRight);
        path.QuadraticBezierTo(S(edgeRight, Y(controlRight)), endRight);

        for (int i = 0; i <= COUNT_STEPS_FLARE; i++)
        {
          double x = xRight + (xLowRight - xRight) * i / COUNT_STEPS_FLARE;
          path.LineTo(B(x, Y(Rise(x).Height)));
        }

        path.LineTo(S(edgeRight, yInner));
        path.EndFigure(true);
      }

      using (StreamGeometryContext path = lineLeft.Open())
      {
        path.BeginFigure(startLeft, false);
        path.QuadraticBezierTo(F(edgeLeft, Y(controlLeft)), endLeft);
        path.EndFigure(false);
      }

      using (StreamGeometryContext path = lineRight.Open())
      {
        path.BeginFigure(startRight, false);
        path.QuadraticBezierTo(S(edgeRight, Y(controlRight)), endRight);
        path.EndFigure(false);
      }

      Geometry clipFade = CreatePolygon(new[]
      {
        new[] { new Point(boss.Left - widthCap - 1, yOuter), new Point(boss.Right + widthCap + 1, yOuter), new Point(boss.Right + widthCap + 1, yInner), new Point(boss.Left - widthCap - 1, yInner) },
        new[] { new Point(edgeLeft + 0.4, Y(RADIUS_BOSS + ABOVE_FLARE + 4)), new Point(boss.Right + widthCap + 4, Y(RADIUS_BOSS + ABOVE_FLARE + 4)), new Point(boss.Right + widthCap + 4, yOuter), new Point(edgeLeft + 0.4, yOuter) }
      }.Select(rect => (IList<Point>)rect.Select(point => point.Transform(matrixFace)).ToList()));
      IBrush brushFade = CreateBrushMask(matrixFace, yOuter, yInner, [.. FadeFlare.Select(stop => (yOuter + (yInner - yOuter) * stop.Offset, stop.Alpha))]);
      LinearGradientBrush brushLineRight = new()
      {
        StartPoint = new RelativePoint(startRight, RelativeUnit.Absolute),
        EndPoint = new RelativePoint(endRight, RelativeUnit.Absolute),
        GradientStops = { new GradientStop(Color.FromArgb(0, ColorStroke.R, ColorStroke.G, ColorStroke.B), 0), new GradientStop(ColorStroke, 1) }
      };

      void DrawSide()
      {
        context.DrawGeometry(BrushRimBoss, null, rim);

        using (context.PushOpacityMask(brushTint, cap.Bounds.Inflate(1)))
          context.DrawGeometry(boss.BrushCap, null, cap);

        using (context.PushGeometryClip(clipFade))
        using (context.PushOpacityMask(brushFade, clipFade.Bounds))
        {
          frame.Draw(context);
          context.DrawGeometry(BrushFrame, null, flareFront);

          if (level > 0)
            context.DrawGeometry(new SolidColorBrush(colorGlow, level * 0.85), null, flareFront);

          if (boss.Back > 0)
            context.DrawGeometry(BrushBar, null, flareBack);
        }

        context.DrawGeometry(null, PenStrokeThin, lineLeft);

        if (boss.Back > 0)
          context.DrawGeometry(null, new Pen(brushLineRight, 0.3), lineRight);
      }

      if (weight < 1)
        using (context.PushRenderOptions(new RenderOptions { RequiresFullOpacityHandling = true }))
        using (context.PushOpacity(weight))
          DrawSide();
      else
        DrawSide();
    }
  }
}
