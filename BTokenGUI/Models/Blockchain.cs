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
  public ObservableCollection<Block> BlocksAwaitingInsertion { get; } = [];
  [ObservableProperty]
  public partial List<Block> HeadersTree { get; set; } = [];
  [ObservableProperty]
  public partial List<GroupBlocks> GroupsBlockAwaitingInsertion { get; set; } = [];
  public ObservableCollection<Neutron> TXPool { get; } = [];
  public Tank Tank { get; }
  public Network Network { get; set; }
  public Locker Locker { get; set; }
  [ObservableProperty]
  public partial bool IsPlaced { get; set; }
  [ObservableProperty]
  public partial bool IsFormTXPoolOpen { get; set; }
  [ObservableProperty]
  public partial bool IsFormRailOpen { get; set; }
  [ObservableProperty]
  public partial bool IsFormCanisterBlocksAwaitingInsertionOpen { get; set; }
  [ObservableProperty]
  public partial bool IsBellOn { get; set; } = LoadIsBellOn();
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
  JsonElement SnapshotState;
  static readonly string PathBell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BToken", "GUI", "mining");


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
  void OpenFormCanisterBlocksAwaitingInsertion()
  {
    IsFormCanisterBlocksAwaitingInsertionOpen = true;
  }

  [RelayCommand]
  void CloseFormCanisterBlocksAwaitingInsertion()
  {
    IsFormCanisterBlocksAwaitingInsertionOpen = false;
  }

  static bool LoadIsBellOn()
  {
    if (!File.Exists(PathBell))
      return true;

    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(PathBell));

    return !document.RootElement.TryGetProperty("isBell", out JsonElement isBell) || isBell.GetBoolean();
  }

  partial void OnIsBellOnChanged(bool value)
  {
    Directory.CreateDirectory(Path.GetDirectoryName(PathBell));
    File.WriteAllText(PathBell, JsonSerializer.Serialize(new Dictionary<string, bool> { ["isBell"] = value }));
  }

  public void Update(JsonElement snapshotState)
  {
    SnapshotState = snapshotState;

    AnchorerBitcoin anchorerBitcoin = Tank as AnchorerBitcoin;
    Dictionary<string, (Anchor Anchor, ObservableCollection<Anchor> Place)> placesAnchor = anchorerBitcoin?.FindPlacesAnchor();

    HashSet<string> hashesBlockPlaced = Blocks.Select(block => block.Hash).ToHashSet();

    JsonElement tip = snapshotState.GetProperty("tip");

    PlaceBlocks(snapshotState.GetProperty("headers"), Blocks, ReleaseMiniature);

    if (BlockchainParent != null)
    {
      PurgeBlocks(snapshotState.GetProperty("blocksRejected"));

      ShowBlocksServed();

      foreach ((string hash, List<string> iPsPeers) in Network.TakeTXsSentNew(hashTX => !TXPool.Any(neutron => neutron.Hash == hashTX && neutron.IsFlying)))
        if (IsPlaced)
          Flights.Add(new Good { BrushPair = Good.CreateBrushPair(hash), Destination = iPsPeers, Chain = this });
    }

    UpdateHeadersTree(snapshotState);

    int indexForging = 0;

    PlaceBlocks(snapshotState.GetProperty("blocksAwaitingInsertion"), BlocksAwaitingInsertion, (block, index) =>
    {
      if (block.Kind == "mined")
      {
        block.IndexForging = indexForging++;
        Move(block, null, BlocksAwaitingInsertion, index);
        _ = VisitMiner(block);
      }
      else if (BlockchainParent != null && Flights.OfType<Block>().FirstOrDefault(blockFlying => blockFlying.IsRolledBack && blockFlying.Hash == block.Hash) is Block blockRolledBack)
        Move(block, blockRolledBack, BlocksAwaitingInsertion, index);
      else
        BlocksAwaitingInsertion.Insert(index, block);
    });

    UpdateGroupsBlockAwaitingInsertion(snapshotState);
    PlaceChips(snapshotState);

    if (snapshotState.TryGetProperty("anchorer", out JsonElement anchorer))
    {
      anchorerBitcoin.PlaceAnchors(anchorer.GetProperty("anchors"), placesAnchor, tip.GetProperty("height").GetInt32());
      anchorerBitcoin.PlaceOutputsAnchored(anchorer);
      anchorerBitcoin.ShowTXsSent();
    }

    if (BlockchainParent == null)
      PlaceAnchorsForeign(snapshotState);

    if (snapshotState.TryGetProperty("tXPool", out JsonElement tXPool))
      PlaceTXPool(tXPool, Blocks.Where(block => !hashesBlockPlaced.Contains(block.Hash)));

    UpdateLights(tip.GetProperty("hash").GetString(), tip.GetProperty("height").GetInt32());
  }

  void ShowBlocksServed()
  {
    foreach ((string hash, List<string> iPsPeers) in Network.TakeBlocksServedNew(hashBlock => Blocks.Any(block => block.Hash == hashBlock) && !Flights.Any(good => good.Hash == hashBlock)))
      if (IsPlaced)
        Flights.Add(new Good { BrushPair = Good.CreateBrushPair(hash), Destination = iPsPeers, Chain = this });
  }

  internal async Task<Task> ReplayTransition(JsonElement transition, JsonElement snapshotState, Task landingEarlier)
  {
    string kind = transition.GetProperty("kind").GetString();
    List<string> hashes = [.. transition.GetProperty("hashes").EnumerateArray().Select(hashJSON => hashJSON.GetString())];
    ObservableCollection<Anchor> anchorTXsUnconfirmed = (Tank as AnchorerBitcoin)?.AnchorTXsUnconfirmed;
    List<Good> goods = [];

    if (kind is not ("tXsReturned" or "anchorConfirmationLost"))
      await landingEarlier;

    switch (kind)
    {
      case "blockRolledBack":
        if (Blocks.FirstOrDefault(block => block.Hash == hashes[0]) is Block blockRolledBack)
        {
          RollBack(blockRolledBack);
          goods.Add(blockRolledBack);

          if (BlockchainParent != null)
            InsertBlocks(snapshotState.GetProperty("blocksAwaitingInsertion"), BlocksAwaitingInsertion, (block, index) => Move(block, blockRolledBack, BlocksAwaitingInsertion, index), hash => hash == blockRolledBack.Hash);
        }
        break;

      case "tXsReturned":
        if (Flights.OfType<Block>().LastOrDefault(block => block.IsRolledBack && block.Chain == this) is Block blockRipped)
          foreach (Neutron neutron in snapshotState.GetProperty("tXPool").EnumerateArray().Select(tXJSON => new Neutron(tXJSON)).Where(neutron => hashes.Contains(neutron.Hash) && TXPool.All(neutronPooled => neutronPooled.Hash != neutron.Hash)))
          {
            Move(neutron, blockRipped, TXPool, TXPool.Count);
            goods.Add(neutron);
          }
        break;

      case "anchorConfirmationLost":
        if (Blocks.Concat(Flights.OfType<Block>()).FirstOrDefault(block => block.Anchors.Any(anchor => anchor.Hash == hashes[0])) is Block blockConfirming)
        {
          Anchor anchorReturning = blockConfirming.Anchors.First(anchor => anchor.Hash == hashes[0]);

          if (anchorReturning.IsFlying)
            await anchorReturning.Landing.Task;

          if (Blocks.Contains(blockConfirming))
          {
            await landingEarlier;
            RollBack(blockConfirming);
            goods.Add(blockConfirming);
          }

          await blockConfirming.Arrival.Task;

          blockConfirming.Anchors.Remove(anchorReturning);
          Move(anchorReturning, blockConfirming, anchorTXsUnconfirmed, anchorTXsUnconfirmed.Count);
          goods.Add(anchorReturning);
        }
        break;

      case "anchorDeleted":
        anchorTXsUnconfirmed.Remove(anchorTXsUnconfirmed.FirstOrDefault(anchor => anchor.Hash == hashes[0]));
        break;

      case "blockInserted":
        InsertBlocks(snapshotState.GetProperty("headers"), Blocks, ReleaseMiniature, hash => hash == hashes[0]);

        if (Blocks.FirstOrDefault(block => block.Hash == hashes[0]) is Block blockInserted)
        {
          goods.Add(blockInserted);

          if (snapshotState.TryGetProperty("anchorer", out JsonElement anchorer))
            foreach (Anchor anchor in anchorTXsUnconfirmed.Where(anchor => anchor.LockTime < blockInserted.Height && !anchorer.GetProperty("anchors").EnumerateArray()
              .Any(anchorJSON => anchorJSON.GetProperty("hash").GetString() == anchor.Hash && anchorJSON.GetProperty("heightConfirmed").GetInt32() == blockInserted.Height)))
            {
              anchor.IsMissed = true;
              anchor.UpdateReasonForNotGlowing(null);
            }
        }
        break;
    }

    return Task.WhenAll(goods.Where(good => good.IsFlying).Select(good => good.Landing.Task));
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

  void UpdateHeadersTree(JsonElement snapshotState)
  {
    int heightBlockStoredOldest = snapshotState.GetProperty("heightBlockStoredOldest").GetInt32();
    Dictionary<string, Block> headersTree = [];

    foreach (JsonElement headerJSON in snapshotState.GetProperty("headers").EnumerateArray().Reverse().Concat(snapshotState.GetProperty("headersTree").EnumerateArray()))
    {
      Block header = new(headerJSON, Name, BlockchainParent != null)
      {
        BlockPrevious = headersTree.GetValueOrDefault(headerJSON.GetProperty("hashPrevious").GetString()),
        HasBody = headerJSON.TryGetProperty("queued", out JsonElement queued) ? queued.GetBoolean() : headerJSON.GetProperty("height").GetInt32() >= heightBlockStoredOldest,
        Kind = queued.ValueKind == JsonValueKind.True ? "queued" : null
      };

      headersTree[header.Hash] = header;
    }

    HeadersTree = [.. headersTree.Values];
  }

  void UpdateGroupsBlockAwaitingInsertion(JsonElement snapshotState)
  {
    ILookup<bool, Block> blocksAwaitingByIsQueued = snapshotState.GetProperty("blocksAwaitingInsertion").EnumerateArray()
      .Select(blockJSON => new Block(blockJSON, Name, BlockchainParent != null))
      .ToLookup(block => block.Kind == "queued");
    List<GroupBlocks> groups = [new("Main chain queue", [.. blocksAwaitingByIsQueued[true]])];

    for (int i = 1; i < HeadersTree.Count; i++)
    {
      if (HeadersTree[i].BlockPrevious != HeadersTree[i - 1])
        groups.Add(new($"Fork queue branching off at height {HeadersTree[i].Height - 1}", []));

      if (groups.Count > 1 && HeadersTree[i].HasBody)
        groups[^1].Blocks.Add(HeadersTree[i]);
    }

    groups.Add(new("Blocks awaiting their anchor", [.. blocksAwaitingByIsQueued[false]]));
    groups.RemoveAll(group => group.Blocks.Count == 0);

    Func<List<GroupBlocks>, IEnumerable<string>> listHeadingsAndHashes = groupsListed => groupsListed.SelectMany(group => group.Blocks.Select(block => block.Hash).Prepend(group.Heading));

    if (!listHeadingsAndHashes(groups).SequenceEqual(listHeadingsAndHashes(GroupsBlockAwaitingInsertion)))
      GroupsBlockAwaitingInsertion = groups;
  }

  void PlaceTXPool(JsonElement tXPool, IEnumerable<Block> blocksNew)
  {
    if (IsPlaced)
      BlocksTakingTXs.AddRange(blocksNew);

    Dictionary<string, JsonElement> tXsWithoutNeutron = tXPool.EnumerateArray()
      .ToDictionary(tXJSON => tXJSON.GetProperty("hash").GetString());

    List<Neutron> neutronsLeaving = [];
    List<Block> blocksRipped = [.. Flights.OfType<Block>().Where(block => block.HashesTX != null)];

    foreach (Neutron neutron in TXPool.ToList())
      if (tXsWithoutNeutron.Remove(neutron.Hash) || neutron.IsFlying)
        continue;
      else if (neutron.IsExploding || !IsPlaced)
        TXPool.Remove(neutron);
      else
        neutronsLeaving.Add(neutron);

    foreach (JsonElement tXJSON in tXsWithoutNeutron.Values)
    {
      Neutron neutron = new(tXJSON);

      if (neutron.IPPeerRelaying != null)
        Move(neutron, neutron.IPPeerRelaying, TXPool, TXPool.Count);
      else if (blocksRipped.FirstOrDefault(block => block.HashesTX.IsCompletedSuccessfully && block.HashesTX.Result.Contains(neutron.Hash)) is Block blockRipped)
        Move(neutron, blockRipped, TXPool, TXPool.Count);
      else if (blocksRipped.Any(block => !block.HashesTX.IsCompleted))
        continue;
      else if (Tank is TankBToken tankBToken && tankBToken.HashesPayment.Contains(neutron.Hash))
        Move(neutron, Tank, TXPool, TXPool.Count);
      else
        TXPool.Add(neutron);
    }

    long feeMax = TXPool.Select(neutron => neutron.Fee).DefaultIfEmpty().Max();

    foreach (Neutron neutron in TXPool)
      neutron.FeeRelative = feeMax == 0 ? 1 : (double)neutron.Fee / feeMax;

    if (IsDepartingTXs || BlocksTakingTXs.Any(block => Flights.Any(good => good.Hash == block.Hash)))
      return;

    if (neutronsLeaving.Count > 0)
      _ = DepartTXs(neutronsLeaving, [.. BlocksTakingTXs]);

    BlocksTakingTXs.Clear();
  }

  async Task DepartTXs(List<Neutron> neutronsLeaving, List<Block> blocks)
  {
    IsDepartingTXs = true;

    Dictionary<string, Block> blocksTX = [];

    foreach (Block block in blocks)
      foreach (string hashTX in await LoadHashesTXBlock(block.Hash))
        blocksTX[hashTX] = block;

    foreach (Neutron neutron in neutronsLeaving)
      if (blocksTX.TryGetValue(neutron.Hash, out Block block))
        Send(neutron, TXPool, block);
      else
        neutron.IsExploding = true;

    IsDepartingTXs = false;
  }

  async Task VisitMiner(Block candidate)
  {
    if (!IsPlaced)
      return;

    foreach (Neutron neutron in (await LoadNeutronsBlock(candidate)).Where(neutron => !neutron.IsFlying))
    {
      neutron.IsFlying = true;
      Flights.Add(new Neutron(neutron) { Origin = neutron, Chain = this, IsFlying = true });
    }
  }

  async Task FeedPrinter(Block block)
  {
    List<Neutron> neutrons = block.Origin is Block ? [] : await LoadNeutronsBlock(block);

    foreach (Neutron neutron in neutrons)
      Send(neutron, TXPool, block);

    await Task.WhenAll(neutrons.Select(neutron => neutron.Arrival.Task).Append(block.Arrival.Task));

    Block blockAnchoring = BlockchainParent.Blocks.FirstOrDefault(blockParent => blockParent.HashesAnchorWinner.Contains(block.Hash));

    if (blockAnchoring != null && blockAnchoring.IsFlying)
      await blockAnchoring.Landing.Task;

    List<Chip> chipsReleased = [.. Locker.AtomicSwaps
      .Where(atomicSwap => atomicSwap.IsSale && !atomicSwap.IsDeleted && atomicSwap.BlockFinishing == block)
      .Select(atomicSwap => new Chip(atomicSwap, block) { Origin = Locker, Destination = block, Chain = this, IsFlying = true })];

    chipsReleased.ForEach(Flights.Add);

    await Task.WhenAll(chipsReleased.Select(chip => chip.Arrival.Task));
  }

  internal async Task<List<Neutron>> LoadNeutronsBlock(Block block)
  {
    List<string> hashesTX = await LoadHashesTXBlock(block.Hash);

    return [.. TXPool.Where(neutron => hashesTX.Contains(neutron.Hash) && !neutron.IsExploding)];
  }

  async Task<List<string>> LoadHashesTXBlock(string hashBlock)
  {
    return [.. (await LoadTXsBlock(Name, hashBlock) ?? []).Select(tXJSON => tXJSON.GetProperty("hash").GetString())];
  }

  void Send<T>(T good, ObservableCollection<T> origin, object destination) where T : Good
  {
    origin.Remove(good);
    good.Origin = origin;
    good.Destination = destination;
    good.Chain = this;
    good.IsFlying = true;
    Flights.Add(good);
  }

  void PlaceBlocks(JsonElement headers, ObservableCollection<Block> blocks, Action<Block, int> insert)
  {
    HashSet<string> hashesBlock = headers.EnumerateArray().Where(blockJSON => !IsCandidateLost(blockJSON)).Select(blockJSON => blockJSON.GetProperty("hash").GetString()).ToHashSet();

    int heightOldest = headers.EnumerateArray().Select(blockJSON => blockJSON.GetProperty("height").GetInt32()).DefaultIfEmpty(int.MaxValue).Min();

    foreach (Block block in blocks.Where(block => !hashesBlock.Contains(block.Hash)).Reverse().ToList())
      if (blocks == Blocks && block.Height > heightOldest)
        RollBack(block);
      else if (blocks == BlocksAwaitingInsertion && block.Kind == "mined" && IsPlaced && !block.IsExploding)
        block.IsExploding = !block.IsFlying && !BlockchainParent.Blocks[^1].IsFlying;
      else
        blocks.Remove(block);

    InsertBlocks(headers, blocks, insert, hashesBlock.Contains);
  }

  bool IsCandidateLost(JsonElement blockJSON)
  {
    return blockJSON.TryGetProperty("kind", out JsonElement kind) && kind.GetString() == "mined"
      && !((AnchorerBitcoin)BlockchainParent.Tank).AnchorTXsUnconfirmed.Any(anchor => anchor.HashBlockReferenced == blockJSON.GetProperty("hash").GetString() && anchor.LockTime >= BlockchainParent.HeightTip);
  }

  void PlaceAnchorsForeign(JsonElement snapshotState)
  {
    HashSet<string> hashesBlockReferencedOwn = snapshotState.TryGetProperty("anchorer", out JsonElement anchorer)
      ? anchorer.GetProperty("anchors").EnumerateArray().Select(Anchor.GetHashBlockReferenced).ToHashSet()
      : [];

    foreach (Block block in Blocks)
    {
      List<string> hashesForeign = block.HashesAnchorReported.Where(hash => !hashesBlockReferencedOwn.Contains(hash)).ToList();

      foreach (Anchor anchor in block.Anchors.Where(anchor => anchor.IsForeign && !hashesForeign.Contains(anchor.Hash)).ToList())
        block.Anchors.Remove(anchor);

      foreach (string hash in hashesForeign.Where(hash => !block.Anchors.Any(anchor => anchor.IsForeign && anchor.Hash == hash)))
        block.Anchors.Add(new Anchor(hash, block));
    }
  }

  void RollBack(Block block)
  {
    Blocks.Remove(block);
    block.IsRolledBack = true;

    if (IsPlaced)
    {
      block.Origin = Blocks;
      block.Chain = this;
      block.IsFlying = true;

      if (BlockchainParent != null)
        block.HashesTX = LoadHashesTXBlock(block.Hash);

      Flights.Add(block);
    }
  }

  void InsertBlocks(JsonElement headers, ObservableCollection<Block> blocks, Action<Block, int> insert, Func<string, bool> isInserted)
  {
    int indexInsert = 0;

    foreach (JsonElement blockJSON in headers.EnumerateArray().Reverse())
    {
      string hash = blockJSON.GetProperty("hash").GetString();
      int indexBlock = blocks.ToList().FindIndex(block => block.Hash == hash);

      if (indexBlock < 0)
      {
        if (!isInserted(hash))
          continue;

        indexBlock = indexInsert;
        insert(new Block(blockJSON, Name, BlockchainParent != null), indexBlock);
      }

      indexInsert = indexBlock + 1;
    }
  }

  void ReleaseMiniature(Block block, int index)
  {
    Block miniature = BlocksAwaitingInsertion.FirstOrDefault(blockAwaiting => blockAwaiting.Hash == block.Hash);

    if (miniature != null)
    {
      Move(block, miniature.Kind == "mined" ? miniature : BlocksAwaitingInsertion, Blocks, index);
      BlocksAwaitingInsertion.Remove(miniature);
    }
    else if (BlockchainParent == null)
      Move(block, Network, Blocks, index);
    else if (Network.GetIPsParts(block.Hash) is List<string> iPsParts)
      Move(block, iPsParts, Blocks, index);
    else
      Blocks.Insert(index, block);

    if (BlockchainParent != null)
      Locker.AtomicSwaps.ForEach(atomicSwap => atomicSwap.Finish(block));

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

  void PlaceChips(JsonElement snapshotState)
  {
    if (Blocks.Count == 0 || Blocks[^1].IsFlying)
      return;

    Dictionary<(string, int), string> hashesAnchorSpending = [];
    IEnumerable<Chip> chipsSnapshot;

    if (snapshotState.TryGetProperty("anchorer", out JsonElement anchorer))
    {
      hashesAnchorSpending = anchorer.GetProperty("anchors").EnumerateArray()
        .SelectMany(anchorJSON => anchorJSON.GetProperty("inputs").EnumerateArray().Select(inputJSON => (Input: inputJSON, Hash: anchorJSON.GetProperty("hash").GetString())))
        .ToDictionary(input => (input.Input.GetProperty("tXIDOutput").GetString(), input.Input.GetProperty("indexOutput").GetInt32()), input => input.Hash);

      chipsSnapshot = anchorer.GetProperty("chipsOutputSpendable").EnumerateArray().Select(outputJSON => new Chip(outputJSON, Name, isPaired: false) { Category = "funds" });
    }
    else
    {
      JsonElement miner = snapshotState.GetProperty("miner");
      JsonElement accountsRevenue = miner.GetProperty("accountsRevenue");

      if (accountsRevenue.ValueKind != JsonValueKind.Array)
        return;

      chipsSnapshot = accountsRevenue.EnumerateArray()
        .SelectMany(accountJSON => accountJSON.GetProperty("credits").EnumerateArray())
        .Select(creditJSON => new Chip(creditJSON, Name, isPaired: true));
    }

    foreach (Chip chip in Tank.Chips.Where(chip => chip.IsExploding && !chip.IsFlying).ToList())
      Tank.Chips.Remove(chip);

    Dictionary<(string, int), Chip> chipsWithoutPlace = chipsSnapshot.ToDictionary(chip => (chip.Hash, chip.Index));

    foreach (Chip chip in Tank.Chips.ToList())
    {
      if (chipsWithoutPlace.Remove((chip.Hash, chip.Index)) || chip.IsFlying || chip.IsExploding)
        continue;

      if (!IsPlaced)
        Tank.Chips.Remove(chip);
      else if (hashesAnchorSpending.TryGetValue((chip.Hash, chip.Index), out string hashAnchor))
        Send(chip, Tank.Chips, hashAnchor);
      else
        chip.IsExploding = true;
    }

    foreach (Chip chip in chipsWithoutPlace.Values)
      Move(chip, Blocks.FirstOrDefault(block => block.Hash == chip.HashBlock) ?? Blocks[^1], Tank.Chips, Tank.Chips.Count);
  }

  void SendChipsAtomicSwap(Block block)
  {
    foreach (AtomicSwap atomicSwap in Locker.AtomicSwaps)
    {
      if (atomicSwap.IsSale && atomicSwap.HeightCreated == block.Height)
        Flights.Add(new Chip(atomicSwap, block) { Origin = block, Destination = Locker, Chain = this, IsFlying = true });

      if (atomicSwap.IDCustomToken == null && atomicSwap.BlockFinishing == block && (atomicSwap.IsSale && atomicSwap.IsRefunded || atomicSwap.IsPurchase))
        Move(new Chip(atomicSwap, block), block, Tank.Chips, Tank.Chips.Count);
    }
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

  internal void Move<T>(T good, object origin, ObservableCollection<T> destination, int index) where T : Good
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

    if (good is Anchor { AnchorReplaced: Anchor anchorReplaced } anchorReplacing)
    {
      ((AnchorerBitcoin)Tank).AnchorTXsUnconfirmed.Remove(anchorReplaced);
      anchorReplacing.AnchorReplaced = null;
    }

    if (good.Origin is Neutron neutron && TXPool.Contains(neutron))
      neutron.IsFlying = false;

    bool isMined = good.Origin is Block && Blocks.Contains(good);

    good.IsFlying = false;
    good.Origin = null;
    good.Arrival.TrySetResult();
    good.Landing.TrySetResult();

    if (good == Blocks.LastOrDefault())
    {
      PlaceChips(SnapshotState);
      Locker.Show();
    }

    if (BlockchainParent != null && Blocks.Contains(good))
      SendChipsAtomicSwap((Block)good);

    if (isMined)
      Flights.Add(new Block((Block)good) { Origin = good, Destination = Network, Chain = this, IsFlying = true });
    else if (good.Destination is Network)
      ShowBlocksServed();
  }

  public record GroupBlocks(string Heading, List<Block> Blocks);
}
