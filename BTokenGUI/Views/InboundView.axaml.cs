using Avalonia.Controls;
using BTokenGUI.Models;
using BTokenGUI.ViewModels;

namespace BTokenGUI.Views;

public partial class InboundView : UserControl
{
  public InboundView()
  {
    InitializeComponent();
  }

  void SetCountBoxes(object sender, NumericUpDownValueChangedEventArgs e)
  {
    Network network = ((MainViewModel)DataContext).NetworkBToken;

    if (e.NewValue is decimal countBoxes && countBoxes != network.CountBoxesNextStart)
      network.SetCountBoxesCommand.Execute((int)countBoxes);
  }
}
