using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using static BTokenGUI.Models.Blockchain;

namespace BTokenGUI.Models;

public partial class Tank : ObservableObject
{
  protected Mining Mining;

  public string TitleWithdrawal { get; }

  public Blockchain Chain { get; set; }

  public ObservableCollection<Chip> Chips { get; } = [];

  [ObservableProperty]
  public partial long? Funds { get; set; }


  public Tank(Mining mining, string titleWithdrawal)
  {
    Mining = mining;
    TitleWithdrawal = titleWithdrawal;
  }

  [RelayCommand]
  void OpenPanel()
  {
    Mining.OpenFormWithdrawal(this);
  }
}

public partial class AnchorerBitcoin : Tank
{
  public ObservableCollection<Anchor> AnchorTXsUnconfirmed { get; } = [];

  public ObservableCollection<Anchor> AnchorTXsConfirmed { get; } = [];

  public ObservableCollection<Chip> OutputsAnchored { get; } = [];

  [ObservableProperty]
  public partial string Address { get; set; }

  [ObservableProperty]
  public partial long? FundsUnconfirmed { get; set; }

  [ObservableProperty]
  public partial long ValueAnchored { get; set; }

  [ObservableProperty]
  public partial long FeesAnchors { get; set; }


  public AnchorerBitcoin(Mining mining, string titleWithdrawal)
    : base(mining, titleWithdrawal)
  {
  }

  internal Dictionary<string, (Anchor Anchor, ObservableCollection<Anchor> Place)> FindPlacesAnchor()
  {
    return AnchorTXsUnconfirmed
      .Select(anchor => (anchor, AnchorTXsUnconfirmed))
      .Concat(Chain.Blocks.SelectMany(block => block.Anchors.Select(anchor => (anchor, block.Anchors))))
      .ToDictionary(placeAnchor => placeAnchor.anchor.Hash);
  }

  internal void PlaceAnchors(JsonElement anchorsJSON, Dictionary<string, (Anchor Anchor, ObservableCollection<Anchor> Place)> placesAnchor, int heightTip)
  {
    List<Anchor> anchorTXsConfirmed = [];
    List<Anchor> anchorsNew = [];

    foreach (JsonElement anchorJSON in anchorsJSON.EnumerateArray())
    {
      string hash = anchorJSON.GetProperty("hash").GetString();

      Anchor anchor;
      ObservableCollection<Anchor> place;

      if (placesAnchor.Remove(hash, out (Anchor Anchor, ObservableCollection<Anchor> Place) placeAnchor))
        (anchor, place) = placeAnchor;
      else
        (anchor, place) = (AnchorTXsConfirmed.FirstOrDefault(anchorConfirmed => anchorConfirmed.Hash == hash) ?? new Anchor(anchorJSON), null);

      int heightConfirmed = anchorJSON.GetProperty("heightConfirmed").GetInt32();

      if (heightConfirmed > 0)
      {
        anchor.Confirmations = heightTip - heightConfirmed + 1;
        anchorTXsConfirmed.Add(anchor);
      }

      if (anchor.IsFlying)
        continue;

      bool isSentBefore = anchor.IsSent;

      anchor.Update(anchorJSON);

      if (anchor.IsSent && !isSentBefore && place == AnchorTXsUnconfirmed && Chain.IsPlaced)
        Chain.SendCopy(anchor);

      Block blockConfirmed = anchor.HeightConfirmed == 0 ? null : Chain.Blocks.FirstOrDefault(block => block.Height == anchor.HeightConfirmed);

      int heightEligible = anchor.LockTime + 1;

      if (anchor.IsMissed)
        anchor.ReasonForNotGlowing = $"The anchor was not mined in Bitcoin block {heightEligible}, the only block in which it can win.";
      else if (blockConfirmed != null && anchor.HeightConfirmed != heightEligible)
        anchor.ReasonForNotGlowing = $"The anchor was mined in Bitcoin block {anchor.HeightConfirmed}, but it can win only in Bitcoin block {heightEligible}.";
      else if (blockConfirmed != null && !blockConfirmed.HashesAnchorWinner.Contains(anchor.HashBlockReferenced))
        anchor.ReasonForNotGlowing = $"Another anchor won the draw in Bitcoin block {anchor.HeightConfirmed}.";
      else
        anchor.ReasonForNotGlowing = null;

      ObservableCollection<Anchor> destination = anchor.HeightConfirmed == 0 ? AnchorTXsUnconfirmed : blockConfirmed?.Anchors;

      if (destination == place)
        continue;

      if (destination == null)
      {
        place?.Remove(anchor);
        continue;
      }

      if (place == null && destination == AnchorTXsUnconfirmed && Chain.IsPlaced)
        anchorsNew.Add(anchor);

      Chain.Move(anchor, place, destination, destination.Count);
    }

    foreach ((Anchor anchor, ObservableCollection<Anchor> place) in placesAnchor.Values)
    {
      if (AnchorTXsUnconfirmed.Any(anchorPlaced => anchorPlaced.AnchorReplaced == anchor))
        continue;

      if (place == AnchorTXsUnconfirmed && anchorsNew.FirstOrDefault(anchorNew => anchorNew.TX.Inputs.Select(GetOutputSpent).Intersect(anchor.TX.Inputs.Select(GetOutputSpent)).Any()) is Anchor anchorReplacing)
        anchorReplacing.AnchorReplaced = anchor;
      else
        place.Remove(anchor);
    }

    if (!anchorTXsConfirmed.Select(anchor => anchor.Hash).SequenceEqual(AnchorTXsConfirmed.Select(anchor => anchor.Hash)))
    {
      AnchorTXsConfirmed.Clear();
      anchorTXsConfirmed.ForEach(AnchorTXsConfirmed.Add);
    }
  }

  static (string HashTX, string Index) GetOutputSpent(List<Block.Field> input)
  {
    return (input.First(field => field.Name == "tXIDOutput").Value, input.First(field => field.Name == "indexOutput").Value);
  }

  internal void ShowTXsSent()
  {
    foreach ((string hash, List<string> iPsPeers) in Chain.Network.TakeTXsSentNew(hashTX => !AnchorTXsUnconfirmed.Any(anchorPlaced => anchorPlaced.Hash == hashTX && anchorPlaced.IsFlying)))
    {
      Anchor anchor = AnchorTXsUnconfirmed.FirstOrDefault(anchorPlaced => anchorPlaced.Hash == hash);
      Good copy = Mining.Flights.FirstOrDefault(good => good.Origin == (anchor ?? (object)this) && good.Destination == null);

      if (copy != null)
        copy.Destination = iPsPeers;
      else if (Chain.IsPlaced)
        Mining.Flights.Add(new Good { BrushPair = anchor?.BrushPair, Destination = iPsPeers, Chain = Chain });
    }
  }

  internal void PlaceOutputsAnchored(JsonElement anchorer)
  {
    Dictionary<(string, int), long> valuesAnchored = anchorer.GetProperty("outputsAnchored").EnumerateArray()
      .ToDictionary(outputJSON => (outputJSON.GetProperty("hashTX").GetString(), outputJSON.GetProperty("index").GetInt32()), outputJSON => outputJSON.GetProperty("value").GetInt64());

    List<Chip> outputsAnchored = [];
    long fundsUnconfirmed = 0;
    long valueAnchored = 0;
    long feesAnchors = 0;

    foreach (JsonElement anchorJSON in anchorer.GetProperty("anchors").EnumerateArray().Where(anchorJSON => anchorJSON.GetProperty("heightConfirmed").GetInt32() == 0))
    {
      string hash = anchorJSON.GetProperty("hash").GetString();
      Anchor anchor = AnchorTXsUnconfirmed.Concat(Chain.Blocks.SelectMany(block => block.Anchors)).First(anchorPlaced => anchorPlaced.Hash == hash);
      string prefixCategory = anchorJSON.GetProperty("isMissed").GetBoolean() ? "missed " : "";
      List<JsonElement> outputsJSON = anchorJSON.GetProperty("outputs").EnumerateArray().ToList();

      feesAnchors += anchorJSON.GetProperty("fee").GetInt64();

      foreach (JsonElement inputJSON in anchorJSON.GetProperty("inputs").EnumerateArray())
      {
        (string HashTX, int Index) output = (inputJSON.GetProperty("tXIDOutput").GetString(), inputJSON.GetProperty("indexOutput").GetInt32());

        if (valuesAnchored.TryGetValue(output, out long valueInput))
        {
          outputsAnchored.Add(new Chip(anchor, output.HashTX, output.Index, valueInput, prefixCategory + "anchor, not counted"));
          valueAnchored += valueInput;
        }
      }

      for (int i = 0; i < outputsJSON.Count; i++)
        if (outputsJSON[i].TryGetProperty("value", out JsonElement valueChange))
        {
          outputsAnchored.Add(new Chip(anchor, hash, i, valueChange.GetInt64(), prefixCategory + "change"));
          fundsUnconfirmed += valueChange.GetInt64();
        }
    }

    FundsUnconfirmed = fundsUnconfirmed;
    ValueAnchored = valueAnchored;
    FeesAnchors = feesAnchors;

    if (!outputsAnchored.Select(chip => (chip.Hash, chip.Index, chip.Category)).SequenceEqual(OutputsAnchored.Select(chip => (chip.Hash, chip.Index, chip.Category))))
    {
      OutputsAnchored.Clear();
      outputsAnchored.ForEach(OutputsAnchored.Add);
    }
  }
}

public partial class TankBToken : Tank
{
  const decimal UNITS_PER_BTK = 100_000_000;

  static readonly int[] CountsCoinbaseLabeled = [1, 5, 10, 20, 50, 200];

  [ObservableProperty]
  public partial double? Level { get; set; }

  [ObservableProperty]
  public partial long BlockReward { get; set; }

  [ObservableProperty]
  public partial List<string> LabelsScale { get; set; }


  public TankBToken(Mining mining, string titleWithdrawal)
    : base(mining, titleWithdrawal)
  {
  }

  partial void OnBlockRewardChanged(long value)
  {
    LabelsScale = CountsCoinbaseLabeled.Select(count => (count * value / UNITS_PER_BTK).ToString("0.########")).ToList();
  }
}
