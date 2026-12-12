using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BTokenGUI.Models;

public partial class Blockchain
{
  public partial class Neutron : Good
  {
    public long Fee { get; }

    [ObservableProperty]
    public partial double FeeRelative { get; set; }

    public TX TX { get; }

    public string IPPeerRelaying { get; }


    public Neutron(JsonElement tX)
    {
      Hash = tX.GetProperty("hash").GetString();
      BrushPair = CreateBrushPair(Hash);
      Fee = tX.GetProperty("fee").GetInt64();
      TX = new TX(tX);

      if (tX.TryGetProperty("ipPeerRelaying", out JsonElement iPPeerRelaying))
        IPPeerRelaying = iPPeerRelaying.GetString();
    }

    public Neutron(Neutron neutron)
    {
      BrushPair = neutron.BrushPair;
      FeeRelative = neutron.FeeRelative;
    }
  }
}
