using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Data.Converters;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BTokenGUI.Models;
using BTokenGUI.ViewModels;

namespace BTokenGUI.Views;

public partial class MiningView : UserControl
{
  const double OFFSET_CENTER_GEM = 16;
  const double SECONDS_FLIGHT = 2.4;
  const double SECONDS_INFLOW = 3;
  const double SECONDS_REACTION = 3;
  const double SPACING_ROUTE = 6;
  const double SPEED_OUTFLOW = 128;
  const double SPEED_COPY = 2.25 * SPEED_OUTFLOW;
  const double SECONDS_HEAT = 1.25;
  const double SECONDS_COOL = 1.25;
  const double SECONDS_SWIRL = SECONDS_HEAT + SECONDS_REACTION + SECONDS_COOL;
  const double SECONDS_BLEND_SWIRL = 1;
  const double SECONDS_LEAD = 0.16;
  const double SECONDS_LAUNCH = 0.06;
  internal const double SECONDS_FLICKER = 0.025;
  const int COUNT_KINKS_ARC = 12;
  const int COUNT_SPARKS = 6;
  const int COUNT_KINKS_DISCHARGE = 4;
  const double AMPLITUDE_DISCHARGE = 8;
  const double OPACITY_PLASMA = 0.85;
  const double OPACITY_OUTSHONE = 0.35;
  const double SECONDS_PRINT = 2;
  const double HEIGHT_PRINT = 78;
  const int COUNT_STEPS_SWIVEL = 16;
  const double SECONDS_SLIDE = 1.25;
  const double SECONDS_SWALLOW = 3;
  const int COUNT_STEPS_SWALLOW = 48;
  const double SHARE_LOCK = 0.2;
  const double SHARE_RELEASE = 0.8;
  const double SHARE_VANISH = 0.9;
  const double SCALE_SWALLOWED = 0.02;
  const double EXPONENT_PULL = 2.2;
  const double BOTTOM_LIQUID = 60;
  const double HEIGHT_LIQUID = 43.079;
  const double SECONDS_LEVEL = 1.5;
  const double SECONDS_DISSOLVE = 0.6;
  const double SECONDS_DISSOLVE_COPY = 1.5;
  const double SHARE_DISSOLVED = 0.7;
  const double SCALE_DISSOLVED = 0.4;
  const double SCALE_FLASH_FUSION = 0.2;
  internal const double OFFSET_CENTER_RING = 3;
  const double SPACING_TRACK = 0.5;
  const double SPEED_RING = 50;
  const double SECONDS_HOP = 1;
  const double SECONDS_STAGGER_PAIR = 0.4;
  const double SECONDS_STAGGER_RETURN = 0.6;
  const double SECONDS_BEAM_FLASH = 0.8;
  const double SCALE_BEAM_RECEPTOR = 0.6;
  const double SCALE_BEAM_CELL = 0.35;
  const double LENGTH_PULSE = 18;
  const double SPEED_PULSE = 512;
  const double SECONDS_GAP_PULSES = 0.3;
  const double SECONDS_LAG_PULSE = 2;
  const double DISTANCE_MIN_PEERS = 54;
  const int COUNT_PEERS_LED = 10;
  const double TAU_RED_QUEUE = 25;
  const double HUE_GREEN_QUEUE = 140;
  const double RADIUS_GLOW_LED = 3;
  const double RADIUS_GLOW_SIGNAL = 3.5;
  const double PITCH_DOTS_DISPLAY = 0.7;
  const double SLANT_DISPLAY = 0.14;
  const double WIDTH_DIGITS_DISPLAY = 4;
  const double PITCH_CHEVRONS = 1.4;
  const double HEIGHT_CHEVRON = 2.5;
  const double RADIUS_HOSE = 3.5;
  static readonly Point CenterTXPool = new(20.462, 70);
  static readonly Point FaceTXPool = new(38.962, 70);
  static readonly Point FaceMiner = new(Flap.LEFT_FUNCTION, 70);
  static readonly Point CenterMiner = new(Flap.CENTER_FUNCTION, 70);
  static readonly Point CenterDuct = new(178.89, 72.24);
  static readonly Point CenterBottomDigits = new(33.35, 9.5);
  static readonly double[] FlickersArc = [1, 0.25, 0.95, 0.1, 0.65, 0, 0.35, 0];
  static readonly double SecondsArc = SECONDS_FLICKER * FlickersArc.Length;
  static readonly string[] FontDisplay =
  [
    ".##. ...# .##. .##. #..# #### .##. #### .##. .##.",
    "#..# ...# #..# #..# #..# #... #..# ...# #..# #..#",
    "#..# ...# ...# ...# #..# #... #... ...# #..# #..#",
    "#..# ...# ...# ...# #..# #... #... ...# #..# #..#",
    "#..# ...# ..#. .##. #### ###. ###. ...# .##. .###",
    "#..# ...# .#.. ...# ...# ...# #..# ...# #..# ...#",
    "#..# ...# #... ...# ...# ...# #..# ...# #..# ...#",
    "#..# ...# #... #..# ...# #..# #..# ...# #..# #..#",
    ".##. ...# #### .##. ...# .##. .##. ...# .##. .##."
  ];
  public static readonly FuncValueConverter<int, Geometry> ConverterDisplayInbound = new(count =>
  {
    string digits = count.ToString();
    int countColumns = 5 * digits.Length - 1;
    double pitch = Math.Min(PITCH_DOTS_DISPLAY, WIDTH_DIGITS_DISPLAY / (countColumns - 1));
    StreamGeometry geometry = new();

    using (StreamGeometryContext context = geometry.Open())
    {
      void Stroke(Point start, Point end)
      {
        context.BeginFigure(start, false);
        context.LineTo(end);
        context.EndFigure(false);
      }

      Stroke(new Point(28.4, 5.5), new Point(30.8, 7.9));
      Stroke(new Point(30.8, 5.5), new Point(28.4, 7.9));

      for (int indexDigit = 0; indexDigit < digits.Length; indexDigit++)
        for (int row = 0; row < FontDisplay.Length; row++)
          for (int column = 0; column < 4; column++)
            if (FontDisplay[row][5 * (digits[indexDigit] - '0') + column] == '#')
            {
              double height = (FontDisplay.Length - 1 - row) * PITCH_DOTS_DISPLAY;
              Point dot = new(CenterBottomDigits.X + (5 * indexDigit + column - (countColumns - 1) / 2.0) * pitch + SLANT_DISPLAY * height, CenterBottomDigits.Y - height);
              Stroke(dot, dot);
            }
    }

    return geometry;
  });

  public static readonly FuncValueConverter<Geometry, string, Geometry> ConverterChevrons = new((axis, start) =>
  {
    StreamGeometry geometry = new();

    using (StreamGeometryContext context = geometry.Open())
      for (double distance = double.Parse(start, CultureInfo.InvariantCulture); distance < axis.ContourLength + HEIGHT_CHEVRON; distance += PITCH_CHEVRONS)
      {
        axis.TryGetPointAtDistance(distance, out Point tip);
        axis.TryGetPointAndTangentAtDistance(distance - HEIGHT_CHEVRON, out Point center, out Point tangent);
        Vector arm = new Vector(-tangent.Y, tangent.X) * RADIUS_HOSE;
        context.BeginFigure(center - arm, false);
        context.LineTo(tip);
        context.LineTo(center + arm);
        context.EndFigure(false);
      }

    return geometry;
  });

  public static readonly FuncMultiValueConverter<object, bool> ConverterEqual = new(values => values.Distinct().Count() == 1);

  bool IsCyclingPlasmaMiner;


  public MiningView()
  {
    InitializeComponent();

    ItemsFlights.ContainerPrepared += StartFlight;
    ItemsRingsInbound.ContainerPrepared += ReleaseRing;
    MountNozzles(CanvasNozzlesInbound, CanvasNozzlesInboundShadow, CanvasPipesInbound, (ControlTheme)Resources["ThemeBeam"]);
    BoxOutboundBToken.LayoutUpdated += (_, _) => AimNozzles();
    PanelMachine.LayoutUpdated += ReportMachineLaidOut;
  }

  void ReportMachineLaidOut(object sender, EventArgs e)
  {
    if (DataContext is not MainViewModel viewModel || !PanelMachine.IsEffectivelyVisible || PanelMachine.Bounds.Width == 0)
      return;

    viewModel.IsMachineLaidOut = true;
    PanelMachine.LayoutUpdated -= ReportMachineLaidOut;
  }

  internal static void MountNozzles(Canvas nozzles, Canvas shadows, Canvas pipes, ControlTheme themeBeam)
  {
    StyledProperty<double>[] propertiesAim = [Nozzle.AimXProperty, Nozzle.AimYProperty, Nozzle.AimZProperty];

    foreach (Nozzle nozzle in nozzles.Children)
    {
      Nozzle shadow = new() { IsShadow = true, IsBlock = nozzle.IsBlock, Turn = nozzle.Turn, Effect = new BlurEffect { Radius = 8 } };
      TemplatedControl beam = new() { Theme = themeBeam, Classes = { "beam" } };
      Canvas pipe = new() { RenderTransformOrigin = RelativePoint.TopLeft, RenderTransform = new RotateTransform(), Children = { beam } };

      nozzle.Aim(null);
      nozzle.Transitions = (Transitions)nozzles.FindResource("TransitionsAim");
      nozzle.Bind(Nozzle.BrushLitProperty, beam.GetObservable(TemplatedControl.BackgroundProperty));

      foreach (StyledProperty<double> property in propertiesAim)
        shadow.Bind(property, nozzle.GetObservable(property));

      Canvas.SetLeft(shadow, Canvas.GetLeft(nozzle));
      Canvas.SetTop(shadow, Canvas.GetTop(nozzle));
      shadows.Children.Add(shadow);
      Canvas.SetRight(beam, 0);
      pipes.Children.Add(pipe);

      nozzle.PropertyChanged += (_, args) =>
      {
        if (propertiesAim.Any(property => property == args.Property))
          PlaceBeam(nozzle, pipe);
      };
    }
  }

  void AimNozzles()
  {
    foreach (BoxOutbound box in new[] { BoxOutboundBitcoin, BoxOutboundBToken })
      if (box.IsEffectivelyVisible && FindBorder(box) is (Point pointTop, Point pointBottom))
        box.AimNozzles(pointTop, pointBottom);

    if (DataContext is not MainViewModel { NetworkBToken: Network network })
      return;

    if (CanvasInbound.IsEffectivelyVisible && FindBorder(CanvasInbound) is (Point pointTopInbound, Point pointBottomInbound))
      AimNozzlesBox(
        CanvasNozzlesInbound,
        CanvasPipesInbound,
        i => network.ConnectionsInbound.FirstOrDefault(c => !c.IsLeaving && (i < Network.COUNT_SLOTS ? c.IndexSlotSegments == i : c.IndexSlotBlocks == i - Network.COUNT_SLOTS))?.IP,
        pointTopInbound,
        pointBottomInbound);
  }

  internal static void AimNozzlesBox(Canvas nozzles, Canvas pipes, Func<int, string> getIP, Point pointTop, Point pointBottom)
  {
    for (int i = 0; i < nozzles.Children.Count; i++)
    {
      Nozzle nozzle = (Nozzle)nozzles.Children[i];
      Control pipe = pipes.Children[i];
      Point pointSocket = new(Canvas.GetLeft(nozzle), Canvas.GetTop(nozzle));
      string iP = getIP(i);

      FindDescendant<Control>(pipe, "beam").Width = nozzle.Aim(iP == null ? null : FindPointPeer(iP, pointTop, pointBottom) - pointSocket);
      pipe.IsVisible = iP != null;
    }
  }

  static void PlaceBeam(Nozzle nozzle, Control pipe)
  {
    (Point pointMouth, Vector direction) = nozzle.GetMouth();

    Canvas.SetLeft(pipe, Canvas.GetLeft(nozzle) + pointMouth.X);
    Canvas.SetTop(pipe, Canvas.GetTop(nozzle) + pointMouth.Y);
    ((RotateTransform)pipe.RenderTransform).Angle = Math.Atan2(-direction.Y, -direction.X) * 180 / Math.PI;
  }

  static Point FindPointPeer(string iP, Point pointTop, Point pointBottom)
  {
    return pointTop + (pointBottom - pointTop) * ((uint)iP.GetHashCode() / (double)uint.MaxValue);
  }

  (Point Top, Point Bottom)? FindBorder(Visual panel)
  {
    Control railTop = FindDescendant<Control>(ItemsBlocksBitcoin, "rail");

    if (railTop.TranslatePoint(new Point(), panel) is not Point pointRailTop
      || FindDescendant<Control>(ItemsBlocksBToken, "rail").TranslatePoint(new Point(), panel) is not Point pointRailBottom
      || PanelMachine.TranslatePoint(new Point(), panel) is not Point pointPanel
      || PanelInterior.TranslatePoint(new Point(), panel) is not Point pointInterior)
      return null;

    double xBorder = Math.Min(pointInterior.X, -DISTANCE_MIN_PEERS);
    (double yTop, double yBottom) = pointRailTop.Y > 0 ? (pointPanel.Y, pointRailTop.Y) : (pointRailTop.Y + railTop.Bounds.Height, pointRailBottom.Y);

    return (new Point(xBorder, yTop), new Point(xBorder, yBottom));
  }

  async void ReleaseRing(object sender, ContainerPreparedEventArgs e)
  {
    Control ring = e.Container;
    Network.Peer connection = (Network.Peer)ring.DataContext;
    bool isArriving = connection.IndexQueue >= 0;

    ring.Opacity = 0;

    await WaitInWindow(this, Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded).GetTask());

    List<Point> routeStart = isArriving ? TraceRouteTrack(TrackReceptor) : TraceRouteRing(connection);

    if (routeStart is not [.., Point pointStart])
      return;

    ring.Tag = routeStart;
    Canvas.SetLeft(ring, pointStart.X - OFFSET_CENTER_RING);
    Canvas.SetTop(ring, pointStart.Y - OFFSET_CENTER_RING);
    ring.Transitions = (Transitions)Resources["TransitionsRing"];

    if (isArriving && FindBorder(CanvasInbound) is (Point pointTop, Point pointBottom))
    {
      await FlashBeam(pointStart, FindPointPeer(connection.IP, pointTop, pointBottom), SCALE_BEAM_RECEPTOR, SECONDS_BEAM_FLASH);
      ring.Opacity = 1;
    }

    connection.PropertyChanged += (_, args) =>
    {
      if (args.PropertyName is nameof(Network.Peer.IndexQueue) or nameof(Network.Peer.IndexCell) or nameof(Network.Peer.IndexSlotSegments) or nameof(Network.Peer.IndexSlotBlocks) or nameof(Network.Peer.IsLeaving))
        ArrangeInbound(ring);
    };
    ArrangeInbound(ring);
  }

  async void ArrangeInbound(Control ring)
  {
    if (ring.DataContext is not Network.Peer connection)
      return;

    Task move = Task.CompletedTask;

    if (!connection.IsLeaving && TraceRouteRing(connection) is [.., Point pointPlace] routePlace && ring.Tag is List<Point> routeLast && pointPlace != routeLast[^1])
    {
      Point pointBase = new(Canvas.GetLeft(ring) + OFFSET_CENTER_RING, Canvas.GetTop(ring) + OFFSET_CENTER_RING);
      TranslateTransform shiftLast = ring.RenderTransform as TranslateTransform ?? new TranslateTransform();
      Point pointRing = FindPointRing(ring);
      List<Point> routeBack = [.. routeLast.Take(routeLast.IndexOf(routeLast.MinBy(pointLast => Point.Distance(pointLast, pointRing))) + 1).Reverse()];
      int indexJoin = routeBack.FindIndex(routePlace.Contains);
      List<Point> route = [pointRing];

      foreach (Point point in indexJoin < 0 ? routeBack.Concat(routePlace) : routeBack.Take(indexJoin).Concat(routePlace.Skip(routePlace.IndexOf(routeBack[indexJoin]))))
        ExtendRoute(route, point, SPACING_TRACK);

      ring.Tag = routePlace;
      ring.RenderTransform = new TranslateTransform(shiftLast.X, shiftLast.Y);

      if (route.Count > 1)
        move = Animate(
          ring,
          0,
          Math.Max(SECONDS_HOP, (route.Count - 1) * SPACING_TRACK / SPEED_RING),
          new CubicEaseInOut(),
          (TranslateTransform.XProperty, route.Select(point => point.X - pointBase.X).ToArray()),
          (TranslateTransform.YProperty, route.Select(point => point.Y - pointBase.Y).ToArray()));
    }

    if (connection.IndexQueue >= 0)
      await move;

    ring.Opacity = connection.IndexQueue >= 0 ? 0 : 1;
    ShowQueueInbound();
    HoneycombInbound.InvalidateVisual();
    AimNozzles();
    GlowBase(ring);
    await move;
    GlowBase(ring);
  }

  static Point FindPointRing(Control ring)
  {
    TranslateTransform shift = ring.RenderTransform as TranslateTransform ?? new TranslateTransform();

    return new Point(Canvas.GetLeft(ring) + OFFSET_CENTER_RING + shift.X, Canvas.GetTop(ring) + OFFSET_CENTER_RING + shift.Y);
  }

  static void GlowBase(Control ring)
  {
    if (((ContentPresenter)ring).Child is not Control pictureRing)
      return;

    Network.Peer connection = (Network.Peer)ring.DataContext;

    pictureRing.Classes.Set("glowing", (connection.IndexSlotSegments >= 0 || connection.IndexSlotBlocks >= 0) && Point.Distance(FindPointRing(ring), ((List<Point>)ring.Tag)[^1]) < SPACING_TRACK);
  }

  void ShowQueueInbound()
  {
    int countQueue = ((MainViewModel)DataContext).NetworkBToken.ConnectionsInbound.Count(c => c.IndexQueue >= 0);
    Color color = HsvColor.ToRgb(HUE_GREEN_QUEUE * (1 - Math.Exp((countQueue - Network.COUNT_CELLS) / TAU_RED_QUEUE)), 0.8, 1);
    IBrush brush = new SolidColorBrush(color);

    CanvasQueueInbound.Effect = new DropShadowEffect { Color = color, BlurRadius = RADIUS_GLOW_LED, OffsetX = 0, OffsetY = 0 };

    for (int i = 0; i < CanvasQueueInbound.Children.Count; i++)
    {
      Shape led = (Shape)CanvasQueueInbound.Children[i];

      led.Fill = brush;
      led.Opacity = Math.Clamp((double)countQueue / COUNT_PEERS_LED - i, 0, 1);
    }
  }

  List<Point> TraceRouteRing(Network.Peer connection)
  {
    if (connection.IndexCell >= 0 && HoneycombInbound.TranslatePoint(HoneycombInbound.GetCenterCell(connection.IndexCell), CanvasInbound) is Point pointCell)
      return connection.IndexSlotSegments >= 0 ? TraceRouteNozzle(pointCell, connection.IndexSlotSegments)
        : connection.IndexSlotBlocks >= 0 ? TraceRouteNozzle(pointCell, Network.COUNT_SLOTS + connection.IndexSlotBlocks)
        : [pointCell];

    if (connection.IndexQueue >= 0 && CanvasQueueInbound.TranslatePoint(CanvasQueueInbound.Children[Math.Min(connection.IndexQueue / COUNT_PEERS_LED, CanvasQueueInbound.Children.Count - 1)].Bounds.Center, CanvasInbound) is Point pointLed)
    {
      List<Point> routeTrack = TraceRouteTrack(TrackReceptor);

      return routeTrack[..(routeTrack.IndexOf(routeTrack.MinBy(point => Point.Distance(point, pointLed))) + 1)];
    }

    return null;
  }

  List<Point> TraceRouteNozzle(Point pointCell, int indexNozzle)
  {
    return [pointCell, .. TraceRouteTrack((Path)CanvasTracksInbound.Children[indexNozzle])];
  }

  List<Point> TraceRouteTrack(Path track)
  {
    return [.. SampleRoute(track.Data, SPACING_TRACK).Select(point => track.TranslatePoint(point, CanvasInbound)).OfType<Point>().Reverse()];
  }

  async Task FlashBeam(Point pointOrigin, Point pointTarget, double scaleThickness, double seconds)
  {
    Vector aim = pointTarget - pointOrigin;
    TemplatedControl beam = new() { Theme = (ControlTheme)Resources["ThemeBeam"], Width = aim.Length, Opacity = 0 };
    Canvas holder = new()
    {
      RenderTransformOrigin = RelativePoint.TopLeft,
      RenderTransform = new TransformGroup { Children = { new ScaleTransform(1, scaleThickness), new RotateTransform(Math.Atan2(-aim.Y, -aim.X) * 180 / Math.PI) } },
      Children = { beam }
    };

    Canvas.SetRight(beam, 0);
    Canvas.SetLeft(holder, pointOrigin.X);
    Canvas.SetTop(holder, pointOrigin.Y);
    CanvasFlashesInbound.Children.Add(holder);

    await Animate(beam, 0, seconds, new LinearEasing(), (Visual.OpacityProperty, [0, 1, 1, 0]));

    Dispatcher.UIThread.Post(() => CanvasFlashesInbound.Children.Remove(holder));
  }

  List<Point> ReceiveFromPeer(string iP, Blockchain blockchain)
  {
    Network network = ((MainViewModel)DataContext).NetworkBToken;

    if (BoxOutboundBToken.FindNozzle(iP) is (Nozzle nozzle, Canvas pipe, _)
      && pipe.TransformToVisual(ItemsFlights) is Matrix matrixPipe
      && BoxOutboundBToken.TransformToVisual(ItemsFlights) is Matrix matrixBox
      && FindBorder(BoxOutboundBToken) is (Point pointTop, Point pointBottom))
    {
      Point pointMouth = new Point() * matrixPipe;
      Vector direction = new Point(-1, 0) * matrixPipe - pointMouth;
      List<Point> route = [pointMouth + direction / direction.Length * Point.Distance(pointMouth, FindPointPeer(iP, pointTop, pointBottom) * matrixBox)];

      ExtendRoute(route, pointMouth);
      ExtendRoute(route, new Point(Canvas.GetLeft(nozzle), Canvas.GetTop(nozzle)) * matrixBox);

      return route;
    }

    if (FindBeamInbound(network, iP) is (Point pointCell, Point pointPeer)
      && CanvasInbound.TransformToVisual(ItemsFlights) is Matrix matrixInbound)
    {
      List<Point> route = [pointPeer * matrixInbound];

      ExtendRoute(route, pointCell * matrixInbound);
      _ = FlashBeam(pointCell, pointPeer, SCALE_BEAM_CELL, (route.Count - 1) * SPACING_ROUTE / SPEED_OUTFLOW);

      foreach (Point point in TraceRoutePath("bellows", blockchain, ItemsFlights))
        ExtendRoute(route, point);

      return route;
    }

    return [];
  }

  (Point Cell, Point Peer)? FindBeamInbound(Network network, string iP)
  {
    if (network.ConnectionsInbound.FirstOrDefault(c => c.IP == iP && c.IndexCell >= 0 && !c.IsLeaving) is Network.Peer connection
      && HoneycombInbound.TranslatePoint(HoneycombInbound.GetCenterCell(connection.IndexCell), CanvasInbound) is Point pointCell
      && FindBorder(CanvasInbound) is (Point pointTop, Point pointBottom))
      return (pointCell, FindPointPeer(iP, pointTop, pointBottom));

    return null;
  }

  async Task PulsePeers(Network network, List<string> iPsPeers, bool isOutward, IBrush brush, double secondsCharge = BoxOutbound.SECONDS_CHARGE)
  {
    BoxOutbound box = network == BoxOutboundBitcoin.Network ? BoxOutboundBitcoin : BoxOutboundBToken;
    List<Task> pulses = [];

    if (isOutward)
    {
      List<(Nozzle Nozzle, Canvas Pipe, Canvas GlowBase)> nozzlesCharged = iPsPeers.Distinct().Select(box.FindNozzle).OfType<(Nozzle, Canvas, Canvas)>().ToList();

      await Task.WhenAll(nozzlesCharged.Select(nozzleCharged => box.Charge(nozzleCharged.GlowBase, brush ?? nozzleCharged.Nozzle.BrushLit, secondsCharge)));

      pulses.AddRange(nozzlesCharged.Select(nozzleCharged => box.Discharge(nozzleCharged.Nozzle, nozzleCharged.GlowBase)));
    }

    for (int i = 0; i < iPsPeers.Count; i++)
      if (box.FindNozzle(iPsPeers[i]) is (Nozzle nozzle, Canvas pipe, _))
      {
        if (FindBorder(box) is (Point pointTop, Point pointBottom))
          pulses.Add(PulseBeam(
            pipe,
            FindPointPeer(iPsPeers[i], pointTop, pointBottom),
            iPsPeers.Take(i).Count(iP => iP == iPsPeers[i]) * SECONDS_GAP_PULSES,
            isOutward,
            brush ?? nozzle.BrushLit));
      }
      else if (isOutward && FindBeamInbound(network, iPsPeers[i]) is (Point pointCell, Point pointPeer))
        pulses.Add(FlashBeam(pointCell, pointPeer, SCALE_BEAM_CELL, SECONDS_BEAM_FLASH));

    await Task.WhenAll(pulses);
  }

  async Task PulseBeam(Canvas pipe, Point pointPeer, double secondsDelay, bool isOutward, IBrush brush)
  {
    double distance = Point.Distance(new Point(Canvas.GetLeft(pipe), Canvas.GetTop(pipe)), pointPeer);
    TemplatedControl pulse = new() { Theme = (ControlTheme)Resources["ThemePulse"], Width = LENGTH_PULSE, Opacity = 0, Background = brush };
    Canvas holder = new() { Clip = new RectangleGeometry(new Rect(-distance, -LENGTH_PULSE, distance, 2 * LENGTH_PULSE)), Children = { pulse } };
    double[] lefts = isOutward ? [0, -distance - LENGTH_PULSE] : [-distance - LENGTH_PULSE, 0];

    pipe.Children.Add(holder);

    await Animate(pulse, secondsDelay, (distance + LENGTH_PULSE) / SPEED_PULSE, new LinearEasing(), (Canvas.LeftProperty, lefts), (Visual.OpacityProperty, [1, 1]));

    Dispatcher.UIThread.Post(() => pipe.Children.Remove(holder));
  }

  async Task Purge(ContentPresenter container, Blockchain.Good good)
  {
    if (good.Origin is List<string> iPsParts)
      await PulsePeers(good.Chain.Network, iPsParts, isOutward: false, brush: null);

    bool isRejectedByNetwork = good.Destination is Network;

    if ((isRejectedByNetwork
      ? BoxOutboundBToken.FindCenterFace(ItemsFlights)
      : PanelTXPoolMiner.TranslatePoint(CenterTXPool, ItemsFlights)) is not Point pointPurge)
      return;

    List<Point> route = [pointPurge];

    if (!isRejectedByNetwork && good.Origin != null)
    {
      route = TraceRoutePath("poolGuard", good.Chain, ItemsFlights);
      ExtendRoute(route, pointPurge);
    }

    await FlowRoute(container, route);
    await Animate(FindDescendant<Path>(container, "flash"), 0, SECONDS_DISSOLVE, new LinearEasing(), (Visual.OpacityProperty, [0, 1]));
    await AnimateCondensation(container, isDissolving: true);
  }

  async Task ReturnPrinted(Control container, Blockchain.Block blockPrinted)
  {
    Blockchain blockchain = blockPrinted.Chain;
    List<Blockchain.Neutron> neutrons = await blockchain.LoadNeutronsBlock(blockPrinted);

    await Task.WhenAll(blockchain.Tank.Chips.Where(chip => chip.IsFlying && chip.HashBlock == blockPrinted.Hash).Select(chip => chip.Arrival.Task));

    List<Point> route = TraceRouteReturn(blockPrinted);

    if (route.Count == 0)
      return;

    foreach (Point point in new[] { PanelTXPoolMiner.TranslatePoint(CenterDuct, ItemsFlights), PanelTXPoolMiner.TranslatePoint(CenterMiner, ItemsFlights), FindCenter(TXPool, ItemsFlights) }.OfType<Point>())
      ExtendRoute(route, point);

    double secondsPool = (route.Count - 1) * SPACING_ROUTE / SPEED_COPY;

    foreach (Point point in TraceRoutePath("poolGuard", blockchain, ItemsFlights).AsEnumerable().Reverse())
      ExtendRoute(route, point);

    Task flow = FlowRoute(container, route, speed: SPEED_COPY);

    await Task.Delay(TimeSpan.FromSeconds(secondsPool - SecondsArc / 2));

    if (blockchain.Blocks.Contains(blockPrinted))
      await Discharge(container, blockPrinted, neutrons);

    await flow;
    await AnimateCondensation(container, isDissolving: true);
  }

  List<Point> TraceRouteReturn(Blockchain.Block blockPrinted)
  {
    Blockchain blockchain = blockPrinted.Chain;

    if (FindCenter(FindControl(blockPrinted), ItemsFlights) is not Point pointBlock
      || FindCenter(ItemsLiquid, ItemsFlights) is not Point pointLiquid
      || FindCenter(FindControl(blockchain.BlocksAwaitingInsertion), ItemsFlights) is not Point pointCanister
      || TraceRoutePath("tubePayment", blockchain, ItemsFlights) is not [Point pointTube, ..] routeTube)
      return [];

    List<Point> route = [pointBlock];

    foreach (Point point in TraceRoutePath("cable", blockchain, ItemsFlights).Append(new Point(pointLiquid.X, pointTube.Y)).Concat(routeTube).Append(pointCanister))
      ExtendRoute(route, point);

    return route;
  }

  async Task StoreInFunction(Control container, Blockchain.Block blockPrinted)
  {
    if (TraceRouteReturn(blockPrinted) is not [.., Point pointCanister] route)
      return;

    await FlowRoute(container, route, speed: SPEED_COPY);

    if (FlapFunctions.IsMinerInFront())
      await AnimateCondensation(container, isDissolving: true);
    else
      await FlowThroughWall(container, TraceRouteFunction(pointCanister), SPEED_COPY);
  }

  async Task ReleaseFromFunction(Control container, Blockchain.Block blockFed)
  {
    if (FindCenter(ItemsFlights.ContainerFromItem(blockFed), ItemsFlights) is not Point pointMiniature)
      return;

    if (FlapFunctions.IsMinerInFront())
      await FlowRoute(container, [pointMiniature], isCondensing: true);
    else
      await FlowThroughWall(container, TraceRouteFunction(pointMiniature).AsEnumerable().Reverse().ToList(), SPEED_OUTFLOW);

    await AnimateCondensation(container, isDissolving: true);
  }

  List<Point> TraceRouteFunction(Point pointCanister)
  {
    List<Point> route = [pointCanister];

    foreach (Point point in new[] { PanelTXPoolMiner.TranslatePoint(CenterDuct, ItemsFlights), PanelTXPoolMiner.TranslatePoint(CenterMiner, ItemsFlights) }.OfType<Point>())
      ExtendRoute(route, point);

    return route;
  }

  Task FlowThroughWall(Control container, List<Point> route, double speed)
  {
    double xWall = PanelTXPoolMiner.TranslatePoint(new Point(Flap.RIGHT_FUNCTION, 0), ItemsFlights)?.X ?? 0;

    container.PropertyChanged += (_, args) =>
    {
      if (args.Property == Canvas.LeftProperty)
        container.Clip = new RectangleGeometry(new Rect(xWall - Canvas.GetLeft(container), -OFFSET_CENTER_GEM, 8 * OFFSET_CENTER_GEM, 4 * OFFSET_CENTER_GEM));
    };

    return FlowRoute(container, route, speed: speed);
  }

  async Task Discharge(Control container, Blockchain.Block block, List<Blockchain.Neutron> neutrons)
  {
    List<Control> targets = [.. neutrons.Select(FindControl).OfType<Control>()];

    ((Path)CanvasDischarge.Children[0]).Stroke = block.BrushPair;

    _ = StrikeArc(CanvasDischarge, (seed, _) =>
    {
      Point pointOrigin = new(Canvas.GetLeft(container) + OFFSET_CENTER_GEM, Canvas.GetTop(container) + OFFSET_CENTER_GEM);

      return targets.Select(target => FindCenter(target, ItemsFlights)).OfType<Point>()
        .Select((pointTarget, i) => new PolylineGeometry(Enumerable.Range(0, COUNT_KINKS_DISCHARGE + 1)
          .Select(j => Jag(pointOrigin + (pointTarget - pointOrigin) * j / COUNT_KINKS_DISCHARGE, seed + 10 * i + j, j % COUNT_KINKS_DISCHARGE == 0 ? 0 : AMPLITUDE_DISCHARGE)), false));
    });

    await WaitInWindow(this, Task.Delay(TimeSpan.FromSeconds(SecondsArc / 2)));

    foreach (ContentPresenter target in targets)
      target.Child.Classes.Add("exploding");

    await Task.WhenAll(targets.Select(target => Animate(target, 0, SECONDS_DISSOLVE, new LinearEasing(), (Visual.OpacityProperty, [1, 1]))));

    neutrons.ForEach(neutron => block.Chain.TXPool.Remove(neutron));
  }

  async Task<Task> SendCopy(ContentPresenter container, Blockchain.Good good)
  {
    Blockchain blockchain = good.Chain;

    Control controlOrigin = ItemsFlights.ContainerFromItem(good.Origin) ?? FindControl(good.Origin is Tank tank ? tank.Chips : good.Origin);

    if (FindCenter(controlOrigin, ItemsFlights) is not Point pointOrigin)
      return Task.CompletedTask;

    List<Point> route = [pointOrigin];

    foreach (Point point in TraceRoutePath("tubeNetwork", blockchain, ItemsFlights).Concat(TraceRoutePath("pipeBox", blockchain, ItemsFlights).AsEnumerable().Reverse()))
      ExtendRoute(route, point);

    container.ContentTemplate = (IDataTemplate)Resources["TemplateNeutronBitcoin"];

    if (good.Origin is Blockchain.Anchor anchor)
    {
      Func<bool> isWaitOver = () => good.Destination != null || !((AnchorerBitcoin)blockchain.Tank).AnchorTXsUnconfirmed.Contains(anchor);

      await SplitCopy(container, controlOrigin, route);

      if (!isWaitOver() && FindControl(anchor)?.FindAncestorOfType<PanelSwirl>() is PanelSwirl swirlAnchorer)
        await Swirl(container, route[^1], swirlAnchorer, isBlendingIn: true, isBlendingOut: true, isWaitOver);

      container.OpacityMask = null;
    }
    else
      await FlowRoute(container, route);

    return AnimateCondensation(container, isDissolving: true, SECONDS_DISSOLVE_COPY);
  }

  async Task SplitCopy(Control container, Control controlOrigin, List<Point> route)
  {
    double secondsCopy = (route.Count - 1) * SPACING_ROUTE / SPEED_COPY;
    EasingKick kick = new(secondsCopy);
    Path sparks = FindDescendant<Path>(controlOrigin, "sparks");
    Control spot = CanvasArc.Children[0];
    Point centerSparks = new(OFFSET_CENTER_GEM, OFFSET_CENTER_GEM);

    Point Spray(int indexSpark, double seconds)
    {
      double angle = 2 * Math.PI * Noise(indexSpark + 300);
      double speed = 40 + 70 * Noise(indexSpark + 400);

      return centerSparks + new Vector(Math.Cos(angle) * speed * seconds, Math.Sin(angle) * speed * seconds + 150 * seconds * seconds);
    }

    await FlowRoute(container, [route[0]]);

    Task flight = AnimateRoute(container, route, OFFSET_CENTER_GEM, secondsCopy, kick);

    Canvas.SetLeft(spot, route[0].X);
    Canvas.SetTop(spot, route[0].Y);

    await StrikeArc(CanvasArc, (seed, seconds) =>
    {
      double progress = kick.Ease(seconds / secondsCopy);
      double amplitude = 2 + 0.18 * SPEED_OUTFLOW * secondsCopy * progress;
      List<Point> kinks = [.. Enumerable.Range(0, COUNT_KINKS_ARC + 1).Select(i => Jag(PointOnRoute(route, progress * i / COUNT_KINKS_ARC), seed + i, i % COUNT_KINKS_ARC == 0 ? 0 : amplitude))];
      Point fork = kinks[1 + (int)(Noise(seed + 90) * (COUNT_KINKS_ARC - 1))];
      Point forkMid = Jag(fork, seed + 20, 1.5 * amplitude);

      sparks.Data = new GeometryGroup { Children = new GeometryCollection(Enumerable.Range(0, COUNT_SPARKS).Select(i => new LineGeometry(Spray(i, Math.Max(0, seconds - 0.02)), Spray(i, seconds)))) };
      sparks.Opacity = 1 - seconds / SecondsArc;

      return [new PolylineGeometry(kinks, false), new PolylineGeometry([fork, forkMid, Jag(forkMid, seed + 30, 1.5 * amplitude)], false)];
    });

    sparks.Data = null;

    await flight;
  }

  async Task StrikeArc(Canvas canvas, Func<int, double, IEnumerable<Geometry>> traceArc)
  {
    Stopwatch watch = Stopwatch.StartNew();

    for (double seconds = 0; seconds < SecondsArc; seconds = watch.Elapsed.TotalSeconds)
    {
      int frame = (int)(seconds / SECONDS_FLICKER);
      GeometryGroup arc = new() { Children = new GeometryCollection(traceArc(frame * 97, seconds)) };

      foreach (Path path in canvas.Children.OfType<Path>())
        path.Data = arc;

      canvas.Opacity = FlickersArc[frame];

      await WaitFrame(this);
    }

    canvas.Opacity = 0;
  }

  static Point Jag(Point point, int seed, double scale)
  {
    return point + new Vector(Noise(seed) - 0.5, Noise(seed + 50) - 0.5) * scale;
  }

  async Task Swirl(Control container, Point center, PanelSwirl panel, bool isBlendingIn, bool isBlendingOut, Func<bool> isEnding)
  {
    Point home = new(Canvas.GetLeft(container) + OFFSET_CENTER_GEM, Canvas.GetTop(container) + OFFSET_CENTER_GEM);
    TranslateTransform shift = new();
    SolidColorBrush mask = new(Colors.White);
    Easing easing = new CubicEaseInOut();
    Stopwatch watch = Stopwatch.StartNew();
    double secondsEnd = double.PositiveInfinity;

    container.RenderTransform = new TransformGroup { Children = [new ScaleTransform(), shift] };
    container.OpacityMask = mask;

    for (double seconds = 0; ; seconds = watch.Elapsed.TotalSeconds)
    {
      double shareIn = isBlendingIn ? seconds / SECONDS_BLEND_SWIRL : 1;

      if (double.IsPositiveInfinity(secondsEnd) && (isBlendingOut || shareIn >= 1) && isEnding())
        secondsEnd = seconds;

      double shareOut = isBlendingOut ? (secondsEnd + SECONDS_BLEND_SWIRL - seconds) / SECONDS_BLEND_SWIRL : 1;
      double blend = easing.Ease(Math.Clamp(Math.Min(shareIn, shareOut), 0, 1));
      (Vector offset, double opacity, _) = PanelSwirl.Orbit(container.DataContext, panel.RadiusStart, panel.RadiusRing);
      Vector pull = (center + offset - home) * blend;

      shift.X = pull.X;
      shift.Y = pull.Y;
      mask.Opacity = 1 + (opacity - 1) * blend;

      if (seconds >= secondsEnd + (isBlendingOut ? SECONDS_BLEND_SWIRL : 0))
        return;

      await WaitFrame(this);
    }
  }

  internal static Task WaitFrame(Visual visual)
  {
    TaskCompletionSource tick = new();

    TopLevel.GetTopLevel(visual)?.RequestAnimationFrame(_ => tick.SetResult());

    return WaitInWindow(visual, tick.Task);
  }

  static async Task WaitInWindow(Visual visual, Task task)
  {
    MiningView view = visual.FindAncestorOfType<MiningView>(includeSelf: true);

    await task;

    if (view != null && TopLevel.GetTopLevel(view) == null)
      await new TaskCompletionSource().Task;
  }

  internal static double Noise(double seed)
  {
    double value = Math.Sin(seed * 12.9898 + 78.233) * 43758.5453;

    return value - Math.Floor(value);
  }

  static Point PointOnRoute(List<Point> route, double progress)
  {
    double position = Math.Clamp(progress, 0, 1) * (route.Count - 1);
    int index = Math.Min((int)position, route.Count - 2);

    return route[index] + (route[index + 1] - route[index]) * (position - index);
  }

  async Task VisitMiner(ContentPresenter container, Blockchain.Neutron neutron)
  {
    if (!FlapFunctions.IsMinerInFront() || FindCenter(FindControl(neutron), PanelTXPoolMiner) is not Point pointPool || PanelTXPoolMiner.TransformToVisual(ItemsFlights) is not Matrix matrix)
      return;

    Point pointMiner = pointPool + (CenterMiner - CenterTXPool);
    List<Point> route = TracePipe(pointPool, pointMiner, matrix);

    await FlowRoute(container, [route[0]]);
    await AnimateRoute(container, route, OFFSET_CENTER_GEM, SECONDS_INFLOW, new CubicEaseInOut());

    Task reaction = Task.Delay(TimeSpan.FromSeconds(SECONDS_SWIRL - SECONDS_BLEND_SWIRL));

    await Swirl(container, CenterMiner.Transform(matrix), (PanelSwirl)TXPool.ItemsPanelRoot, isBlendingIn: true, isBlendingOut: true, () => reaction.IsCompleted);

    if (FindCenter(FindControl(neutron), PanelTXPoolMiner) is Point pointPlace)
      await AnimateRoute(container, TracePipe(pointPlace, pointMiner, matrix).AsEnumerable().Reverse().ToList(), OFFSET_CENTER_GEM, SECONDS_INFLOW, new CubicEaseInOut());
  }

  static List<Point> TracePipe(Point pointPool, Point pointMiner, Matrix matrix)
  {
    PathGeometry geometry = new()
    {
      Figures = new PathFigures
      {
        new PathFigure
        {
          StartPoint = pointPool,
          IsClosed = false,
          Segments = new PathSegments
          {
            new QuadraticBezierSegment { Point1 = new Point((pointPool.X + FaceTXPool.X) / 2, FaceTXPool.Y), Point2 = FaceTXPool },
            new LineSegment { Point = FaceMiner },
            new QuadraticBezierSegment { Point1 = new Point((FaceMiner.X + pointMiner.X) / 2, FaceMiner.Y), Point2 = pointMiner }
          }
        }
      }
    };

    return SampleRoute(geometry).Select(point => point * matrix).ToList();
  }

  static async Task FlowRoute(Control container, List<Point> route, bool isCondensing = false, double speed = SPEED_OUTFLOW)
  {
    Canvas.SetLeft(container, route[0].X - OFFSET_CENTER_GEM);
    Canvas.SetTop(container, route[0].Y - OFFSET_CENTER_GEM);
    container.Opacity = isCondensing ? 0 : 1;

    if (isCondensing)
      await AnimateCondensation(container, isDissolving: false);

    if (route.Count > 1)
      await AnimateRoute(container, route, OFFSET_CENTER_GEM, (route.Count - 1) * SPACING_ROUTE / speed, new LinearEasing());
  }

  protected override void OnDataContextChanged(EventArgs e)
  {
    base.OnDataContextChanged(e);

    if (DataContext is MainViewModel viewModel)
    {
      viewModel.Mining.TankBToken.PropertyChanged += (_, args) =>
      {
        if (args.PropertyName == nameof(TankBToken.Level))
          Dispatcher.UIThread.Post(() => _ = AnimateLevel());
      };
    }
  }

  Task AnimateLevel()
  {
    TankBToken tank = ((MainViewModel)DataContext).Mining.TankBToken;

    if (tank.Level is not double level || tank.Chips.Any(chip => chip.IsFlying) || tank.Chain.Blocks.LastOrDefault() is { IsFlying: true })
      return Task.CompletedTask;

    return Animate(
      CanvasLiquid,
      0,
      SECONDS_LEVEL,
      new CubicEaseInOut(),
      (TranslateTransform.YProperty, [((TranslateTransform)CanvasLiquid.RenderTransform).Y, BOTTOM_LIQUID - level * HEIGHT_LIQUID]));
  }

  async void StartFlight(object sender, ContainerPreparedEventArgs e)
  {
    Control container = e.Container;
    Blockchain.Good good = (Blockchain.Good)container.DataContext;
    Blockchain blockchain = good.Chain;

    Point? pointMiniature = good is Blockchain.Block && good.Origin is Blockchain.Block miniature ? FindCenter(FindControl(miniature), ItemsFlights) : null;

    container.Opacity = 0;

    await WaitInWindow(this, Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded).GetTask());

    if (good is Blockchain.Chip chip && blockchain.Tank is TankBToken)
    {
      int countChipsEarlier = ((MainViewModel)DataContext).Mining.Flights.TakeWhile(flight => flight != good).OfType<Blockchain.Chip>().Count(chipEarlier => chipEarlier.HashBlock == chip.HashBlock);

      await WaitInWindow(this, Task.Delay(TimeSpan.FromSeconds(countChipsEarlier * SECONDS_STAGGER_RETURN)));
    }

    if (good.Origin is Locker || good.Destination is Locker)
    {
      if (good.Destination is Blockchain.Block blockFed)
        await ReleaseFromFunction(container, blockFed);
      else
        await StoreInFunction(container, (Blockchain.Block)good.Origin);

      blockchain.Land(good);

      return;
    }

    if (good.Origin is TankBToken)
    {
      if (FindCenter(ItemsLiquid.FindAncestorOfType<ContentControl>(), ItemsFlights) is Point pointTank)
      {
        List<Point> routePayment = [pointTank];

        foreach (Point point in TraceRoutePath("tubePayment", blockchain, ItemsFlights))
          ExtendRoute(routePayment, point);

        await FlowIntoTXPool((ContentPresenter)container, (Blockchain.Neutron)good, routePayment);
      }

      blockchain.Land(good);

      return;
    }

    if (good.Origin is Blockchain.Anchor or Tank || good.Destination is List<string>)
    {
      Task dissolution = good.Origin == null ? Task.CompletedTask : await SendCopy((ContentPresenter)container, good);

      if (good.Destination == null)
        await dissolution;

      if (good.Destination is List<string> iPsPeers)
        await PulsePeers(blockchain.Network, iPsPeers, isOutward: true, good.BrushPair, dissolution.IsCompleted ? BoxOutbound.SECONDS_CHARGE : SHARE_DISSOLVED * SECONDS_DISSOLVE_COPY);

      await dissolution;

      blockchain.Land(good);

      return;
    }

    if (good.Destination is Network or Blockchain)
    {
      if (good.Origin is Blockchain.Block blockPrinted)
        await ReturnPrinted(container, blockPrinted);
      else
        await Purge((ContentPresenter)container, good);

      blockchain.Land(good);

      return;
    }

    if (blockchain.Tank is AnchorerBitcoin anchorerBitcoin && good.Origin == anchorerBitcoin.AnchorTXsUnconfirmed)
    {
      if (FindControl(good.Origin) is ItemsControl { ItemsPanelRoot: PanelSwirl swirlAnchorer } anchorer && FindCenter(anchorer, ItemsFlights) is Point pointAnchorer)
      {
        ((ContentPresenter)container).ContentTemplate = (IDataTemplate)Resources["TemplateNeutronAnchor"];

        await FlowRoute(container, [pointAnchorer]);

        Task dissolution = DissolveConfirmed(container, (Blockchain.Anchor)good);

        await Swirl(container, pointAnchorer, swirlAnchorer, isBlendingIn: false, isBlendingOut: false, () => dissolution.IsCompleted);
      }

      blockchain.Land(good);

      return;
    }

    if (good.Destination is string hashAnchor)
    {
      Blockchain.Anchor anchorSpending = ((AnchorerBitcoin)blockchain.Tank).AnchorTXsUnconfirmed.FirstOrDefault(anchor => anchor.Hash == hashAnchor && anchor.IsFlying);

      if (anchorSpending != null && FindCenter(FindControl(good.Origin), ItemsFlights) is Point pointChip)
      {
        Canvas.SetLeft(container, pointChip.X - OFFSET_CENTER_GEM);
        Canvas.SetTop(container, pointChip.Y - OFFSET_CENTER_GEM);
        container.Opacity = 1;

        await WaitInWindow(this, anchorSpending.Arrival.Task);

        if (FindCenter(FindControl(anchorSpending), ItemsFlights) is Point pointAnchor)
          await AnimateRoute(container, [pointChip, pointAnchor], OFFSET_CENTER_GEM, SECONDS_HOP, new CubicEaseInOut());

        await Fuse((ContentPresenter)container);
      }

      blockchain.Land(good);

      return;
    }

    if (good.Origin is Blockchain.Neutron neutron)
    {
      await VisitMiner((ContentPresenter)container, neutron);

      blockchain.Land(good);

      return;
    }

    Printer printer = this.GetVisualDescendants().OfType<Printer>().FirstOrDefault(control => control.DataContext == blockchain);

    if (good is Blockchain.Block { IsRolledBack: true })
    {
      if ((FindControl(good.Origin) as ItemsControl)?.ItemsPanelRoot is PanelBlocks rail)
        await Print(printer, (ContentPresenter)container, rail);

      blockchain.Land(good);

      return;
    }

    if (good.Origin is Blockchain.Block { IsRolledBack: true } blockRolledBack)
    {
      await blockRolledBack.Arrival.Task;

      if (good is Blockchain.Neutron neutronReturned)
        await RipTX((ContentPresenter)container, neutronReturned, blockRolledBack, printer);
      else if (good is Blockchain.Anchor anchorReturning)
        await ReturnAnchor((ContentPresenter)container, anchorReturning, blockRolledBack);
      else
      {
        await blockRolledBack.Landing.Task;

        if (FindCenter(printer, ItemsFlights) is Point pointNozzle && FindCenter(FindControl(good), ItemsFlights) is Point pointPlace)
        {
          List<Point> routeCopy = [pointNozzle];

          ExtendRoute(routeCopy, pointPlace);

          await FlowRoute(container, routeCopy, isCondensing: true);
        }
      }

      blockchain.Land(good);

      return;
    }

    bool isOutflow = good.Origin == null;
    bool isForgingCovered = isOutflow && !FlapFunctions.IsMinerInFront();
    bool isAssembled = good.Origin is List<string>;
    bool isFed = good.Destination is Blockchain.Block { IsFlying: true };
    List<string> iPsParts = good.Origin as List<string> ?? (good.Origin as Network)?.GetIPsParts(good.Hash);
    bool isPrinted = isFed || !isOutflow && good is Blockchain.Block;
    Control controlPlace = FindControl(good.Destination ?? good);
    bool isMined = good.Origin == blockchain.TXPool;

    if (isFed)
      ((ContentPresenter)container).ContentTemplate = (IDataTemplate)Resources["TemplateNeutronBitcoin"];

    if (isOutflow && good is Blockchain.Anchor)
      ((ContentPresenter)container).ContentTemplate = (IDataTemplate)Resources["TemplateAnchor"];

    List<Point> route = good.Origin is string iPPeer
      ? ReceiveFromPeer(iPPeer, blockchain)
      : isAssembled
      ? TraceRoutePath("poolGuard", blockchain, ItemsFlights)
      : good.Origin is Network
      ? TraceRoutePath("pipeBox", blockchain, ItemsFlights)
      : isForgingCovered
      ? FindCenter(FindControl(((MainViewModel)DataContext).BlockchainBToken.BlocksAwaitingInsertion), ItemsFlights) is Point pointCanister ? [pointCanister] : []
      : (isOutflow ? PanelTXPoolMiner.TranslatePoint(CenterMiner, ItemsFlights) : pointMiniature ?? FindCenter(FindControl(good.Origin) ?? ItemsBlocksBitcoin, ItemsFlights)) is Point pointOrigin ? [pointOrigin] : [];

    if (route.Count > 0)
    {
      Canvas.SetLeft(container, route[0].X - OFFSET_CENTER_GEM);
      Canvas.SetTop(container, route[0].Y - OFFSET_CENTER_GEM);
      container.Opacity = isOutflow || iPsParts != null ? 0 : 1;

      if (isOutflow)
      {
        await WaitInWindow(this, Task.Delay(TimeSpan.FromSeconds(SECONDS_INFLOW)));

        if (isForgingCovered)
          await AnimateCondensation(container, isDissolving: false, SECONDS_SWIRL);
        else
        {
          _ = CyclePlasmaMiner();

          await Convert((ContentPresenter)container);
        }

        int indexForging = good is Blockchain.Block blockForged
          ? blockForged.IndexForging
          : ((MainViewModel)DataContext).BlockchainBToken.BlocksAwaitingInsertion.FirstOrDefault(block => block.Hash == ((Blockchain.Anchor)good).HashBlockReferenced && block.IsFlying)?.IndexForging ?? 0;

        await Task.Delay(TimeSpan.FromSeconds(indexForging * SECONDS_STAGGER_PAIR));
      }

      if (iPsParts != null)
      {
        await WaitInWindow(this, Task.Delay(TimeSpan.FromSeconds(SECONDS_LAG_PULSE)));
        await PulsePeers(blockchain.Network, iPsParts, isOutward: false, brush: null);
      }

      container.Opacity = 1;

      if (isAssembled || isFed)
      {
        foreach (Point point in new[] { PanelTXPoolMiner.TranslatePoint(CenterDuct, ItemsFlights), FindCenter(FindControl(blockchain.BlocksAwaitingInsertion), ItemsFlights) }.OfType<Point>())
          ExtendRoute(route, point);

        await AnimateRoute(container, route, OFFSET_CENTER_GEM, (route.Count - 1) * SPACING_ROUTE / SPEED_OUTFLOW, new LinearEasing());

        route = [route[^1]];
      }

      if (isPrinted && (good.Destination ?? good) is Blockchain.Block blockPrinted)
      {
        good.Arrival.TrySetResult();

        await WaitInWindow(this, blockPrinted.Departure);
      }

      if (FindCenter(controlPlace, ItemsFlights) is Point pointEnd)
      {
        List<Point> routeDuct = isPrinted
          ? FindCenter(printer, ItemsFlights) is Point pointParser ? [pointParser] : []
          : isMined || isForgingCovered
          ? []
          : TraceRouteDuct(blockchain, good, isOutflow, ItemsFlights);

        foreach (Point point in routeDuct)
          ExtendRoute(route, point);

        bool isPiped = isOutflow || routeDuct.Count > 0;

        if (!isPiped)
          route.Add(pointEnd);
        else if (!isPrinted)
          ExtendRoute(route, pointEnd);

        double secondsRoute = isPiped ? (route.Count - 1) * SPACING_ROUTE / SPEED_OUTFLOW : SECONDS_FLIGHT;

        if (isOutflow && good is Blockchain.Anchor)
          _ = Task.Delay(TimeSpan.FromSeconds(Math.Max(0, secondsRoute - SECONDS_HOP))).ContinueWith(_ => good.Arrival.TrySetResult(), TaskScheduler.FromCurrentSynchronizationContext());

        await AnimateRoute(container, route, OFFSET_CENTER_GEM, secondsRoute, isPiped ? new LinearEasing() : new CubicEaseInOut());

        if (isFed)
          await AnimateCondensation(container, isDissolving: true);
        else if (isPrinted)
          await Print(printer, (ContentPresenter)container, controlPlace);

        if (isOutflow && good is Blockchain.Anchor anchorProduct)
          await FuseAnchor((ContentPresenter)container, anchorProduct, controlPlace.FindAncestorOfType<PanelSwirl>());
      }
    }

    bool isDissolved = controlPlace?.FindAncestorOfType<ItemsControl>() == ItemsLiquid;

    if (isDissolved)
    {
      good.Arrival.TrySetResult();

      await AnimateCondensation(container, isDissolving: true);
    }

    blockchain.Land(good);

    if (isDissolved || good == ((MainViewModel)DataContext).BlockchainBToken.Blocks.LastOrDefault())
      _ = AnimateLevel();
  }

  async Task DissolveConfirmed(Control container, Blockchain.Anchor anchor)
  {
    if (anchor.Chain.Blocks.FirstOrDefault(block => block.Anchors.Contains(anchor)) is { IsFlying: true } blockConfirming)
      await blockConfirming.Landing.Task;

    if (anchor.ReasonForNotGlowing == null)
    {
      Blink(anchor);

      await Task.Delay(TimeSpan.FromSeconds(RailLights.SECONDS_BLINK_CHORUS));
    }

    await AnimateCondensation(container, isDissolving: true);
  }

  void Blink(Blockchain.Anchor anchor)
  {
    List<Control> lights = [.. this.GetVisualDescendants().OfType<Canvas>().Where(canvas => canvas.Classes.Contains("signal"))];

    foreach (Canvas signal in lights)
    {
      foreach (Path path in signal.Children)
        path.Fill = anchor.BrushPair;

      signal.Effect = new DropShadowEffect { Color = ((ISolidColorBrush)anchor.BrushPair).Color, BlurRadius = RADIUS_GLOW_SIGNAL, OffsetX = 0, OffsetY = 0 };
    }

    if (FindControl(anchor)?.FindAncestorOfType<Block>()?.GetVisualDescendants().OfType<Path>().FirstOrDefault(path => path.Name == "PathGlowBlock") is Path pathGlowBlock)
    {
      pathGlowBlock.Fill = anchor.BrushPair;
      lights.Add(pathGlowBlock);
    }

    foreach (Control light in lights)
      _ = Animate(light, 0, RailLights.SECONDS_BLINK_CHORUS * RailLights.COUNT_BLINKS_CHORUS, new LinearEasing(), (OpacityProperty, [0, 1, 0, 1, 0, 1, 0]));
  }

  async Task FuseAnchor(ContentPresenter container, Blockchain.Anchor anchor, PanelSwirl swirl)
  {
    Task fusion = Fuse(container);
    Control controlReplaced = anchor.AnchorReplaced == null ? null : FindControl(anchor.AnchorReplaced);

    if (FindCenter(container, CanvasFront) is Point pointFusion)
      _ = Flash(pointFusion, SCALE_FLASH_FUSION, SECONDS_HEAT, hasPlateau: false);

    if (controlReplaced != null && FindCenter(container, controlReplaced) is Point pointOnto)
      await Animate(
        controlReplaced,
        0,
        SECONDS_DISSOLVE,
        new CubicEaseInOut(),
        (TranslateTransform.XProperty, [0, pointOnto.X - controlReplaced.Bounds.Width / 2]),
        (TranslateTransform.YProperty, [0, pointOnto.Y - controlReplaced.Bounds.Height / 2]));

    await fusion;

    if (controlReplaced != null)
      controlReplaced.IsVisible = false;

    container.ContentTemplate = (IDataTemplate)Resources["TemplateNeutronAnchor"];

    if (((AnchorerBitcoin)anchor.Chain.Tank).AnchorTXsUnconfirmed.Contains(anchor))
      anchor.Chain.SendCopy(anchor);

    await WaitInWindow(this, Task.Delay(TimeSpan.FromSeconds(SecondsArc)));

    if (swirl?.TranslatePoint(swirl.CenterStart, ItemsFlights) is Point center)
      await Swirl(container, center, swirl, isBlendingIn: true, isBlendingOut: false, () => true);
  }

  static Task Fuse(ContentPresenter container)
  {
    double[] scales = [1, SCALE_DISSOLVED];

    return Task.WhenAll(
      Animate(container.Child, SECONDS_HEAT, SECONDS_REACTION / 3, new LinearEasing(), (Visual.OpacityProperty, [1, OPACITY_OUTSHONE])),
      Animate(container.Child, 0, SECONDS_HEAT + SECONDS_REACTION / 3, new CubicEaseInOut(), (ScaleTransform.ScaleXProperty, scales), (ScaleTransform.ScaleYProperty, scales)));
  }

  static Task AnimateCondensation(Control container, bool isDissolving, double seconds = SECONDS_DISSOLVE)
  {
    double[] opacities = isDissolving ? [1, 0] : [0, 1];
    double[] scales = isDissolving ? [1, SCALE_DISSOLVED] : [SCALE_DISSOLVED, 1];

    return Animate(
      container,
      0,
      seconds,
      new CubicEaseInOut(),
      (Visual.OpacityProperty, opacities),
      (ScaleTransform.ScaleXProperty, scales),
      (ScaleTransform.ScaleYProperty, scales));
  }

  Task Print(Printer printer, ContentPresenter container, Control controlPlace)
  {
    printer.CountBlocksQueued += 1;
    printer.TaskPrintLast = controlPlace is PanelBlocks rail
      ? UnprintAfter(printer.TaskPrintLast, printer, container, rail)
      : PrintAfter(printer.TaskPrintLast, printer, container, controlPlace);

    return printer.TaskPrintLast;
  }

  async Task PrintAfter(Task printPrevious, Printer printer, ContentPresenter container, Control controlPlace)
  {
    await printPrevious;

    double secondsPrint = SECONDS_PRINT / printer.CountBlocksQueued;
    double secondsSlide = SECONDS_SLIDE / printer.CountBlocksQueued;

    printer.CountBlocksQueued -= 1;

    if (controlPlace.FindAncestorOfType<PanelBlocks>() is not PanelBlocks rail
      || rail.TranslatePoint(new Point(rail.GetPosition(0), 0), container) is not Point pointPedestal
      || FindCenter(printer, container) is not Point pointParser)
      return;

    container.ContentTemplate = (IDataTemplate)Resources["TemplatePrint"];

    Control block = container.Child;

    block.RenderTransform = new TranslateTransform(pointPedestal.X, pointPedestal.Y);

    if (((Blockchain.Block)container.DataContext).BrushPair is IBrush brush)
      printer.Laser.Background = brush;

    await Cut(printer, block, pointPedestal + ((Path)FindDescendant<Panel>(block, "layer").Children[0]).Data.Bounds.Center - pointParser, secondsPrint, [HEIGHT_PRINT, 0]);

    printer.Laser.ClearValue(BackgroundProperty);

    if (controlPlace.TranslatePoint(new Point(), container) is Point pointPlace)
      await Animate(block, 0, secondsSlide * Math.Abs(pointPlace.X - pointPedestal.X) / rail.Bounds.Width, new CubicEaseInOut(), (TranslateTransform.XProperty, [pointPedestal.X, pointPlace.X]));
  }

  async Task UnprintAfter(Task printPrevious, Printer printer, ContentPresenter container, PanelBlocks rail)
  {
    Blockchain.Block blockRolledBack = (Blockchain.Block)container.DataContext;
    TranslateTransform shift = new();

    container.ContentTemplate = (IDataTemplate)Resources["TemplatePrint"];

    Control block = container.Child;
    Panel layer = FindDescendant<Panel>(block, "layer");

    foreach (Panel panel in new[] { FindDescendant<Panel>(block, "cut"), FindDescendant<Panel>(block, "uncut"), layer })
      ((TranslateTransform)panel.RenderTransform).Y = 0;

    layer.IsVisible = false;
    block.RenderTransform = new TransformGroup { Children = [new ScaleTransform(), shift] };

    if (rail.TranslatePoint(new Point(rail.GetPosition(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0 - blockRolledBack.UnixTimeSeconds), 0), container) is Point pointPlace)
    {
      shift.X = pointPlace.X;
      shift.Y = pointPlace.Y;
      container.Opacity = 1;
    }

    await printPrevious;

    double secondsPrint = SECONDS_PRINT / printer.CountBlocksQueued;
    double secondsSlide = SECONDS_SLIDE / printer.CountBlocksQueued;
    double secondsSwallow = SECONDS_SWALLOW / printer.CountBlocksQueued;

    printer.CountBlocksQueued -= 1;

    if (rail.TranslatePoint(new Point(rail.GetPosition(0), 0), container) is not Point pointPedestal
      || FindCenter(printer, container) is not Point pointParser)
      return;

    await Animate(block, 0, secondsSlide * Math.Abs(pointPedestal.X - shift.X) / rail.Bounds.Width, new CubicEaseInOut(), (TranslateTransform.XProperty, [shift.X, pointPedestal.X]));

    if (blockRolledBack.BrushPair != null)
    {
      Task swallow = Swallow(printer, block, pointPedestal, pointParser, secondsSwallow);

      _ = Task.Delay(TimeSpan.FromSeconds(secondsSwallow * SHARE_LOCK)).ContinueWith(_ => blockRolledBack.Arrival.TrySetResult(), TaskScheduler.FromCurrentSynchronizationContext());

      await swallow;

      return;
    }

    blockRolledBack.Arrival.TrySetResult();

    if (blockRolledBack.Chain.BlocksAwaitingInsertion.FirstOrDefault(blockAwaiting => blockAwaiting.Origin == blockRolledBack) is Blockchain.Block copy)
      await copy.Landing.Task;

    layer.IsVisible = true;

    await Cut(printer, block, pointPedestal + ((Path)layer.Children[0]).Data.Bounds.Center - pointParser, secondsPrint, [0, HEIGHT_PRINT]);
  }

  async Task Swallow(Printer printer, Control block, Point pointPedestal, Point pointParser, double seconds)
  {
    Point centerStart = pointPedestal + new Vector(block.Bounds.Width / 2, block.Bounds.Height / 2);
    Vector pull = pointParser - centerStart;
    double[] shares = Enumerable.Range(0, COUNT_STEPS_SWALLOW + 1).Select(i => (double)i / COUNT_STEPS_SWALLOW).ToArray();
    double[] progresses = shares.Select(share => Math.Pow(Math.Max(0, (share - SHARE_LOCK) / (1 - SHARE_LOCK)), EXPONENT_PULL)).ToArray();
    double[] scales = progresses.Select(progress => 1 + (SCALE_SWALLOWED - 1) * progress).ToArray();

    if (FindCenter(printer, CanvasFront) is Point pointNozzle)
      _ = Flash(pointNozzle, SCALE_FLASH_FUSION, seconds * SHARE_RELEASE);

    await Task.WhenAll(
      Animate(
        block,
        0,
        seconds,
        new LinearEasing(),
        (TranslateTransform.XProperty, progresses.Select(progress => pointPedestal.X + pull.X * progress).ToArray()),
        (TranslateTransform.YProperty, progresses.Select(progress => pointPedestal.Y + pull.Y * progress).ToArray()),
        (ScaleTransform.ScaleXProperty, scales),
        (ScaleTransform.ScaleYProperty, scales),
        (Visual.OpacityProperty, shares.Select(share => Math.Clamp((1 - share) / (1 - SHARE_VANISH), 0, 1)).ToArray())),
      AimLaser(printer, seconds, scales.Select(scale => pull * -scale).ToArray()));
  }

  async Task RipTX(ContentPresenter container, Blockchain.Neutron neutron, Blockchain.Block blockRolledBack, Printer printer)
  {
    List<string> hashesTX = await blockRolledBack.HashesTX;

    await Task.Delay(TimeSpan.FromSeconds((hashesTX.IndexOf(neutron.Hash) - 1) * SECONDS_STAGGER_RETURN));

    if (FindCenter(printer, ItemsFlights) is not Point pointNozzle)
      return;

    container.ContentTemplate = (IDataTemplate)Resources["TemplateNeutronBitcoin"];

    await FlowIntoTXPool(container, neutron, [pointNozzle]);
  }

  Task FlowIntoTXPool(ContentPresenter container, Blockchain.Neutron neutron, List<Point> route)
  {
    foreach (Point point in new[] { FindCenter(FindControl(neutron.Chain.BlocksAwaitingInsertion), ItemsFlights), PanelTXPoolMiner.TranslatePoint(CenterDuct, ItemsFlights), FindCenter(FindControl(neutron), ItemsFlights) }.OfType<Point>())
      ExtendRoute(route, point);

    return FlowRoute(container, route, isCondensing: true);
  }

  async Task ReturnAnchor(ContentPresenter container, Blockchain.Anchor anchor, Blockchain.Block blockRolledBack)
  {
    if (ItemsFlights.ContainerFromItem(blockRolledBack) is not Control block
      || block.GetVisualDescendants().OfType<ItemsControl>().FirstOrDefault(control => control.ItemsSource == blockRolledBack.Anchors && control.IsEffectivelyVisible) is not ItemsControl anchors
      || FindCenter(anchors, ItemsFlights) is not Point pointBlock
      || FindCenter(FindControl(anchor), ItemsFlights) is not Point pointTank)
      return;

    List<Point> route = [pointBlock];

    foreach (Point point in TraceRoutePath("cable", anchor.Chain, ItemsFlights).Append(pointTank))
      ExtendRoute(route, point);

    container.ContentTemplate = (IDataTemplate)Resources["TemplateNeutronAnchor"];

    await FlowRoute(container, route);
  }

  static Task Cut(Printer printer, Control block, Vector aimTop, double seconds, double[] heights)
  {
    Vector[] aims = Enumerable.Range(0, COUNT_STEPS_SWIVEL + 1)
      .Select(i => aimTop + new Vector(0, heights[0] + (heights[1] - heights[0]) * i / COUNT_STEPS_SWIVEL))
      .ToArray();

    return Task.WhenAll(new Visual[] { FindDescendant<Panel>(block, "cut"), FindDescendant<Panel>(block, "layer") }
      .Select(target => Animate(target, 0, seconds, new LinearEasing(), (TranslateTransform.YProperty, heights)))
      .Append(Animate(FindDescendant<Panel>(block, "uncut"), 0, seconds, new LinearEasing(), (TranslateTransform.YProperty, heights.Select(height => -height).ToArray())))
      .Append(AimLaser(printer, seconds, aims)));
  }

  async Task CyclePlasmaMiner()
  {
    if (IsCyclingPlasmaMiner)
      return;

    IsCyclingPlasmaMiner = true;

    await AnimatePlasma(SECONDS_HEAT, [0, OPACITY_PLASMA]);

    if (PanelTXPoolMiner.TranslatePoint(CenterMiner, CanvasFront) is Point pointMiner)
      await Flash(pointMiner, 1, 0);

    await AnimatePlasma(SECONDS_COOL, [OPACITY_PLASMA, 0]);

    IsCyclingPlasmaMiner = false;
  }

  async Task Flash(Point pointCenter, double scale, double secondsDelay, bool hasPlateau = true)
  {
    double seconds = hasPlateau ? SECONDS_REACTION : 2 * SECONDS_REACTION / 3;
    TemplatedControl flash = new() { Theme = (ControlTheme)Resources["ThemeFlash"], Opacity = 0 };
    double[] scales = [0.15 * scale, 0.45 * scale, 0.55 * scale, 0.65 * scale];

    Canvas.SetLeft(flash, pointCenter.X);
    Canvas.SetTop(flash, pointCenter.Y);
    CanvasFront.Children.Add(flash);

    await Task.WhenAll(
      Animate(flash, secondsDelay, seconds, new LinearEasing(), (Visual.OpacityProperty, hasPlateau ? [0, 0.85, 0.85, 0] : [0, 0.85, 0])),
      Animate(flash, secondsDelay, seconds, new CubicEaseOut(), (ScaleTransform.ScaleXProperty, scales), (ScaleTransform.ScaleYProperty, scales)));

    Dispatcher.UIThread.Post(() => CanvasFront.Children.Remove(flash));
  }

  static Task Convert(ContentPresenter container)
  {
    _ = Animate(container.Child, SECONDS_HEAT, SECONDS_REACTION, new LinearEasing(), (Visual.OpacityProperty, [1, OPACITY_OUTSHONE, OPACITY_OUTSHONE, 1]));

    return AnimateCondensation(container, isDissolving: false, SECONDS_SWIRL);
  }

  Task AnimatePlasma(double seconds, double[] opacities)
  {
    return Animate(FlapFunctions, 0, seconds, new LinearEasing(), (Flap.OpacityPlasmaProperty, opacities));
  }

  static async Task AimLaser(Printer printer, double seconds, Vector[] aims)
  {
    Panel laser = FindDescendant<Panel>(printer.Laser, "laser");
    double[] angles = aims.Select(aim => Math.Atan2(aim.Y, aim.X) * 180 / Math.PI).ToArray();

    if (FindCenter(printer, printer.Laser.GetVisualParent()) is Point pointParser)
    {
      Canvas.SetLeft(printer.Laser, pointParser.X);
      Canvas.SetTop(printer.Laser, pointParser.Y);
    }

    laser.IsVisible = true;

    await Task.WhenAll(new Visual[] { printer, printer.Laser }.SelectMany(visual => visual.GetVisualDescendants()).OfType<Canvas>().Where(canvas => canvas.Classes.Contains("swivel"))
      .Select(canvas => Animate(canvas, 0, seconds, new LinearEasing(), (RotateTransform.AngleProperty, angles)))
      .Append(Animate(laser, 0, seconds, new LinearEasing(), (Layoutable.WidthProperty, aims.Select(aim => Math.Max(0, aim.Length - Canvas.GetLeft(laser))).ToArray()))));

    laser.IsVisible = false;
  }

  static T FindDescendant<T>(Visual visual, string nameClass) where T : StyledElement
  {
    return visual.GetVisualDescendants().OfType<T>().First(element => element.Classes.Contains(nameClass));
  }

  static Task AnimateRoute(Visual target, List<Point> route, double offsetCenter, double seconds, Easing easing)
  {
    return Animate(
      target,
      0,
      seconds,
      easing,
      (Canvas.LeftProperty, route.Select(point => point.X - offsetCenter).ToArray()),
      (Canvas.TopProperty, route.Select(point => point.Y - offsetCenter).ToArray()));
  }

  List<Point> TraceRouteDuct(Blockchain blockchain, Blockchain.Good good, bool isOutflow, Visual target)
  {
    if (isOutflow)
    {
      Point? pointDuct = PanelTXPoolMiner.TranslatePoint(CenterDuct, target);
      IEnumerable<Point?> pointsDuct = good is Blockchain.Block ? [pointDuct] : [pointDuct, FindCenter(FindControl(((MainViewModel)DataContext).BlockchainBToken.BlocksAwaitingInsertion), target)];

      return [.. pointsDuct.OfType<Point>()];
    }

    if (good.Origin is string)
      return TraceRoutePath("poolGuard", blockchain, target);

    if (good.Origin is Blockchain.Block)
      return TraceRoutePath("cable", blockchain, target);

    return [];
  }

  static Point? FindCenter(Control control, Visual target)
  {
    return control?.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), target);
  }

  Path FindPath(string classPath, Blockchain blockchain)
  {
    return this.GetVisualDescendants().OfType<Path>().FirstOrDefault(path => path.Classes.Contains(classPath) && path.DataContext == blockchain && path.IsEffectivelyVisible);
  }

  List<Point> TraceRoutePath(string classPath, Blockchain blockchain, Visual target)
  {
    return FindPath(classPath, blockchain) is Path path ? SampleRoute(path.Data).Select(point => path.TranslatePoint(point, target)).OfType<Point>().ToList() : [];
  }

  static void ExtendRoute(List<Point> route, Point point, double spacing = SPACING_ROUTE)
  {
    route.AddRange(SampleRoute(new LineGeometry(route[^1], point), spacing).Skip(1));
  }

  static List<Point> SampleRoute(Geometry geometry, double spacing = SPACING_ROUTE)
  {
    double length = geometry.ContourLength;
    int countSteps = Math.Max(1, (int)Math.Ceiling(length / spacing));
    List<Point> points = [];

    for (int i = 0; i <= countSteps; i++)
      if (geometry.TryGetPointAtDistance(length * i / countSteps, out Point point))
        points.Add(point);

    return points;
  }

  internal static Task Animate(Visual target, double secondsDelay, double seconds, Easing easing, params (AvaloniaProperty Property, double[] Values)[] tracks)
  {
    Animation animation = new()
    {
      Delay = TimeSpan.FromSeconds(secondsDelay),
      Duration = TimeSpan.FromSeconds(seconds),
      Easing = easing,
      FillMode = FillMode.Forward
    };

    int countKeyFrames = tracks[0].Values.Length;

    for (int i = 0; i < countKeyFrames; i++)
    {
      KeyFrame keyFrame = new() { Cue = new Cue((double)i / (countKeyFrames - 1)) };

      foreach ((AvaloniaProperty property, double[] values) in tracks)
        keyFrame.Setters.Add(new Setter(property, values[i]));

      animation.Children.Add(keyFrame);
    }

    return WaitInWindow(target, animation.RunAsync(target));
  }

  Control FindControl(object shown)
  {
    return this.GetVisualDescendants()
      .OfType<Control>()
      .FirstOrDefault(control => control is ItemsControl itemsControl
        ? itemsControl.ItemsSource == shown
        : control.DataContext == shown && ItemsControl.ItemsControlFromItemContainer(control) is ItemsControl itemsOwner && itemsOwner != ItemsFlights);
  }

  class EasingKick(double secondsFlight) : Easing
  {
    public override double Ease(double progress)
    {
      return progress + SECONDS_LEAD / secondsFlight * (1 - Math.Exp(-progress * secondsFlight / SECONDS_LAUNCH)) * (1 - progress);
    }
  }
}
