using System.Linq;
using Avalonia.Controls;
using Avalonia.Data.Converters;

namespace BTokenGUI.Views;

public partial class NetworkView : UserControl
{
  public static readonly FuncMultiValueConverter<object, bool> ConverterDiffer = new(values => values.Distinct().Count() > 1);

  public NetworkView()
  {
    InitializeComponent();
  }
}
