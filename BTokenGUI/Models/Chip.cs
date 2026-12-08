using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.Models;

public partial class Blockchain
{
  public partial class Chip : Good
  {
    public int Index { get; }

    public string HashBlock { get; }

    [ObservableProperty]
    public partial long Value { get; set; }

    public long Fee { get; }

    [ObservableProperty]
    public partial double FeeRelative { get; set; }

    [ObservableProperty]
    public partial TX TX { get; set; }

    public string Category { get; init; }

    public Anchor Anchor { get; }

    public string IPPeerRelaying { get; }

    string NameBlockchain;
    bool IsLoadingTX;


    public Chip(Anchor anchor, string hash, int index, long value, string category)
    {
      Anchor = anchor;
      Hash = hash;
      Index = index;
      Value = value;
      Category = category;
      BrushPair = anchor.BrushPair;
    }

    public Chip(JsonElement output, string nameBlockchain, bool isPaired)
    {
      Hash = output.GetProperty("hashTX").GetString();
      Index = output.GetProperty("index").GetInt32();
      HashBlock = output.GetProperty("hashBlock").GetString();
      Value = output.GetProperty("value").GetInt64();
      NameBlockchain = nameBlockchain;

      if (isPaired)
        BrushPair = CreateBrushPair(Hash);
    }

    public Chip(JsonElement tX)
    {
      Hash = tX.GetProperty("hash").GetString();
      BrushPair = CreateBrushPair(Hash);
      Fee = tX.GetProperty("fee").GetInt64();
      TX = new TX(tX);

      if (tX.TryGetProperty("ipPeerRelaying", out JsonElement iPPeerRelaying))
        IPPeerRelaying = iPPeerRelaying.GetString();
    }

    public Chip(Chip chip)
    {
      BrushPair = chip.BrushPair;
      FeeRelative = chip.FeeRelative;
    }

    [RelayCommand]
    async Task LoadTX()
    {
      if (TX != null || IsLoadingTX)
        return;

      IsLoadingTX = true;

      List<JsonElement> tXsJSON = await LoadTXsBlock(NameBlockchain, HashBlock);

      if (tXsJSON?.FirstOrDefault(tX => tX.GetProperty("hash").GetString() == Hash) is JsonElement tXJSON && tXJSON.ValueKind == JsonValueKind.Object)
        TX = new TX(tXJSON);

      IsLoadingTX = false;
    }
  }
}
