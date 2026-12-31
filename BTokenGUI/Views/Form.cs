using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using BTokenGUI.Models;

namespace BTokenGUI.Views;

public class Form : ContentControl
{
  public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<Form, string>(nameof(Title));
  public static readonly StyledProperty<WalletKeys> WalletProperty = AvaloniaProperty.Register<Form, WalletKeys>(nameof(Wallet));
  public static readonly StyledProperty<Control> ChooserProperty = AvaloniaProperty.Register<Form, Control>(nameof(Chooser));
  public static readonly StyledProperty<bool> IsUnitShownProperty = AvaloniaProperty.Register<Form, bool>(nameof(IsUnitShown));
  public static readonly StyledProperty<ICommand> CommandCloseProperty = AvaloniaProperty.Register<Form, ICommand>(nameof(CommandClose));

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

  public Control Chooser
  {
    get { return GetValue(ChooserProperty); }
    set { SetValue(ChooserProperty, value); }
  }

  public bool IsUnitShown
  {
    get { return GetValue(IsUnitShownProperty); }
    set { SetValue(IsUnitShownProperty, value); }
  }

  public ICommand CommandClose
  {
    get { return GetValue(CommandCloseProperty); }
    set { SetValue(CommandCloseProperty, value); }
  }
}
