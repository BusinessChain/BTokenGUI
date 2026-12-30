using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using BTokenGUI.Models;

namespace BTokenGUI.Views;

public class FieldBToken : TextBox
{
  public static readonly StyledProperty<long?> AmountProperty = AvaloniaProperty.Register<FieldBToken, long?>(nameof(Amount), defaultBindingMode: BindingMode.TwoWay);
  static readonly StyledProperty<string> UnitProperty = AvaloniaProperty.Register<FieldBToken, string>("Unit");

  public long? Amount
  {
    get { return GetValue(AmountProperty); }
    set { SetValue(AmountProperty, value); }
  }

  protected override Type StyleKeyOverride
  {
    get { return typeof(TextBox); }
  }


  public FieldBToken()
  {
    Bind(UnitProperty, TextBToken.BindingUnit);
  }

  protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
  {
    base.OnPropertyChanged(change);

    if (change.Property == TextProperty || change.Property == UnitProperty && Amount == null)
      ReadAmount();
    else if (change.Property == UnitProperty || change.Property == AmountProperty && Amount != UnitBToken.Chosen.Read(Text))
      ShowAmount();
  }

  protected override void OnLostFocus(FocusChangedEventArgs e)
  {
    base.OnLostFocus(e);

    if (Amount != null)
      ShowAmount();
  }

  void ReadAmount()
  {
    SetCurrentValue(AmountProperty, UnitBToken.Chosen.Read(Text));
    DataValidationErrors.SetErrors(this, Amount == null && !string.IsNullOrEmpty(Text) ? [UnitBToken.Chosen.DescribeNumber()] : null);
  }

  void ShowAmount()
  {
    SetCurrentValue(TextProperty, Amount is long amount ? UnitBToken.Chosen.FormatNumber(amount) : null);
  }
}
