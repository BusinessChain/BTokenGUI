using System.Linq;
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

  Canvas CanvasFace;
  Canvas CanvasNozzles;
  Canvas CanvasPipes;
  (Point Top, Point Bottom)? BorderPeers;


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
    CanvasPipes = e.NameScope.Find<Canvas>("CanvasPipes");

    Canvas shadows = new() { Children = { new Path { Data = (Geometry)this.FindResource("GeometryBoxOutbound"), Fill = Brushes.Black, Effect = new BlurEffect { Radius = 8 } } } };

    Canvas.SetLeft(shadows, Canvas.GetLeft(this));
    Canvas.SetTop(shadows, Canvas.GetTop(this));
    Shadow.Children.Add(shadows);
    MiningView.MountNozzles(CanvasNozzles, shadows, CanvasPipes, ThemeBeam);

    foreach (Nozzle nozzle in CanvasNozzles.Children)
    {
      Panel glow = new() { Width = 2 * MiningView.OFFSET_CENTER_RING, Height = 2 * MiningView.OFFSET_CENTER_RING, Children = { new Path { Theme = (ControlTheme)this.FindResource("ThemeGlowBase"), Classes = { "glow" } } } };
      Point pointBase = new Point(Canvas.GetLeft(nozzle), Canvas.GetTop(nozzle)) * CanvasFace.RenderTransform.Value.Invert();

      Canvas.SetLeft(glow, pointBase.X - MiningView.OFFSET_CENTER_RING);
      Canvas.SetTop(glow, pointBase.Y - MiningView.OFFSET_CENTER_RING);
      CanvasFace.Children.Add(glow);
      nozzle.PropertyChanged += (_, args) =>
      {
        if (args.Property == Nozzle.IsLitProperty)
          glow.Classes.Set("glowing", nozzle.IsLit);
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
}
