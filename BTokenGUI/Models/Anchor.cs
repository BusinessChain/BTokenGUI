using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BTokenGUI.Models;

public partial class Blockchain
{
  public partial class Anchor : Good
  {
    public TX TX { get; }

    public int HeightConfirmed { get; private set; }

    public string HashBlockReferenced { get; }

    public int LockTime { get; }

    public bool IsMissed { get; internal set; }

    public bool IsSent { get; private set; }

    public Anchor AnchorReplaced { get; set; }

    public bool IsForeign { get; }

    [ObservableProperty]
    public partial string ReasonForNotGlowing { get; set; }

    [ObservableProperty]
    public partial int Confirmations { get; set; }


    public Anchor(JsonElement anchor)
    {
      Hash = anchor.GetProperty("hash").GetString();
      LockTime = anchor.GetProperty("lockTime").GetInt32();
      TX = new TX(anchor);
      HashBlockReferenced = GetHashBlockReferenced(anchor);
      BrushPair = CreateBrushPair(HashBlockReferenced);
    }

    public Anchor(string hashBlockReferenced, Block blockConfirmed)
    {
      Hash = hashBlockReferenced;
      HashBlockReferenced = hashBlockReferenced;
      BrushPair = CreateBrushPair(hashBlockReferenced);
      IsForeign = true;

      if (!blockConfirmed.HashesAnchorWinner.Contains(hashBlockReferenced))
        ReasonForNotGlowing = $"Another anchor won the draw in Bitcoin block {blockConfirmed.Height}.";
    }

    internal static string GetHashBlockReferenced(JsonElement anchor)
    {
      return anchor.GetProperty("outputs").EnumerateArray()
        .First(output => output.TryGetProperty("hashBlockReferenced", out _))
        .GetProperty("hashBlockReferenced").GetString();
    }

    public void Update(JsonElement anchor)
    {
      IsMissed = anchor.GetProperty("isMissed").GetBoolean();
      IsSent = anchor.GetProperty("isSent").GetBoolean();
      HeightConfirmed = anchor.GetProperty("heightConfirmed").GetInt32();
    }

    internal void UpdateReasonForNotGlowing(Block blockConfirmed)
    {
      int heightEligible = LockTime + 1;

      if (IsMissed)
        ReasonForNotGlowing = $"The anchor was not mined in Bitcoin block {heightEligible}, the only block in which it can win.";
      else if (blockConfirmed != null && HeightConfirmed != heightEligible)
        ReasonForNotGlowing = $"The anchor was mined in Bitcoin block {HeightConfirmed}, but it can win only in Bitcoin block {heightEligible}.";
      else if (blockConfirmed != null && !blockConfirmed.HashesAnchorWinner.Contains(HashBlockReferenced))
        ReasonForNotGlowing = $"Another anchor won the draw in Bitcoin block {HeightConfirmed}.";
      else
        ReasonForNotGlowing = null;
    }
  }
}
