using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BTokenGUI.Models;

public partial class AtomicSwap : ObservableObject
{
  public enum StateAtomicSwap { Open, Reserved, Paid, AwaitingRefund, Released, Refunded, Deleted }

  public string ID { get; }

  public long Value { get; }

  public string IDCustomToken { get; }

  public long AmountBitcoin { get; }

  public int HeightCreated { get; }

  public int CountBlocksReservationExpires { get; }

  public string Address { get; }

  public string AddressReceive { get; internal set; }

  public bool IsSale { get; }

  public IBrush BrushPair { get; }

  public bool IsPurchase { get; private set; }

  public bool IsReservationSent { get; internal set; }

  public bool IsPaymentSent { get; internal set; }

  public bool IsPaymentCancelled { get; private set; }

  public bool IsReleased { get; private set; }

  public bool IsRefunded { get; private set; }

  public bool IsDeleted { get; private set; }

  public Blockchain.Block BlockFinishing { get; private set; }

  [ObservableProperty]
  public partial string TextValue { get; private set; }

  [ObservableProperty]
  public partial Logos.Logo Logo { get; private set; }

  [ObservableProperty]
  public partial bool IsPaid { get; private set; }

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

  [ObservableProperty]
  public partial string StatePurchase { get; private set; }

  [ObservableProperty]
  public partial bool IsPayable { get; private set; }

  [ObservableProperty]
  public partial decimal? FeeMax { get; set; }

  [ObservableProperty]
  public partial string ErrorPurchase { get; set; }

  JsonElement Listed;
  bool WasUnfinished;


  public AtomicSwap(JsonElement listed, bool isSale)
  {
    ID = listed.GetProperty("iDAtomicSwap").GetString();
    Value = listed.GetProperty("value").GetInt64();
    IDCustomToken = listed.TryGetProperty("iDCustomToken", out JsonElement iDCustomToken) ? iDCustomToken.GetString() : null;
    AmountBitcoin = listed.GetProperty("amountBitcoin").GetInt64();
    HeightCreated = listed.GetProperty("heightCreated").GetInt32();
    CountBlocksReservationExpires = listed.GetProperty("countBlocksReservationExpires").GetInt32();
    Address = listed.GetProperty("address").GetString();
    IsSale = isSale;
    BrushPair = Blockchain.Good.CreateBrushPair(ID);
  }

  internal void Update(JsonElement listed, bool isPurchase, Logos logos)
  {
    Listed = listed;
    IsPurchase = isPurchase;
    IsPaymentSent = listed.GetProperty("isPaymentSent").GetBoolean();
    IsPaymentCancelled = listed.GetProperty("isPaymentCancelled").GetBoolean();
    IsPaid = listed.GetProperty("isPaid").GetBoolean();
    IsReleased = listed.GetProperty("isReleased").GetBoolean();
    IsRefunded = listed.GetProperty("isRefunded").GetBoolean();
    IsDeleted = listed.GetProperty("isDeleted").GetBoolean();

    if (IDCustomToken == null)
      TextValue = $"{Locker.FormatCoins(Value)} BTK";
    else
      TextValue = $"{Value} {(listed.TryGetProperty("name", out JsonElement name) ? name.GetString() : IDCustomToken)}";

    if (listed.TryGetProperty("hashContract", out JsonElement hashContract))
      Logo ??= logos.Get(hashContract.GetString());

    if (IsPurchase && listed.TryGetProperty("addressReceive", out JsonElement addressReceive))
      AddressReceive = addressReceive.GetString();
  }

  internal bool IsFinished()
  {
    return IsReleased || IsRefunded || IsDeleted;
  }

  internal void Finish(Blockchain.Block block)
  {
    if (IsFinished() && WasUnfinished && BlockFinishing is null or { IsRolledBack: true })
      BlockFinishing = block;
  }

  internal void Show(ObservableCollection<Blockchain.Block> blocksBitcoin, ObservableCollection<Blockchain.Block> blocksBToken)
  {
    int heightBitcoin = blocksBitcoin.Last(block => !block.IsFlying).Height;
    int heightBToken = blocksBToken.Last(block => !block.IsFlying).Height;
    int? heightBitcoinPayment = GetHeightListed("heightBitcoinPayment");

    if (HeightCreated > heightBToken)
      return;

    if (!IsFinished())
      WasUnfinished = true;

    if (IsFinished() && (!WasUnfinished || BlockFinishing is { IsFlying: false }))
    {
      State = IsDeleted ? StateAtomicSwap.Deleted : IsReleased ? StateAtomicSwap.Released : StateAtomicSwap.Refunded;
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
    IsPayable = IsPurchase && State == StateAtomicSwap.Reserved && !IsPaymentSent && !IsPaid;
    StatePurchase = State switch
    {
      _ when IsPaymentCancelled => $"Your payment was cancelled because {(IsDeleted ? "the creator deleted the custom tokens" : "no Bitcoin block contained it in time")}\nThe node returns the bitcoin to its Bitcoin wallet",
      StateAtomicSwap.Deleted when IsPurchase && IsPaid => "The creator deleted the custom tokens although you have paid",
      StateAtomicSwap.Deleted => "The creator deleted the custom tokens",
      StateAtomicSwap.Open when IsReservationSent => "Your reservation has been sent",
      StateAtomicSwap.Open => $"Bitcoin blocks to pay: {CountBlocksReservationExpires}\nBToken blocks until the refund: {Countdown}",
      StateAtomicSwap.AwaitingRefund => "No longer open",
      _ when !IsPurchase => "Reserved by another buyer",
      StateAtomicSwap.Reserved when !IsPayable => DescribePayment(),
      StateAtomicSwap.Reserved => DescribeBurial(blocksBitcoin, blocksBToken, heightBToken),
      StateAtomicSwap.Paid => "Paid",
      _ => "Released"
    };
  }

  string DescribePayment()
  {
    if (!Listed.TryGetProperty("feePayment", out JsonElement feePayment))
      return "Your payment has been sent";

    string eventNext = Listed.TryGetProperty("feePaymentNext", out JsonElement feePaymentNext)
      ? $"If the next Bitcoin block does not contain it: {feePaymentNext}"
      : $"The node cancels the payment if Bitcoin block {HeightBitcoinDeadline} does not contain it";

    return $"Your payment has been sent, its fee in satoshis:\nNow: {feePayment}\nHighest: {Listed.GetProperty("feePaymentMax")}\n{eventNext}";
  }

  string DescribeBurial(ObservableCollection<Blockchain.Block> blocksBitcoin, ObservableCollection<Blockchain.Block> blocksBToken, int heightBToken)
  {
    int? heightAnchored = blocksBitcoin
      .Where(block => block.Height >= HeightBitcoinReservation)
      .SelectMany(block => blocksBToken.Where(blockAnchored => block.HashesAnchorWinner.Contains(blockAnchored.Hash)))
      .FirstOrDefault()?.Height;
    int depth = Math.Max(0, heightBToken - heightAnchored ?? 0);

    return $"Your reservation is buried by {(blocksBitcoin[0].Height > HeightBitcoinReservation ? "at least " : "")}{depth} BToken {(depth == 1 ? "block" : "blocks")}";
  }

  int? GetHeightListed(string name)
  {
    return Listed.TryGetProperty(name, out JsonElement height) ? height.GetInt32() : null;
  }
}
