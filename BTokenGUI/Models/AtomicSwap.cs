using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BTokenGUI.Models;

public partial class AtomicSwap : ObservableObject
{
  public enum StateAtomicSwap { Open, Reserved, Paid, AwaitingRefund, Released, Refunded }

  public string ID { get; }

  public long Value { get; }

  public long AmountBitcoin { get; }

  public int HeightCreated { get; }

  public bool IsSale { get; }

  public bool IsPurchase { get; private set; }

  public bool IsReleased { get; private set; }

  public bool IsRefunded { get; private set; }

  public Blockchain.Block BlockFinishing { get; private set; }

  [ObservableProperty]
  public partial StateAtomicSwap? State { get; private set; }

  [ObservableProperty]
  public partial int? HeightRefundShown { get; private set; }

  [ObservableProperty]
  public partial int? HeightBitcoinReservation { get; private set; }

  [ObservableProperty]
  public partial int? HeightBitcoinDeadline { get; private set; }

  [ObservableProperty]
  public partial int? Countdown { get; private set; }

  [ObservableProperty]
  public partial string EventNext { get; private set; }

  [ObservableProperty]
  public partial bool IsReservationExpired { get; private set; }

  JsonElement Listed;
  bool WasUnfinished;


  public AtomicSwap(JsonElement listed, bool isSale)
  {
    ID = listed.GetProperty("iDAtomicSwap").GetString();
    Value = listed.GetProperty("value").GetInt64();
    AmountBitcoin = listed.GetProperty("amountBitcoin").GetInt64();
    HeightCreated = listed.GetProperty("heightCreated").GetInt32();
    IsSale = isSale;
  }

  internal void Update(JsonElement listed, bool isPurchase)
  {
    Listed = listed;
    IsPurchase = isPurchase;
    IsReleased = listed.GetProperty("isReleased").GetBoolean();
    IsRefunded = listed.GetProperty("isRefunded").GetBoolean();
  }

  internal void Finish(Blockchain.Block block)
  {
    if ((IsReleased || IsRefunded) && WasUnfinished && BlockFinishing is null or { IsRolledBack: true })
      BlockFinishing = block;
  }

  internal void Show(ObservableCollection<Blockchain.Block> blocksBitcoin, ObservableCollection<Blockchain.Block> blocksBToken)
  {
    int heightBitcoin = blocksBitcoin.Last(block => !block.IsFlying).Height;
    int heightBToken = blocksBToken.Last(block => !block.IsFlying).Height;
    int? heightBitcoinPayment = GetHeightListed("heightBitcoinPayment");

    if (HeightCreated > heightBToken)
      return;

    if (!IsReleased && !IsRefunded)
      WasUnfinished = true;

    if ((IsReleased || IsRefunded) && (!WasUnfinished || BlockFinishing is { IsFlying: false }))
    {
      State = IsReleased ? StateAtomicSwap.Released : StateAtomicSwap.Refunded;
      HeightRefundShown = null;
    }
    else if (!blocksBitcoin[^1].IsFlying)
    {
      int? heightBitcoinReservation = GetHeightListed("heightBitcoinReservation");

      if (heightBitcoinReservation > heightBitcoin || heightBitcoinPayment > heightBitcoin)
        return;

      if (heightBitcoinReservation != null || heightBitcoinPayment == null && HeightBitcoinDeadline > heightBitcoin)
      {
        HeightBitcoinReservation = heightBitcoinReservation;
        HeightBitcoinDeadline = GetHeightListed("heightBitcoinDeadline");
      }

      State = heightBitcoinPayment != null ? StateAtomicSwap.Paid
        : heightBitcoinReservation != null ? StateAtomicSwap.Reserved
        : Listed.GetProperty("isOpen").GetBoolean() ? StateAtomicSwap.Open
        : StateAtomicSwap.AwaitingRefund;
      HeightRefundShown = State == StateAtomicSwap.Paid ? null : GetHeightListed("heightRefund") ?? HeightRefundShown;
    }

    Countdown = State switch
    {
      StateAtomicSwap.Reserved => HeightBitcoinDeadline - heightBitcoin,
      StateAtomicSwap.Paid => HeightBitcoinDeadline - heightBitcoinPayment,
      _ => HeightRefundShown - heightBToken
    };
    EventNext = State switch
    {
      StateAtomicSwap.Open => $"waiting for a reservation\nuntil BToken block {HeightRefundShown}",
      StateAtomicSwap.Reserved => $"waiting for the buyer's payment\nuntil Bitcoin block {HeightBitcoinDeadline}",
      StateAtomicSwap.Paid => $"waiting for the release\nwith BToken block {heightBToken + 1}",
      StateAtomicSwap.AwaitingRefund => $"waiting for the refund\nwith BToken block {HeightRefundShown}",
      _ => null
    };
    IsReservationExpired = HeightBitcoinReservation != null && State is StateAtomicSwap.Open or StateAtomicSwap.AwaitingRefund or StateAtomicSwap.Refunded;
  }

  int? GetHeightListed(string name)
  {
    return Listed.TryGetProperty(name, out JsonElement height) ? height.GetInt32() : null;
  }
}
