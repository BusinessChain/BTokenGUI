using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Styling;
using BTokenGUI.Models;

namespace BTokenGUI.Views;

public class BoxOutbound : TemplatedControl
{
  public static readonly StyledProperty<Network> NetworkProperty = AvaloniaProperty.Register<BoxOutbound, Network>(nameof(Network));
  public static readonly StyledProperty<Canvas> ShadowProperty = AvaloniaProperty.Register<BoxOutbound, Canvas>(nameof(Shadow));
  public static readonly StyledProperty<ControlTheme> ThemeBeamProperty = AvaloniaProperty.Register<BoxOutbound, ControlTheme>(nameof(ThemeBeam));

  const double SECONDS_CHARGE = 0.9;
  const double SECONDS_DISCHARGE = 0.12;
  const double START_HUM = 0.6;
  const double DEPTH_HUM = 0.3;
  const double OPACITY_HALO = 0.75;

  Path PathHalo;
  Canvas CanvasFace;
  Canvas CanvasNozzles;
  Canvas CanvasCharge;
  Canvas CanvasPipes;
  (Point Top, Point Bottom)? BorderPeers;
  Stopwatch WatchCharge;
  double SecondsRelease;


  public Network Network
  {
    get { return GetValue(NetworkProperty); }
    set { SetValue(NetworkProperty, value); }
  }

  public Canvas Shadow
  {
    get { return GetValue(ShadowProperty); }
    set { SetValue(ShadowProperty, value); }
  }

  public ControlTheme ThemeBeam
  {
    get { return GetValue(ThemeBeamProperty); }
    set { SetValue(ThemeBeamProperty, value); }
  }

  protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
  {
    base.OnPropertyChanged(change);

    if (change.Property == NetworkProperty && Network != null)
      Network.PeersOutbound.CollectionChanged += (_, _) => AimNozzles();
  }

  protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
  {
    base.OnApplyTemplate(e);

    PathHalo = e.NameScope.Find<Path>("PathHalo");
    CanvasFace = e.NameScope.Find<Canvas>("CanvasFace");
    CanvasNozzles = e.NameScope.Find<Canvas>("CanvasNozzles");
    CanvasCharge = e.NameScope.Find<Canvas>("CanvasCharge");
    CanvasPipes = e.NameScope.Find<Canvas>("CanvasPipes");

    Canvas shadows = new() { Children = { new Path { Data = (Geometry)this.FindResource("GeometryBoxOutbound"), Fill = Brushes.Black, Effect = new BlurEffect { Radius = 8 } } } };

    Canvas.SetLeft(shadows, Canvas.GetLeft(this));
    Canvas.SetTop(shadows, Canvas.GetTop(this));
    Shadow.Children.Add(shadows);
    MiningView.MountNozzles(CanvasNozzles, shadows, CanvasPipes, ThemeBeam);

    foreach ((Nozzle nozzle, Canvas pipe) in CanvasNozzles.Children.Cast<Nozzle>().Zip(CanvasPipes.Children.Cast<Canvas>()))
    {
      Path glow = new() { Theme = (ControlTheme)this.FindResource("ThemeGlowBase") };
      Path socket = new() { Theme = (ControlTheme)this.FindResource("ThemeChargeSocket") };
      TemplatedControl mouth = new() { Theme = (ControlTheme)this.FindResource("ThemeChargeMouth") };
      Point pointSocket = new(Canvas.GetLeft(nozzle), Canvas.GetTop(nozzle));
      Point pointBase = pointSocket * CanvasFace.RenderTransform.Value.Invert();

      Canvas.SetLeft(glow, pointBase.X - MiningView.OFFSET_CENTER_RING);
      Canvas.SetTop(glow, pointBase.Y - MiningView.OFFSET_CENTER_RING);
      CanvasFace.Children.Add(glow);
      Canvas.SetLeft(socket, pointSocket.X);
      Canvas.SetTop(socket, pointSocket.Y);
      socket.Bind(Shape.FillProperty, this.GetObservable(BackgroundProperty));
      CanvasCharge.Children.Add(socket);
      mouth.Bind(BackgroundProperty, this.GetObservable(BackgroundProperty));
      mouth.Bind(OpacityProperty, CanvasCharge.GetObservable(OpacityProperty));
      pipe.Children.Insert(0, mouth);
      nozzle.PropertyChanged += (_, args) =>
      {
        if (args.Property == Nozzle.IsLitProperty)
          glow.Opacity = nozzle.IsLit ? 1 : 0;
      };
    }
  }

  public void AimNozzles(Point pointTop, Point pointBottom)
  {
    BorderPeers = (pointTop, pointBottom);
    AimNozzles();
  }

  void AimNozzles()
  {
    if (BorderPeers is (Point pointTop, Point pointBottom) && Network != null)
      MiningView.AimNozzlesBox(CanvasNozzles, CanvasPipes, i => Network.PeersOutbound.ElementAtOrDefault(i)?.IP, pointTop, pointBottom);
  }

  public (Nozzle Nozzle, Canvas Pipe)? FindNozzle(string iP)
  {
    int index = Network.PeersOutbound.ToList().FindIndex(peer => peer.IP == iP);

    return index < 0 ? null : ((Nozzle)CanvasNozzles.Children[index], (Canvas)CanvasPipes.Children[index]);
  }

  public Point? FindCenterFace(Visual target)
  {
    return CanvasFace.TranslatePoint(((Path)CanvasFace.Children[0]).Data.Bounds.Center, target);
  }

  public async Task Charge(IBrush brush)
  {
    Stopwatch watch = Stopwatch.StartNew();

    WatchCharge = watch;
    SecondsRelease = double.PositiveInfinity;
    Background = brush;

    while (WatchCharge == watch)
    {
      double seconds = watch.Elapsed.TotalSeconds;
      double progress = Math.Min(seconds / SECONDS_CHARGE, 1);
      double hum = Math.Max(0, (progress - START_HUM) / (1 - START_HUM));
      double charge = seconds < SecondsRelease
        ? progress * (1 - DEPTH_HUM * hum * MiningView.Noise((int)(seconds / MiningView.SECONDS_FLICKER)))
        : Math.Pow(Math.Max(0, 1 - (seconds - SecondsRelease) / SECONDS_DISCHARGE), 3);

      PathHalo.Opacity = OPACITY_HALO * charge;
      CanvasCharge.Opacity = charge;

      if (seconds >= SecondsRelease + SECONDS_DISCHARGE)
        WatchCharge = null;

      await MiningView.WaitFrame(this);
    }
  }

  public Task Discharge()
  {
    if (WatchCharge is not Stopwatch watch)
      return Task.CompletedTask;

    double seconds = watch.Elapsed.TotalSeconds;

    SecondsRelease = Math.Max(SECONDS_CHARGE, seconds);

    return Task.Delay(TimeSpan.FromSeconds(SecondsRelease - seconds));
  }
}
