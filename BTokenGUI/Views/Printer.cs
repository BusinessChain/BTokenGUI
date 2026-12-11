using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.Primitives;

namespace BTokenGUI.Views;

public class Printer : TemplatedControl
{
  public static readonly StyledProperty<TemplatedControl> LaserProperty = AvaloniaProperty.Register<Printer, TemplatedControl>(nameof(Laser));

  internal Task TaskPrintLast = Task.CompletedTask;
  internal int CountBlocksQueued;


  public TemplatedControl Laser
  {
    get { return GetValue(LaserProperty); }
    set { SetValue(LaserProperty, value); }
  }
}
