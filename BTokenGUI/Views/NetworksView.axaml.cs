using System.Linq;
using Avalonia.Controls;
using Avalonia.Data.Converters;

namespace BTokenGUI.Views;

public partial class NetworksView : UserControl
{
  public static readonly FuncMultiValueConverter<bool, bool> ConverterDiffer = new(values => values.Distinct().Count() > 1);

  public NetworksView()
  {
    InitializeComponent();
  }
}
