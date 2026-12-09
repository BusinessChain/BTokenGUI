using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.Models;

public partial class Blockchain : ObservableObject
{
  const int COUNT_POLLS_CHASE = 7;

  public string Name { get; }
  public ObservableCollection<Block> Blocks { get; } = [];
  public ObservableCollection<Block> BlocksMinedAwaitingAnchor { get; } = [];
  public ObservableCollection<Anchor> AnchorTXsUnconfirmed { get; } = [];
  public ObservableCollection<Chip> TXPool { get; } = [];
  public Tank Tank { get; }
  public Network Network { get; set; }
  [ObservableProperty]
  public partial bool IsPlaced { get; set; }
  [ObservableProperty]
  public partial bool IsFormTXPoolOpen { get; set; }
  [ObservableProperty]
  public partial bool IsFormRailOpen { get; set; }
  [ObservableProperty]
  public partial bool IsFormCanisterOpen { get; set; }
  [ObservableProperty]
  public partial bool IsBellOn { get; set; } = !File.Exists(PathBell) || bool.Parse(File.ReadAllText(PathBell));
  [ObservableProperty]
  [NotifyCanExecuteChangedFor(nameof(ShiftBlockRailCommand))]
  public partial Block BlockRail { get; set; }
  public IBrush BrushTip { get; private set; }
  public DateTime TimeStartChase { get; private set; }
  public DateTime TimeStartChorus { get; private set; }
  Blockchain BlockchainParent;
  string HashTip;
  int HeightTip;
  int CountPollsChase;
  ObservableCollection<Good> Flights;
  List<Block> BlocksTakingTXs = [];
  bool IsDepartingTXs;
  HashSet<string> HashesBlockPurged = [];
  static readonly string PathBell = Path.Combine(Wallet.DirectoryWallet, "bell");


  public Blockchain(string name, Blockchain blockchainParent, Tank tank, ObservableCollection<Good> flights)
  {
    Name = name;
    BlockchainParent = blockchainParent;
    Tank = tank;
    Tank.Chain = this;
    Flights = flights;

    Blocks.CollectionChanged += (_, _) => ShiftBlockRailCommand.NotifyCanExecuteChanged();
  }

  [RelayCommand]
  void OpenFormTXPool()
  {
    IsFormTXPoolOpen = true;
  }

  [RelayCommand]
  void CloseFormTXPool()
  {
    IsFormTXPoolOpen = false;
  }

  [RelayCommand]
  void OpenFormRail()
  {
    BlockRail = Blocks.LastOrDefault();
    IsFormRailOpen = true;
  }

  [RelayCommand(CanExecute = nameof(CanShiftBlockRail))]
  void ShiftBlockRail(int step)
  {
    BlockRail = Blocks[Blocks.IndexOf(BlockRail) + step];
  }

  bool CanShiftBlockRail(int step)
  {
    int index = Blocks.IndexOf(BlockRail) + step;

    return index >= 0 && index < Blocks.Count;
  }

  [RelayCommand]
  void CloseFormRail()
  {
    IsFormRailOpen = false;
  }

  [RelayCommand]
  void OpenFormCanister()
  {
    IsFormCanisterOpen = true;
  }

  [RelayCommand]
  void CloseFormCanister()
  {
    IsFormCanisterOpen = false;
  }

  partial void OnIsBellOnChanged(bool value)
  {
    File.WriteAllText(PathBell, value.ToString());
  }

  public void Update(JsonElement snapshotState)
  {
    Dictionary<string, (Anchor Anchor, ObservableCollection<Anchor> Place)> placesAnchor = AnchorTXsUnconfirmed
      .Select(anchor => (anchor, AnchorTXsUnconfirmed))
      .Concat(Blocks.SelectMany(block => block.Anchors.Select(anchor => (anchor, block.Anchors))))
      .ToDictionary(placeAnchor => placeAnchor.anchor.Hash);

    HashSet<string> hashesBlockPlaced = Blocks.Select(block => block.Hash).ToHashSet();

    PlaceBlocks(snapshotState.GetProperty("headers"), Blocks, ReleaseMiniature);

    if (BlockchainParent != null)
      PurgeBlocks(snapshotState.GetProperty("blocksRejected"));

    if (snapshotState.TryGetProperty("miner", out JsonElement miner) && miner.TryGetProperty("blocksMinedAwaitingAnchor", out JsonElement blocksMinedAwaitingAnchor))
      PlaceBlocks(blocksMinedAwaitingAnchor, BlocksMinedAwaitingAnchor, (block, index) =>
      {
        Move(block, null, BlocksMinedAwaitingAnchor, index);
        _ = VisitMiner(block);
      });

    PlaceChips(snapshotState);

    if (snapshotState.TryGetProperty("anchorer", out JsonElement anchorer))
    {
      PlaceAnchors(anchorer.GetProperty("anchors"), placesAnchor);
      PlaceOutputsAnchored(anchorer);
      ShowTXsSent();
    }

    if (snapshotState.TryGetProperty("tXPool", out JsonElement tXPool))
      PlaceTXPool(tXPool, Blocks.Where(block => !hashesBlockPlaced.Contains(block.Hash)));

    JsonElement tip = snapshotState.GetProperty("tip");

    UpdateLights(tip.GetProperty("hash").GetString(), tip.GetProperty("height").GetInt32());

    IsPlaced = true;
  }

  void UpdateLights(string hashTip, int heightTip)
  {
    if (hashTip != HashTip)
    {
      if (HashTip != null)
      {
        TimeStartChorus = DateTime.UtcNow;

        if (BlockchainParent == null && IsBellOn && heightTip > HeightTip && OperatingSystem.IsWindows())
          MessageBeep(0);
      }

      HashTip = hashTip;
      HeightTip = heightTip;

      if (BlockchainParent != null)
        BrushTip = Good.CreateBrushPair(hashTip);
    }

    CountPollsChase += 1;

    if (CountPollsChase == COUNT_POLLS_CHASE)
    {
      TimeStartChase = DateTime.UtcNow;
      CountPollsChase = 0;
    }
  }

  void PlaceTXPool(JsonElement tXPool, IEnumerable<Block> blocksNew)
  {
    if (IsPlaced)
      BlocksTakingTXs.AddRange(blocksNew);

    Dictionary<string, JsonElement> tXsWithoutChip = tXPool.EnumerateArray()
      .ToDictionary(tXJSON => tXJSON.GetProperty("hash").GetString());

    List<Chip> chipsLeaving = [];

    foreach (Chip chip in TXPool.ToList())
      if (tXsWithoutChip.Remove(chip.Hash) || chip.IsFlying)
        continue;
      else if (chip.IsExploding)
        TXPool.Remove(chip);
      else
        chipsLeaving.Add(chip);

    foreach (JsonElement tXJSON in tXsWithoutChip.Values)
    {
      Chip chip = new(tXJSON);

      if (chip.IPPeerRelaying != null)
        Move(chip, chip.IPPeerRelaying, TXPool, TXPool.Count);
      else
        TXPool.Add(chip);
    }

    long feeMax = TXPool.Select(chip => chip.Fee).DefaultIfEmpty().Max();

    foreach (Chip chip in TXPool)
      chip.FeeRelative = feeMax == 0 ? 1 : (double)chip.Fee / feeMax;

    if (IsDepartingTXs || BlocksTakingTXs.Any(block => block.IsFlying))
      return;

    if (chipsLeaving.Count > 0)
      _ = DepartTXs(chipsLeaving, [.. BlocksTakingTXs]);

    BlocksTakingTXs.Clear();
  }

  async Task DepartTXs(List<Chip> chipsLeaving, List<Block> blocks)
  {
    IsDepartingTXs = true;

    Dictionary<string, Block> blocksTX = [];

    foreach (Block block in blocks)
      foreach (JsonElement tXJSON in await LoadTXsBlock(Name, block.Hash) ?? [])
        blocksTX[tXJSON.GetProperty("hash").GetString()] = block;

    foreach (Chip chip in chipsLeaving)
      if (blocksTX.TryGetValue(chip.Hash, out Block block))
        Send(chip, TXPool, block);
      else
        chip.IsExploding = true;

    IsDepartingTXs = false;
  }

  async Task VisitMiner(Block candidate)
  {
    if (!IsPlaced)
      return;

    foreach (Chip chip in (await LoadChipsBlock(candidate)).Where(chip => !chip.IsFlying))
    {
      chip.IsFlying = true;
      Flights.Add(new Chip(chip) { Origin = chip, Chain = this, IsFlying = true });
    }
  }

  async Task FeedPrinter(Block block)
  {
    List<Chip> chips = await LoadChipsBlock(block);

    foreach (Chip chip in chips)
      Send(chip, TXPool, block);

    await Task.WhenAll(chips.Select(chip => chip.Arrival.Task).Append(block.Arrival.Task));
  }

  async Task<List<Chip>> LoadChipsBlock(Block block)
  {
    HashSet<string> hashesTX = [.. (await LoadTXsBlock(Name, block.Hash) ?? []).Select(tXJSON => tXJSON.GetProperty("hash").GetString())];

    return [.. TXPool.Where(chip => hashesTX.Contains(chip.Hash) && !chip.IsExploding)];
  }

  void Send(Chip chip, ObservableCollection<Chip> origin, Block destination)
  {
    origin.Remove(chip);
    chip.Origin = origin;
    chip.Destination = destination;
    chip.Chain = this;
    chip.IsFlying = true;
    Flights.Add(chip);
  }

  void PlaceBlocks(JsonElement headers, ObservableCollection<Block> blocks, Action<Block, int> insert)
  {
    List<JsonElement> blocksJSON = headers.EnumerateArray().Reverse().ToList();
    HashSet<string> hashesBlock = blocksJSON.Select(blockJSON => blockJSON.GetProperty("hash").GetString()).ToHashSet();

    foreach (Block block in blocks.Where(block => !hashesBlock.Contains(block.Hash)).ToList())
      blocks.Remove(block);

    int indexInsert = 0;

    foreach (JsonElement blockJSON in blocksJSON)
    {
      string hash = blockJSON.GetProperty("hash").GetString();
      int indexBlock = blocks.ToList().FindIndex(block => block.Hash == hash);

      if (indexBlock < 0)
      {
        indexBlock = indexInsert;
        insert(new Block(blockJSON, Name, BlockchainParent != null), indexBlock);
      }

      indexInsert = indexBlock + 1;
    }
  }

  void ReleaseMiniature(Block block, int index)
  {
    Block miniature = BlocksMinedAwaitingAnchor.FirstOrDefault(blockAwaiting => blockAwaiting.Hash == block.Hash);

    if (miniature != null)
    {
      BlocksMinedAwaitingAnchor.Remove(miniature);
      Move(block, BlocksMinedAwaitingAnchor, Blocks, index);
    }
    else if (BlockchainParent == null)
      Move(block, Network, Blocks, index);
    else if (Network.GetIPsParts(block.Hash) is List<string> iPsParts)
      Move(block, iPsParts, Blocks, index);
    else
      Blocks.Insert(index, block);

    if (BlockchainParent != null && block.IsFlying)
      block.Departure = FeedPrinter(block);
  }

  void PurgeBlocks(JsonElement hashesRejected)
  {
    foreach ((string hash, List<string> iPsParts) in Network.GetBlocksRejected())
      Purge(hash, iPsParts, Network);

    foreach (string hash in hashesRejected.EnumerateArray().Select(hashJSON => hashJSON.GetString()))
      Purge(hash, Network.GetIPsParts(hash), this);
  }

  void Purge(string hash, List<string> iPsParts, object rejecter)
  {
    if (!HashesBlockPurged.Add(hash) || !IsPlaced)
      return;

    Flights.Add(new Block(hash) { Origin = iPsParts, Destination = rejecter, Chain = this, IsFlying = true });
  }

  void PlaceAnchors(JsonElement anchorsJSON, Dictionary<string, (Anchor Anchor, ObservableCollection<Anchor> Place)> placesAnchor)
  {
    foreach (JsonElement anchorJSON in anchorsJSON.EnumerateArray())
    {
      string hash = anchorJSON.GetProperty("hash").GetString();

      Anchor anchor;
      ObservableCollection<Anchor> place;

      if (placesAnchor.Remove(hash, out (Anchor Anchor, ObservableCollection<Anchor> Place) placeAnchor))
        (anchor, place) = placeAnchor;
      else
        (anchor, place) = (new Anchor(anchorJSON), null);

      if (anchor.IsFlying)
        continue;

      bool isSentBefore = anchor.IsSent;

      anchor.Update(anchorJSON);

      if (anchor.IsSent && !isSentBefore && place == AnchorTXsUnconfirmed)
        SendCopy(anchor);

      Block blockConfirmed = anchor.HeightConfirmed == 0 ? null : Blocks.FirstOrDefault(block => block.Height == anchor.HeightConfirmed);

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

      Move(anchor, place, destination, destination.Count);
    }

    foreach ((Anchor anchor, ObservableCollection<Anchor> place) in placesAnchor.Values)
      place.Remove(anchor);
  }

  void ShowTXsSent()
  {
    foreach ((string hash, List<string> iPsPeers) in Network.TakeTXsSentNew(hashTX => !AnchorTXsUnconfirmed.Any(anchorPlaced => anchorPlaced.Hash == hashTX && anchorPlaced.IsFlying)))
    {
      Anchor anchor = AnchorTXsUnconfirmed.FirstOrDefault(anchorPlaced => anchorPlaced.Hash == hash);
      Good copy = Flights.FirstOrDefault(good => good.Origin == (anchor ?? (object)Tank) && good.Destination == null);

      if (copy != null)
        copy.Destination = iPsPeers;
      else if (IsPlaced)
        Flights.Add(new Good { BrushPair = anchor?.BrushPair, Destination = iPsPeers, Chain = this });
    }
  }

  void PlaceOutputsAnchored(JsonElement anchorer)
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
      Anchor anchor = AnchorTXsUnconfirmed.Concat(Blocks.SelectMany(block => block.Anchors)).First(anchorPlaced => anchorPlaced.Hash == hash);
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

    AnchorerBitcoin anchorerBitcoin = (AnchorerBitcoin)Tank;

    anchorerBitcoin.FundsUnconfirmed = fundsUnconfirmed;
    anchorerBitcoin.ValueAnchored = valueAnchored;
    anchorerBitcoin.FeesAnchors = feesAnchors;

    if (!outputsAnchored.Select(chip => (chip.Hash, chip.Index, chip.Category)).SequenceEqual(anchorerBitcoin.OutputsAnchored.Select(chip => (chip.Hash, chip.Index, chip.Category))))
    {
      anchorerBitcoin.OutputsAnchored.Clear();
      outputsAnchored.ForEach(anchorerBitcoin.OutputsAnchored.Add);
    }
  }

  void PlaceChips(JsonElement snapshotState)
  {
    if (Tank.Funds == null || Blocks.Count == 0 || Blocks[^1].IsFlying)
      return;

    foreach (Chip chip in Tank.Chips.Where(chip => chip.IsExploding && !chip.IsFlying).ToList())
      Tank.Chips.Remove(chip);

    HashSet<(string, int)> outputsConsumed = [];
    IEnumerable<Chip> chipsSnapshot;

    if (snapshotState.TryGetProperty("anchorer", out JsonElement anchorer))
    {
      outputsConsumed = anchorer.GetProperty("anchors").EnumerateArray()
        .SelectMany(anchorJSON => anchorJSON.GetProperty("inputs").EnumerateArray())
        .Select(inputJSON => (inputJSON.GetProperty("tXIDOutput").GetString(), inputJSON.GetProperty("indexOutput").GetInt32()))
        .ToHashSet();

      chipsSnapshot = anchorer.GetProperty("chipsOutputSpendable").EnumerateArray().Select(outputJSON => new Chip(outputJSON, Name, isPaired: false) { Category = "funds" });
    }
    else
      chipsSnapshot = snapshotState.GetProperty("miner").GetProperty("accountsRevenue").EnumerateArray()
        .SelectMany(accountJSON => accountJSON.GetProperty("credits").EnumerateArray())
        .Select(creditJSON => new Chip(creditJSON, Name, isPaired: true));

    Dictionary<(string, int), Chip> chipsWithoutPlace = chipsSnapshot.ToDictionary(chip => (chip.Hash, chip.Index));

    foreach (Chip chip in Tank.Chips.ToList())
    {
      if (chipsWithoutPlace.Remove((chip.Hash, chip.Index)) || chip.IsFlying || chip.IsExploding)
        continue;

      if (outputsConsumed.Contains((chip.Hash, chip.Index)))
        Send(chip, Tank.Chips, null);
      else
        chip.IsExploding = true;
    }

    foreach (Chip chip in chipsWithoutPlace.Values)
      Move(chip, Blocks.FirstOrDefault(block => block.Hash == chip.HashBlock) ?? Blocks[^1], Tank.Chips, Tank.Chips.Count);
  }

  static async Task<List<JsonElement>> LoadTXsBlock(string nameBlockchain, string hashBlock)
  {
    try
    {
      JsonElement tXsJSON = await Node.SendRequest("getTXsBlock", new Dictionary<string, object>
      {
        ["blockchain"] = nameBlockchain,
        ["hash"] = hashBlock
      });

      if (tXsJSON.ValueKind == JsonValueKind.Array)
        return tXsJSON.EnumerateArray().ToList();
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or RPCException)
    { }

    return null;
  }

  void Move<T>(T good, object origin, ObservableCollection<T> destination, int index) where T : Good
  {
    (origin as ObservableCollection<T>)?.Remove(good);
    good.Origin = origin;
    good.Chain = this;
    good.IsFlying = IsPlaced;
    destination.Insert(index, good);

    if (IsPlaced)
      Flights.Add(good);
  }

  [DllImport("user32.dll")]
  static extern bool MessageBeep(uint type);

  public void SendCopy(object origin)
  {
    Flights.Add(new Good { Origin = origin, BrushPair = (origin as Good)?.BrushPair, Chain = this });
  }

  public void Land(Good good)
  {
    Flights.Remove(good);

    if (good is Anchor { IsSent: true, Origin: null } && AnchorTXsUnconfirmed.Contains(good))
      SendCopy(good);

    if (good.Origin is Chip chip && TXPool.Contains(chip))
      chip.IsFlying = false;

    good.IsFlying = false;
    good.Origin = null;
    good.Arrival.TrySetResult();
  }
}
