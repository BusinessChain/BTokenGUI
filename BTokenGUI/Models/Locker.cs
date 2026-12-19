using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BTokenGUI.Models;

public partial class Locker : ObservableObject
{
  public List<AtomicSwap> AtomicSwaps { get; private set; } = [];

  [ObservableProperty]
  public partial AtomicSwap AtomicSwapShown { get; set; }

  Blockchain BlockchainBitcoin;
  Blockchain BlockchainBToken;
  Wallet Wallet;
  List<AtomicSwap> AtomicSwapsLanded = [];
  AtomicSwap AtomicSwapChosen;


  public Locker(Blockchain blockchainBitcoin, Blockchain blockchainBToken, Wallet wallet)
  {
    BlockchainBitcoin = blockchainBitcoin;
    BlockchainBToken = blockchainBToken;
    Wallet = wallet;
    BlockchainBitcoin.Locker = this;
    BlockchainBToken.Locker = this;
  }

  internal void Update(JsonElement atomicSwapsJSON)
  {
    List<AtomicSwap> atomicSwaps = [];

    foreach (JsonElement atomicSwapJSON in atomicSwapsJSON.ValueKind == JsonValueKind.Array ? atomicSwapsJSON.EnumerateArray().ToList() : [])
    {
      bool isSale = Wallet.OwnsAddress(atomicSwapJSON.GetProperty("address").GetString());
      bool isPurchase = atomicSwapJSON.TryGetProperty("addressReceive", out JsonElement addressReceive) && Wallet.OwnsAddress(addressReceive.GetString());

      if (!isSale && !isPurchase)
        continue;

      string iD = atomicSwapJSON.GetProperty("iDAtomicSwap").GetString();
      int heightCreated = atomicSwapJSON.GetProperty("heightCreated").GetInt32();
      AtomicSwap atomicSwap = AtomicSwaps.FirstOrDefault(atomicSwapListed => atomicSwapListed.ID == iD && atomicSwapListed.HeightCreated == heightCreated) ?? new(atomicSwapJSON, isSale);

      atomicSwap.Update(atomicSwapJSON, isPurchase);
      atomicSwaps.Add(atomicSwap);
    }

    AtomicSwaps = [.. atomicSwaps.OrderBy(atomicSwap => atomicSwap.HeightCreated)];
  }

  internal void Show()
  {
    if (BlockchainBitcoin.Blocks.All(block => block.IsFlying) || BlockchainBToken.Blocks.All(block => block.IsFlying))
      return;

    AtomicSwaps.ForEach(atomicSwap => atomicSwap.Show(BlockchainBitcoin.Blocks, BlockchainBToken.Blocks));
    AtomicSwapsLanded = [.. AtomicSwaps.Where(atomicSwap => atomicSwap.State != null)];

    if (!AtomicSwapsLanded.Contains(AtomicSwapChosen))
      AtomicSwapChosen = null;

    AtomicSwapShown = AtomicSwapChosen ?? AtomicSwapsLanded.LastOrDefault();
    ShiftAtomicSwapCommand.NotifyCanExecuteChanged();
  }

  [RelayCommand(CanExecute = nameof(CanShiftAtomicSwap))]
  void ShiftAtomicSwap(int step)
  {
    AtomicSwapShown = AtomicSwapsLanded[AtomicSwapsLanded.IndexOf(AtomicSwapShown) + step];
    AtomicSwapChosen = AtomicSwapShown == AtomicSwapsLanded[^1] ? null : AtomicSwapShown;
    ShiftAtomicSwapCommand.NotifyCanExecuteChanged();
  }

  bool CanShiftAtomicSwap(int step)
  {
    int index = AtomicSwapsLanded.IndexOf(AtomicSwapShown) + step;

    return index >= 0 && index < AtomicSwapsLanded.Count;
  }
}
