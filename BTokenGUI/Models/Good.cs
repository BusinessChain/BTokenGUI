using System;
using System.Threading.Tasks;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BTokenGUI.Models;

public partial class Blockchain
{
  public partial class Good : ObservableObject
  {
    public string Hash { get; protected set; }

    public IBrush BrushPair { get; init; }

    public object Origin { get; set; }

    public object Destination { get; set; }

    public Blockchain Chain { get; set; }

    public TaskCompletionSource Arrival { get; private set; } = new();

    public TaskCompletionSource Landing { get; private set; } = new();

    [ObservableProperty]
    public partial bool IsFlying { get; set; }

    [ObservableProperty]
    public partial bool IsExploding { get; set; }


    partial void OnIsFlyingChanged(bool value)
    {
      if (value)
      {
        Arrival = new();
        Landing = new();
      }
    }

    internal static IBrush CreateBrushPair(string hash)
    {
      byte[] bytes = Convert.FromHexString(hash[^6..]);

      return new SolidColorBrush(Color.FromRgb(bytes[0], bytes[1], bytes[2]));
    }
  }
}
