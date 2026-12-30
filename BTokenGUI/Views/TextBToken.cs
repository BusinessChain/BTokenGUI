using System;
using Avalonia.Data;
using Avalonia.Data.Converters;
using BTokenGUI.Models;

namespace BTokenGUI.Views;

public class TextBToken
{
  internal static readonly BindingBase BindingUnit = CompiledBinding.Create((UnitBToken unit) => unit.Name, UnitBToken.Chosen);

  static readonly FuncMultiValueConverter<object, string> Converter = new(values => values[0] switch
  {
    long amount => UnitBToken.Chosen.Format(amount),
    Func<string> text => text(),
    _ => null
  });

  [AssignBinding]
  public BindingBase Content { get; set; }

  public string StringFormat { get; set; }


  public BindingBase ProvideValue()
  {
    return new MultiBinding { Bindings = [Content, BindingUnit], Converter = Converter, StringFormat = StringFormat };
  }
}
