using System;
using System.Collections.Generic;
using System.Collections.Specialized;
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
  const double SECONDS_DRAW = 1.25;
  const double SECONDS_CREATION = 2 * SECONDS_DRAW;
  const double SPACING_ROUTE = 6;
  const double SPEED_OUTFLOW = 128;
  const double SECONDS_HEAT = 1.25;
  const double SECONDS_COOL = 1.25;
  const double SECONDS_SWIRL = SECONDS_HEAT + SECONDS_REACTION + SECONDS_COOL;
  const double OPACITY_PLASMA = 0.85;
  const double SECONDS_PRINT = 4;
  const double HEIGHT_PRINT = 78;
  const int COUNT_STEPS_SWIVEL = 16;
  const double SPEED_TRANSPORT = 96;
  const double OFFSET_INSERT = 36;
  const double SECONDS_SWING = 0.6;
  const double SCALE_SWUNG = -0.25;
  const double BOTTOM_LIQUID = 60;
  const double HEIGHT_LIQUID = 61.541;
  const double SECONDS_LEVEL = 1.5;
  const double SECONDS_DISSOLVE = 0.6;
  const double SCALE_DISSOLVED = 0.4;
  const double OFFSET_CENTER_RING = 3;
  const double SECONDS_BEAM_FLASH = 0.8;
  const double SCALE_BEAM_RECEPTOR = 0.6;
  const double SCALE_BEAM_CELL = 0.35;

  bool IsCyclingNeutrons;


  public MiningView()
  {
    InitializeComponent();

    ItemsFlights.ContainerPrepared += StartFlight;
    ItemsRingsInbound.ContainerPrepared += ReleaseRing;

    foreach (TemplatedControl nozzle in CanvasNozzlesOutbound.Children)
    {
      TemplatedControl shadow = new() { Theme = nozzle.Theme, Classes = { "shadow" } };

      Canvas.SetLeft(shadow, Canvas.GetLeft(nozzle));
      Canvas.SetTop(shadow, Canvas.GetTop(nozzle));
      CanvasNozzlesOutboundShadow.Children.Add(shadow);
    }

    StyledProperty<double>[] propertiesAim = [NozzleInbound.AimXProperty, NozzleInbound.AimYProperty, NozzleInbound.AimZProperty];

    foreach (NozzleInbound nozzle in CanvasNozzlesInbound.Children)
    {
      NozzleInbound shadow = new() { IsShadow = true, IsBlock = nozzle.IsBlock, Effect = new BlurEffect { Radius = 8 } };
      TemplatedControl beam = new() { Theme = (ControlTheme)Resources["ThemeBeam"], Classes = { "beam" } };
      Canvas pipe = new() { RenderTransformOrigin = RelativePoint.TopLeft, RenderTransform = new RotateTransform(), Children = { beam } };

      foreach (StyledProperty<double> property in propertiesAim)
        shadow.Bind(property, nozzle.GetObservable(property));

      Canvas.SetLeft(shadow, Canvas.GetLeft(nozzle));
      Canvas.SetTop(shadow, Canvas.GetTop(nozzle));
      CanvasNozzlesInboundShadow.Children.Add(shadow);
      Canvas.SetRight(beam, 0);
      CanvasPipesInbound.Children.Add(pipe);

      nozzle.PropertyChanged += (_, args) =>
      {
        if (propertiesAim.Any(property => property == args.Property))
          PlaceBeam(nozzle, pipe);
      };
    }

    CanvasNozzlesOutbound.LayoutUpdated += (_, _) => AimNozzles();
  }

  void AimNozzles()
  {
    if (ItemsBlocksBitcoin.TranslatePoint(new Point(0, ItemsBlocksBitcoin.Bounds.Height), CanvasNozzlesOutbound) is not Point pointTop
      || ItemsBlocksBToken.TranslatePoint(new Point(), CanvasNozzlesOutbound) is not Point pointBottom)
      return;

    if (CanvasNozzlesOutbound.IsEffectivelyVisible)
      for (int i = 0; i < CanvasNozzlesOutbound.Children.Count; i++)
      {
        Control pipe = ItemsPipesOutbound.ContainerFromIndex(i);

        AimNozzle(CanvasNozzlesOutbound.Children[i], CanvasNozzlesOutboundShadow.Children[i], pipe, ((Network.Peer)pipe?.DataContext)?.IP, pointTop, pointBottom);
      }

    if (CanvasInbound.IsEffectivelyVisible && DataContext is MainViewModel { NetworkBToken: Network network } && FindBorderInbound() is (Point pointTopInbound, Point pointBottomInbound))
      for (int i = 0; i < CanvasNozzlesInbound.Children.Count; i++)
      {
        NozzleInbound nozzle = (NozzleInbound)CanvasNozzlesInbound.Children[i];
        Control pipe = CanvasPipesInbound.Children[i];
        Point pointSocket = new(Canvas.GetLeft(nozzle), Canvas.GetTop(nozzle));
        string iP = network.ConnectionsInbound
          .FirstOrDefault(c => !c.IsLeaving && (i < Network.COUNT_SLOTS ? c.IndexSlotSegments == i : c.IndexSlotBlocks == i - Network.COUNT_SLOTS))?.IP;

        nozzle.Aim(iP == null ? null : FindPointPeer(iP, pointTopInbound, pointBottomInbound) - pointSocket);
        pipe.IsVisible = iP != null;
        FindDescendant<Control>(pipe, "beam").Width = FindLengthBeam(pointSocket, pointTopInbound, pointBottomInbound);
      }
  }

  static void AimNozzle(Control nozzle, Control shadow, Control pipe, string iP, Point pointTop, Point pointBottom)
  {
    Point pointSocket = new(Canvas.GetLeft(nozzle), Canvas.GetTop(nozzle));
    RotateTransform swivel = (RotateTransform)FindDescendant<Canvas>(nozzle, "swivel").RenderTransform;
    double angle = 0;

    FindDescendant<Canvas>(shadow, "swivel").RenderTransform = swivel;
    nozzle.Classes.Set("lit", iP != null);

    if (iP != null)
    {
      Vector aim = FindPointPeer(iP, pointTop, pointBottom) - pointSocket;

      Canvas.SetLeft(pipe, pointSocket.X);
      Canvas.SetTop(pipe, pointSocket.Y);
      pipe.RenderTransform = swivel;
      FindDescendant<Control>(pipe, "beam").Width = FindLengthBeam(pointSocket, pointTop, pointBottom);
      angle = Math.Atan2(-aim.Y, -aim.X) * 180 / Math.PI;
    }

    swivel.Angle = angle;
    ((RotateTransform)FindDescendant<Canvas>(nozzle, "bellows").RenderTransform).Angle = angle / 2;
  }

  static double FindLengthBeam(Point pointOrigin, Point pointTop, Point pointBottom)
  {
    return Math.Max(Point.Distance(pointTop, pointOrigin), Point.Distance(pointBottom, pointOrigin));
  }

  static void PlaceBeam(NozzleInbound nozzle, Control pipe)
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

  (Point Top, Point Bottom)? FindBorderInbound()
  {
    if (ItemsBlocksBitcoin.TranslatePoint(new Point(), CanvasInbound) is not Point pointBorder)
      return null;

    return (new Point(pointBorder.X, 0), new Point(pointBorder.X, CanvasInbound.Height));
  }

  async void ReleaseRing(object sender, ContainerPreparedEventArgs e)
  {
    Control ring = e.Container;
    Network.Peer connection = (Network.Peer)ring.DataContext;
    bool isArriving = connection.IndexQueue >= 0;

    ring.Opacity = 0;

    await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded);

    if ((isArriving ? FindCenter(PadReceptor, CanvasInbound) : FindPlaceRing(connection)) is not Point pointStart)
      return;

    Canvas.SetLeft(ring, pointStart.X - OFFSET_CENTER_RING);
    Canvas.SetTop(ring, pointStart.Y - OFFSET_CENTER_RING);
    ring.Transitions = (Transitions)Resources["TransitionsRing"];

    if (isArriving && FindBorderInbound() is (Point pointTop, Point pointBottom))
      await FlashBeam(pointStart, FindPointPeer(connection.IP, pointTop, pointBottom), SCALE_BEAM_RECEPTOR);

    ring.Opacity = 1;
    connection.PropertyChanged += (_, args) =>
    {
      if (args.PropertyName is nameof(Network.Peer.IndexQueue) or nameof(Network.Peer.IndexCell) or nameof(Network.Peer.IndexSlotSegments) or nameof(Network.Peer.IndexSlotBlocks) or nameof(Network.Peer.IsLeaving))
        ArrangeInbound(ring);
    };
    ArrangeInbound(ring);
  }

  void ArrangeInbound(Control ring)
  {
    Network.Peer connection = (Network.Peer)ring.DataContext;

    if (!connection.IsLeaving && FindPlaceRing(connection) is Point point)
    {
      Canvas.SetLeft(ring, point.X - OFFSET_CENTER_RING);
      Canvas.SetTop(ring, point.Y - OFFSET_CENTER_RING);
    }

    HoneycombInbound.InvalidateVisual();
    AimNozzles();
  }

  Point? FindPlaceRing(Network.Peer connection)
  {
    if (connection.IndexSlotSegments >= 0)
      return CanvasNozzlesInbound.Children[connection.IndexSlotSegments].TranslatePoint(new Point(), CanvasInbound);

    if (connection.IndexSlotBlocks >= 0)
      return CanvasNozzlesInbound.Children[Network.COUNT_SLOTS + connection.IndexSlotBlocks].TranslatePoint(new Point(), CanvasInbound);

    if (connection.IndexCell >= 0)
      return HoneycombInbound.TranslatePoint(HoneycombInbound.GetCenterCell(connection.IndexCell), CanvasInbound);

    if (connection.IndexQueue >= 0)
      return FindCenter(CanvasQueueInbound.Children[Math.Min(connection.IndexQueue, CanvasQueueInbound.Children.Count - 1)], CanvasInbound);

    return null;
  }

  void PulseCells(MainViewModel viewModel, NotifyCollectionChangedEventArgs args)
  {
    if (args.NewItems == null || !viewModel.BlockchainBToken.IsPlaced || viewModel.NetworkBToken == null || !CanvasInbound.IsEffectivelyVisible || FindBorderInbound() is not (Point pointTop, Point pointBottom))
      return;

    foreach (Blockchain.Chip chip in args.NewItems)
      if (viewModel.NetworkBToken.ConnectionsInbound.FirstOrDefault(c => c.IP == chip.IPPeerRelaying && c.IndexCell >= 0 && !c.IsLeaving) is Network.Peer connection
        && HoneycombInbound.TranslatePoint(HoneycombInbound.GetCenterCell(connection.IndexCell), CanvasInbound) is Point pointCell)
        _ = FlashBeam(pointCell, FindPointPeer(connection.IP, pointTop, pointBottom), SCALE_BEAM_CELL);
  }

  async Task FlashBeam(Point pointOrigin, Point pointTarget, double scaleThickness)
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

    await Animate(beam, 0, SECONDS_BEAM_FLASH, new LinearEasing(), (Visual.OpacityProperty, [0, 1, 1, 0]));

    Dispatcher.UIThread.Post(() => CanvasFlashesInbound.Children.Remove(holder));
  }

  protected override void OnDataContextChanged(EventArgs e)
  {
    base.OnDataContextChanged(e);

    if (DataContext is MainViewModel viewModel)
    {
      viewModel.Mining.WalletBToken.PropertyChanged += (_, args) =>
      {
        if (args.PropertyName == nameof(Mining.Wallet.Level))
          _ = AnimateLevel();
      };

      viewModel.BlockchainBToken.TXsPool.CollectionChanged += (_, args) => PulseCells(viewModel, args);
    }
  }

  Task AnimateLevel()
  {
    Mining.Wallet tank = ((MainViewModel)DataContext).Mining.WalletBToken;

    if (tank.Level is not double level || tank.Chips.Any(chip => chip.IsFlying))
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

    container.Opacity = 0;

    await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded);

    bool isOutflow = good.Origin == null;
    bool isPrinted = good.Origin == blockchain.BlocksAwaitingAnchor;
    Control controlPlace = FindControl(good.Destination ?? good);
    bool isInflow = controlPlace == null && good is Blockchain.Chip;
    bool isMiniature = isOutflow && good is Blockchain.Block;
    bool isMined = good.Origin == blockchain.TXsPool;
    bool isSubmitted = good.Origin == blockchain.Tank.Chips && blockchain.TXsPool.Contains(good);

    if ((isInflow || isOutflow || isPrinted) && !isMiniature)
      ((ContentPresenter)container).ContentTemplate = (IDataTemplate)Resources["TemplateNeutronBitcoin"];

    if (isMined)
      ((ContentPresenter)container).ContentTemplate = (IDataTemplate)Resources["TemplateNeutron"];

    Control controlOrigin = isOutflow ? PanelConverter : FindControl(good.Origin) ?? ItemsBlocksBitcoin;

    if (FindCenter(controlOrigin, ItemsFlights) is Point pointOrigin)
    {
      List<Point> route = [pointOrigin];

      Canvas.SetLeft(container, pointOrigin.X - OFFSET_CENTER_GEM);
      Canvas.SetTop(container, pointOrigin.Y - OFFSET_CENTER_GEM);
      container.Opacity = isInflow || isOutflow ? 0 : 1;

      if (isInflow || isOutflow)
        await Task.Delay(TimeSpan.FromSeconds(SECONDS_CREATION + (isOutflow ? SECONDS_INFLOW + (isMiniature ? SECONDS_HEAT : SECONDS_SWIRL) : 0)));

      container.Opacity = 1;

      if (isMined || isSubmitted)
      {
        List<Point> routePipe = TraceRoutePath("neckTank", blockchain, ItemsFlights);

        if (isSubmitted)
        {
          routePipe.Reverse();

          await AnimateCondensation((ContentPresenter)container, isDissolving: false);
        }
        else if (FindCenter(ItemsLiquid, ItemsFlights) is Point pointTank)
          routePipe.Add(pointTank);

        foreach (Point point in routePipe)
          ExtendRoute(route, point);

        await AnimateRoute(container, route, (route.Count - 1) * SPACING_ROUTE / SPEED_OUTFLOW, new LinearEasing());

        ((ContentPresenter)container).ContentTemplate = (IDataTemplate)Resources[isMined ? "TemplateChip" : "TemplateNeutron"];

        if (isMined)
          await AnimateCondensation((ContentPresenter)container, isDissolving: false);

        route = [route[^1]];
      }

      if (FindCenter(isInflow ? PanelConverter : controlPlace, ItemsFlights) is Point pointEnd)
      {
        List<Point> routeDuct = TraceRouteDuct(blockchain, good, isInflow, isOutflow, ItemsFlights);

        foreach (Point point in routeDuct)
          ExtendRoute(route, point);

        bool isPiped = isOutflow || isSubmitted || routeDuct.Count > 0;

        if (!isPiped)
          route.Add(pointEnd);
        else if (!isPrinted)
          ExtendRoute(route, pointEnd);

        await AnimateRoute(
          container,
          route,
          isInflow ? SECONDS_INFLOW : isPiped ? (route.Count - 1) * SPACING_ROUTE / SPEED_OUTFLOW : SECONDS_FLIGHT,
          isPiped ? new LinearEasing() : new CubicEaseInOut());

        if (isInflow)
        {
          _ = CycleNeutrons(container);

          await Task.Delay(TimeSpan.FromSeconds(SECONDS_SWIRL));
        }

        if (isPrinted)
          await Print((ContentPresenter)container, controlPlace);
      }
    }

    bool isDissolved = controlPlace?.FindAncestorOfType<ItemsControl>() == ItemsLiquid;

    if (isDissolved)
      await AnimateCondensation((ContentPresenter)container, isDissolving: true);

    blockchain.Land(good);

    if (isDissolved)
      _ = AnimateLevel();
  }

  static Task AnimateCondensation(ContentPresenter container, bool isDissolving)
  {
    double[] opacities = isDissolving ? [1, 0] : [0, 1];
    double[] scales = isDissolving ? [1, SCALE_DISSOLVED] : [SCALE_DISSOLVED, 1];

    return Animate(
      container.Child,
      0,
      SECONDS_DISSOLVE,
      new CubicEaseInOut(),
      (Visual.OpacityProperty, opacities),
      (ScaleTransform.ScaleXProperty, scales),
      (ScaleTransform.ScaleYProperty, scales));
  }

  async Task Print(ContentPresenter container, Control controlPlace)
  {
    if (BedPrint.TranslatePoint(new Point(), container) is not Point pointBed || FindCenter(CanvasNozzle, container) is not Point pointNozzle)
      return;

    container.ContentTemplate = (IDataTemplate)Resources["TemplatePrint"];

    Control block = container.Child;
    Panel layer = FindDescendant<Panel>(block, "layer");
    Vector aimTop = pointBed + ((Path)layer.Children[0]).Data.Bounds.Center - pointNozzle;

    Vector[] aims = Enumerable.Range(0, COUNT_STEPS_SWIVEL + 1)
      .Select(i => aimTop + new Vector(0, HEIGHT_PRINT * (COUNT_STEPS_SWIVEL - i) / COUNT_STEPS_SWIVEL))
      .ToArray();

    double[] angles = aims.Select(aim => Math.Atan2(aim.Y, aim.X) * 180 / Math.PI).ToArray();

    block.RenderTransform = new TranslateTransform(pointBed.X, pointBed.Y);
    PanelLaser.IsVisible = true;

    await Task.WhenAll(new Animatable[] { FindDescendant<Panel>(block, "cut"), layer }
      .Select(target => Animate(target, 0, SECONDS_PRINT, new LinearEasing(), (TranslateTransform.YProperty, [HEIGHT_PRINT, 0])))
      .Append(Animate(FindDescendant<Panel>(block, "uncut"), 0, SECONDS_PRINT, new LinearEasing(), (TranslateTransform.YProperty, [-HEIGHT_PRINT, 0])))
      .Append(Animate(PanelLaser, 0, SECONDS_PRINT, new LinearEasing(), (Layoutable.WidthProperty, aims.Select(aim => aim.Length - Canvas.GetLeft(PanelLaser)).ToArray())))
      .Append(AnimateSwivel(SECONDS_PRINT, new LinearEasing(), angles)));

    PanelLaser.IsVisible = false;

    await Task.WhenAll(
      Animate(layer, 0, SECONDS_COOL, new LinearEasing(), (Visual.OpacityProperty, [1, 0])),
      AnimateSwivel(SECONDS_COOL, new CubicEaseInOut(), [angles[^1], angles[0]]));

    if (controlPlace.TranslatePoint(new Point(), container) is Point pointPlace)
    {
      List<Point> routeCarriage = [pointBed];

      ExtendRoute(routeCarriage, new Point(pointBed.X, pointPlace.Y - OFFSET_INSERT));

      List<Point> routeInsert = [routeCarriage[^1]];

      ExtendRoute(routeInsert, new Point(pointBed.X, pointPlace.Y));
      ExtendRoute(routeInsert, pointPlace);

      await Task.WhenAll(AnimateTransport(block, routeCarriage, new Point()), AnimateTransport(CanvasPlatform, routeCarriage, pointBed));
      await Animate(CanvasSwing, 0, SECONDS_SWING, new CubicEaseInOut(), (ScaleTransform.ScaleXProperty, [1, SCALE_SWUNG]));
      await AnimateTransport(block, routeInsert, new Point());

      routeCarriage.Reverse();

      _ = ReturnCarriage(routeCarriage, pointBed);
    }
  }

  async Task ReturnCarriage(List<Point> route, Point pointBed)
  {
    await AnimateTransport(CanvasPlatform, route, pointBed);
    await Animate(CanvasSwing, 0, SECONDS_SWING, new CubicEaseInOut(), (ScaleTransform.ScaleXProperty, [SCALE_SWUNG, 1]));
  }

  static Task AnimateTransport(Animatable target, List<Point> route, Point origin)
  {
    return Animate(
      target,
      0,
      (route.Count - 1) * SPACING_ROUTE / SPEED_TRANSPORT,
      new CubicEaseInOut(),
      (TranslateTransform.XProperty, route.Select(point => point.X - origin.X).ToArray()),
      (TranslateTransform.YProperty, route.Select(point => point.Y - origin.Y).ToArray()));
  }

  async Task CycleNeutrons(Control container)
  {
    if (IsCyclingNeutrons)
      return;

    IsCyclingNeutrons = true;

    await AnimatePlasma(SECONDS_HEAT, [0, OPACITY_PLASMA]);

    if (FindCenter(PanelConverter, CanvasFront) is Point pointConverter)
    {
      Canvas.SetLeft(PanelFlash, pointConverter.X - PanelFlash.Width / 2);
      Canvas.SetTop(PanelFlash, pointConverter.Y - PanelFlash.Height / 2);

      double[] scalesFlash = [0.15, 0.45, 0.55, 0.65];

      await Task.WhenAll(
        AnimateGlow(container),
        Animate(PanelFlash, 0, SECONDS_REACTION, new LinearEasing(), (Visual.OpacityProperty, [0, 0.85, 0.85, 0])),
        Animate(PanelFlash, 0, SECONDS_REACTION, new CubicEaseOut(), (ScaleTransform.ScaleXProperty, scalesFlash), (ScaleTransform.ScaleYProperty, scalesFlash)));
    }

    await AnimatePlasma(SECONDS_COOL, [OPACITY_PLASMA, 0]);

    IsCyclingNeutrons = false;
  }

  Task AnimatePlasma(double seconds, double[] opacities)
  {
    return Task.WhenAll(new[] { PathRingPlasmaBack, PathRingPlasmaFront }.Select(path => Animate(path, 0, seconds, new LinearEasing(), (Visual.OpacityProperty, opacities))));
  }

  Task AnimateSwivel(double seconds, Easing easing, double[] angles)
  {
    return Task.WhenAll(new[] { CanvasSwivel, CanvasSwivelShadow }.Select(canvas => Animate(canvas, 0, seconds, easing, (RotateTransform.AngleProperty, angles))));
  }

  static Task AnimateGlow(Control container)
  {
    return Animate(FindDescendant<Path>(container, "flash"), 0, SECONDS_REACTION, new LinearEasing(), (Visual.OpacityProperty, [0, 1, 1, 0]));
  }

  static T FindDescendant<T>(Visual visual, string nameClass) where T : StyledElement
  {
    return visual.GetVisualDescendants().OfType<T>().First(element => element.Classes.Contains(nameClass));
  }

  static Task AnimateRoute(Animatable target, List<Point> route, double seconds, Easing easing)
  {
    return Animate(
      target,
      0,
      seconds,
      easing,
      (Canvas.LeftProperty, route.Select(point => point.X - OFFSET_CENTER_GEM).ToArray()),
      (Canvas.TopProperty, route.Select(point => point.Y - OFFSET_CENTER_GEM).ToArray()));
  }

  List<Point> TraceRouteDuct(Blockchain blockchain, Blockchain.Good good, bool isInflow, bool isOutflow, Visual target)
  {
    if (isOutflow && good is Blockchain.Anchor)
      return TraceRoutePath("neckAnchor", blockchain, target);

    if (isOutflow && good is Blockchain.Block)
      return FindCenter(PortHatch, target) is Point pointHatch ? [pointHatch] : [];

    if (good.Origin == blockchain.BlocksAwaitingAnchor)
      return FindCenter(CanvasNozzle, target) is Point pointNozzle ? [pointNozzle] : [];

    if (isInflow)
      return TraceRoutePath("neckChip", blockchain, target);

    if (good is Blockchain.Anchor && good.Origin == blockchain.Anchors)
      return TraceRoutePath("busbarAnchor", blockchain, target);

    if (good is Blockchain.Chip && good.Origin is Blockchain.Block)
      return TraceRoutePath("busbarChip", blockchain, target).AsEnumerable().Reverse().ToList();

    if (good is Blockchain.Chip && good.Destination is Blockchain.Block)
      return TraceRoutePath("busbarChip", blockchain, target);

    return [];
  }

  static Point? FindCenter(Control control, Visual target)
  {
    return control?.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), target);
  }

  Path FindPath(string classPath, Blockchain blockchain)
  {
    return this.GetVisualDescendants().OfType<Path>().FirstOrDefault(path => path.Classes.Contains(classPath) && path.DataContext == blockchain);
  }

  List<Point> TraceRoutePath(string classPath, Blockchain blockchain, Visual target)
  {
    return FindPath(classPath, blockchain) is Path path ? SampleRoute(path.Data).Select(point => path.TranslatePoint(point, target)).OfType<Point>().ToList() : [];
  }

  static void ExtendRoute(List<Point> route, Point point)
  {
    route.AddRange(SampleRoute(new LineGeometry(route[^1], point)).Skip(1));
  }

  static List<Point> SampleRoute(Geometry geometry)
  {
    double length = geometry.ContourLength;
    int countSteps = Math.Max(1, (int)Math.Ceiling(length / SPACING_ROUTE));
    List<Point> points = [];

    for (int i = 0; i <= countSteps; i++)
      if (geometry.TryGetPointAtDistance(length * i / countSteps, out Point point))
        points.Add(point);

    return points;
  }

  static Task Animate(Animatable target, double secondsDelay, double seconds, Easing easing, params (AvaloniaProperty Property, double[] Values)[] tracks)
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

    return animation.RunAsync(target);
  }

  Control FindControl(object shown)
  {
    return this.GetVisualDescendants()
      .OfType<Control>()
      .FirstOrDefault(control => control is ItemsControl itemsControl
        ? itemsControl.ItemsSource == shown
        : control.DataContext == shown && ItemsControl.ItemsControlFromItemContainer(control) is ItemsControl itemsOwner && itemsOwner != ItemsFlights);
  }
}
