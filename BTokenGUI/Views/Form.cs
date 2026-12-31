using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using BTokenGUI.Models;

namespace BTokenGUI.Views;

public class Form : ContentControl
{
  public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<Form, string>(nameof(Title));
  public static readonly StyledProperty<WalletKeys> WalletProperty = AvaloniaProperty.Register<Form, WalletKeys>(nameof(Wallet));
  public static readonly StyledProperty<Control> BarProperty = AvaloniaProperty.Register<Form, Control>(nameof(Bar));
  public static readonly StyledProperty<ICommand> CommandCloseProperty = AvaloniaProperty.Register<Form, ICommand>(nameof(CommandClose));

  public Form()
  {
    this.BindClass("pictured", CompiledBinding.Create((Form form) => form.Wallet.Image, this, converter: ObjectConverters.IsNotNull), null);
  }

  public string Title
  {
    get { return GetValue(TitleProperty); }
    set { SetValue(TitleProperty, value); }
  }

  public WalletKeys Wallet
  {
    get { return GetValue(WalletProperty); }
    set { SetValue(WalletProperty, value); }
  }

  public Control Bar
  {
    get { return GetValue(BarProperty); }
    set { SetValue(BarProperty, value); }
  }

  public ICommand CommandClose
  {
    get { return GetValue(CommandCloseProperty); }
    set { SetValue(CommandCloseProperty, value); }
  }
}
