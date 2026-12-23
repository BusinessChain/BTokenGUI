using System;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Styling;

namespace BTokenGUI.Views;

public class RingLoading : Control
{
  const int COUNT_DOTS = 9;
  const double FRACTION_DIAMETER_HEAD = 0.21;
  const double FRACTION_DIAMETER_TAIL = 0.085;
  const double SECONDS_TURN = 1.2;

  public static readonly StyledProperty<double> IndexHeadProperty = AvaloniaProperty.Register<RingLoading, double>(nameof(IndexHead));

  public double IndexHead
  {
    get { return GetValue(IndexHeadProperty); }
    set { SetValue(IndexHeadProperty, value); }
  }


  static RingLoading()
  {
    AffectsRender<RingLoading>(IndexHeadProperty);
  }

  public RingLoading()
  {
    Styles.Add(new Style(selector => selector.OfType<RingLoading>())
    {
      Animations =
      {
        new Animation
        {
          Duration = TimeSpan.FromSeconds(SECONDS_TURN),
          IterationCount = IterationCount.Infinite,
          Children =
          {
            new KeyFrame { Cue = new Cue(0), Setters = { new Setter(IndexHeadProperty, 0.0) } },
            new KeyFrame { Cue = new Cue(1), Setters = { new Setter(IndexHeadProperty, (double)COUNT_DOTS) } }
          }
        }
      }
    });
  }

  public override void Render(DrawingContext context)
  {
    double size = Math.Min(Bounds.Width, Bounds.Height);
    double radiusRing = size * (1 - FRACTION_DIAMETER_HEAD) / 2;
    IBrush brush = TextElement.GetForeground(this);

    for (int i = 0; i < COUNT_DOTS; i++)
    {
      double fractionTail = (IndexHead - i + COUNT_DOTS) % COUNT_DOTS / (COUNT_DOTS - 1);

      if (fractionTail >= 1)
        continue;

      double angle = 2 * Math.PI * i / COUNT_DOTS;
      double radiusDot = size * (FRACTION_DIAMETER_HEAD + (FRACTION_DIAMETER_TAIL - FRACTION_DIAMETER_HEAD) * fractionTail) / 2;

      using (context.PushOpacity(1 - fractionTail))
        context.DrawEllipse(brush, null, new Rect(Bounds.Size).Center + radiusRing * new Vector(Math.Cos(angle), Math.Sin(angle)), radiusDot, radiusDot);
    }
  }
}
