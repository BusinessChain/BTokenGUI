using System;
using System.Collections.Generic;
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

  internal const double SECONDS_CHARGE = 0.15;
  const double SECONDS_DISCHARGE = 0.12;

  Canvas CanvasFace;
  Canvas CanvasNozzles;
  Canvas CanvasCharge;
  Canvas CanvasPipes;
  (Point Top, Point Bottom)? BorderPeers;
  List<Canvas> GlowsBase = [];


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
      ControlTheme themeGlow = (ControlTheme)this.FindResource("ThemeGlowNozzle");
      Canvas glow = new() { Children = { new Path { Theme = themeGlow }, new Path { Theme = themeGlow } } };
      Path socket = new() { Theme = (ControlTheme)this.FindResource("ThemeChargeSocket") };
      TemplatedControl mouth = new() { Theme = (ControlTheme)this.FindResource("ThemeChargeMouth") };
      Point pointSocket = new(Canvas.GetLeft(nozzle), Canvas.GetTop(nozzle));
      Point pointBase = pointSocket * CanvasFace.RenderTransform.Value.Invert();

      Canvas.SetLeft(glow, pointBase.X - MiningView.OFFSET_CENTER_RING);
      Canvas.SetTop(glow, pointBase.Y - MiningView.OFFSET_CENTER_RING);
      CanvasFace.Children.Add(glow);
      GlowsBase.Add(glow);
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
          glow.Children[0].Opacity = nozzle.IsLit ? 1 : 0;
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

  public (Nozzle Nozzle, Canvas Pipe, Canvas GlowBase)? FindNozzle(string iP)
  {
    int index = Network.PeersOutbound.ToList().FindIndex(peer => peer.IP == iP);

    return index < 0 ? null : ((Nozzle)CanvasNozzles.Children[index], (Canvas)CanvasPipes.Children[index], GlowsBase[index]);
  }

  public Point? FindCenterFace(Visual target)
  {
    return CanvasFace.TranslatePoint(((Path)CanvasFace.Children[0]).Data.Bounds.Center, target);
  }

  public Task Charge(Canvas glowBase, IBrush brush, double seconds)
  {
    ((Path)glowBase.Children[1]).Fill = brush;

    return Fade(seconds, progress =>
    {
      glowBase.Children[0].Opacity = 1 - progress;
      glowBase.Children[1].Opacity = progress;
    });
  }

  public async Task Discharge(Nozzle nozzle, Canvas glowBase)
  {
    await Fade(SECONDS_DISCHARGE, progress => glowBase.Children[1].Opacity = Math.Pow(1 - progress, 3));

    glowBase.Children[0].Opacity = nozzle.IsLit ? 1 : 0;
  }

  async Task Fade(double seconds, Action<double> show)
  {
    Stopwatch watch = Stopwatch.StartNew();
    double progress = 0;

    while (progress < 1)
    {
      await MiningView.WaitFrame(this);

      progress = Math.Min(watch.Elapsed.TotalSeconds / seconds, 1);
      show(progress);
    }
  }
}
