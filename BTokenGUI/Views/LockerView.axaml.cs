using Avalonia.Controls;
using Avalonia.Data.Converters;
using BTokenGUI.Models;

namespace BTokenGUI.Views;

public partial class LockerView : UserControl
{
  public static readonly FuncValueConverter<long, string> ConverterCoins = new(units => $"{units / TankBToken.UNITS_PER_COIN:0.########}");
  public static readonly FuncValueConverter<decimal?, bool> ConverterPositive = new(number => number > 0);

  public LockerView()
  {
    InitializeComponent();
  }
}
