using System.Threading.Tasks;
using Avalonia.Controls.Primitives;

namespace BTokenGUI.Views;

public class Printer : TemplatedControl
{
  internal Task TaskPrintLast = Task.CompletedTask;
  internal int CountBlocksQueued;
}
