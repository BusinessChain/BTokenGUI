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

  public bool IsUnlisted { get; internal set; }

  public Blockchain.Block BlockFinishing { get; private set; }

  [ObservableProperty]
  public partial Func<string> TextValue { get; private set; }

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
  public partial bool IsTooLateToPay { get; private set; }

  [ObservableProperty]
  public partial decimal? FeeMax { get; set; }

  [ObservableProperty]
  public partial string ErrorPurchase { get; set; }

  [ObservableProperty]
  public partial string WarningFeeMax { get; private set; }

  const int COUNT_BLOCKS_BURIAL_SAFE = 6;
  const int COUNT_BLOCKS_BITCOIN_SAFE = 2;
  const int COUNT_BLOCKS_DEADLINE_NEAR = 3;

  JsonElement Listed;
  Blockchain.Block BlockCreated;
  int? HeightCredit;
  int? DepthSecured;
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
    IsUnlisted = false;
    IsPurchase = isPurchase;
    IsPaymentSent = listed.GetProperty("isPaymentSent").GetBoolean();
    IsPaymentCancelled = listed.GetProperty("isPaymentCancelled").GetBoolean();
    IsPaid = listed.GetProperty("isPaid").GetBoolean();
    IsReleased = listed.GetProperty("isReleased").GetBoolean();
    IsRefunded = listed.GetProperty("isRefunded").GetBoolean();
    IsDeleted = listed.GetProperty("isDeleted").GetBoolean();

    if (IDCustomToken == null)
      TextValue = () => UnitBToken.Chosen.Format(Value);
    else
    {
      string name = listed.TryGetProperty("name", out JsonElement nameListed) ? nameListed.GetString() : IDCustomToken;
      TextValue = () => $"{Value} {name}";
    }

    if (listed.TryGetProperty("hashContract", out JsonElement hashContract))
      Logo ??= logos.Get(hashContract.GetString());

    if (IsPurchase && listed.TryGetProperty("addressReceive", out JsonElement addressReceive))
      AddressReceive = addressReceive.GetString();
  }

  internal bool IsFinished()
  {
    return IsReleased || IsRefunded || IsDeleted;
  }

  internal bool IsPaymentKnown()
  {
    return IsPaymentSent || IsPaymentCancelled || IsPurchase && IsPaid;
  }

  internal bool IsReplacedBy(AtomicSwap listed)
  {
    return listed.ID == ID && (!IsPaid || listed.IsPaymentKnown() || IsUnlisted && BlockCreated is not { IsRolledBack: true });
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

    BlockCreated = blocksBToken.FirstOrDefault(block => block.Height == HeightCreated) ?? BlockCreated;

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
      int? heightBitcoinOpenLast = GetHeightListed("heightBitcoinOpenLast");
      bool isOpen = Listed.GetProperty("isOpen").GetBoolean();

      if (heightBitcoinReservation > heightBitcoin || heightBitcoinPayment > heightBitcoin || !isOpen && heightBitcoinReservation == null && heightBitcoinOpenLast > heightBitcoin)
        return;

      if (heightBitcoinReservation != null || heightBitcoinPayment == null && HeightBitcoinDeadline > heightBitcoin)
      {
        if (!blocksBToken[^1].IsFlying || heightBitcoinReservation != HeightBitcoinReservation)
          DepthSecured = GetHeightListed("depthSecured");

        HeightBitcoinReservation = heightBitcoinReservation;
        HeightBitcoinDeadline = GetHeightListed("heightBitcoinDeadline");
      }

      State = heightBitcoinPayment != null ? StateAtomicSwap.Paid
        : heightBitcoinReservation != null ? StateAtomicSwap.Reserved
        : isOpen ? StateAtomicSwap.Open
        : StateAtomicSwap.AwaitingRefund;
      HeightRefundShown = State == StateAtomicSwap.Paid ? null
        : heightBitcoinOpenLast != null ? Math.Max(heightBitcoinOpenLast.Value, HeightBitcoinDeadline ?? 0)
        : HeightRefundShown;
      HeightCredit = IsFinished() ? HeightCredit ?? BlockFinishing?.Height : GetHeightListed("heightCredit");
    }

    Countdown = State switch
    {
      StateAtomicSwap.Open => HeightRefundShown - heightBitcoin,
      StateAtomicSwap.Reserved => HeightBitcoinDeadline - heightBitcoin,
      StateAtomicSwap.AwaitingRefund => HeightCredit - heightBToken,
      _ => null
    };
    EventNext = State switch
    {
      StateAtomicSwap.Open => $"waiting for a reservation\nuntil Bitcoin block {HeightRefundShown}",
      StateAtomicSwap.Reserved => $"waiting for the buyer's payment\nuntil Bitcoin block {HeightBitcoinDeadline} at the earliest",
      StateAtomicSwap.Paid => $"waiting for the release\nwith BToken block {HeightCredit}",
      StateAtomicSwap.AwaitingRefund => $"waiting for the refund\nwith BToken block {HeightCredit}",
      _ => null
    };
    IsReservationExpired = HeightBitcoinReservation != null && State is StateAtomicSwap.Open or StateAtomicSwap.AwaitingRefund or StateAtomicSwap.Refunded;
    IsPayable = IsPurchase && State == StateAtomicSwap.Reserved && !IsPaymentSent && !IsPaid;
    IsTooLateToPay = IsPayable && Countdown < COUNT_BLOCKS_DEADLINE_NEAR;
    StatePurchase = State switch
    {
      _ when IsPaymentCancelled => $"Your payment was cancelled because {DescribeReasonCancelled()}\nThe node returns the bitcoin to its Bitcoin wallet",
      StateAtomicSwap.Deleted when IsPurchase && IsPaid => "The creator deleted the custom tokens although you have paid",
      StateAtomicSwap.Deleted => "The creator deleted the custom tokens",
      StateAtomicSwap.Open when IsReservationSent => "Your reservation has been sent",
      StateAtomicSwap.Open => $"BToken blocks to pay: {CountBlocksReservationExpires}\nBitcoin blocks left to reserve: {Countdown}",
      StateAtomicSwap.AwaitingRefund => "No longer open",
      _ when !IsPurchase => "Reserved by another buyer",
      StateAtomicSwap.Reserved when !IsPayable => DescribePayment(),
      StateAtomicSwap.Reserved => DescribeAdvice(heightBitcoin),
      StateAtomicSwap.Paid => "Paid",
      _ => "Released"
    };
    ShowWarningFeeMax();
  }

  internal bool IsOutdated(ObservableCollection<Blockchain.Block> blocksBToken)
  {
    return IsUnlisted && BlockCreated is not { IsRolledBack: true } && !blocksBToken.Contains(BlockCreated);
  }

  internal void ShowRemoval()
  {
    if (!IsUnlisted || BlockCreated is not { IsRolledBack: true, IsFlying: false })
      return;

    State = null;
    StatePurchase = IsPaid
      ? "A reorg cancelled this atomic swap after your payment. The seller has the bitcoin, and only the seller can return it."
      : "A reorg cancelled this atomic swap. The node is trying to recover your bitcoin payment, so keep it running.";
  }

  partial void OnFeeMaxChanged(decimal? value)
  {
    ShowWarningFeeMax();
  }

  void ShowWarningFeeMax()
  {
    WarningFeeMax = !IsPayable || IsTooLateToPay ? null
      : Listed.TryGetProperty("feePaymentLow", out JsonElement feeLow) && FeeMax < feeLow.GetInt64() ? $"This fee is probably too low to pay in time. Enter at least {feeLow} satoshis."
      : CreateWarningFeeHigh(FeeMax, "feePaymentHigh");
  }

  internal string CreateWarningFeeHigh(decimal? fee, string nameFeeHigh)
  {
    return Listed.TryGetProperty(nameFeeHigh, out JsonElement feeHigh) && fee > feeHigh.GetInt64()
      ? $"This fee is unusually high. {feeHigh} satoshis are enough."
      : null;
  }

  string DescribeReasonCancelled()
  {
    return Listed.GetProperty("reasonPaymentCancelled").GetString() switch
    {
      "deleted" => "the creator deleted the custom tokens",
      "unreserved" => "your reservation no longer counts",
      _ => "no Bitcoin block contained it in time"
    };
  }

  string DescribePayment()
  {
    if (!Listed.TryGetProperty("feePayment", out JsonElement feePayment))
      return "Your payment has been sent";

    string eventNext = Listed.TryGetProperty("feePaymentNext", out JsonElement feePaymentNext)
      ? $"If the next Bitcoin block does not contain it: {feePaymentNext}"
      : $"The node cancels the payment after Bitcoin block {HeightBitcoinDeadline} at the earliest";

    return $"Your payment has been sent, its fee in satoshis:\nNow: {feePayment}\nHighest: {Listed.GetProperty("feePaymentMax")}\n{eventNext}";
  }

  string DescribeAdvice(int heightBitcoin)
  {
    if (IsTooLateToPay)
      return "Reserved. Do not pay any more, the time is too short. You lose only the reservation fee.";

    if (COUNT_BLOCKS_BURIAL_SAFE - DepthSecured is int countBlocksBToken and > 0)
      return DescribeWait(countBlocksBToken, "BToken");

    if (HeightBitcoinReservation + COUNT_BLOCKS_BITCOIN_SAFE - heightBitcoin is int countBlocksBitcoin and > 0)
      return DescribeWait(countBlocksBitcoin, "Bitcoin");

    return $"Reserved. Pay now. At least {Countdown} Bitcoin blocks are left to pay.";
  }

  static string DescribeWait(int countBlocks, string nameChain)
  {
    return $"Reserved. Don't pay yet, wait for {countBlocks} more {nameChain} {(countBlocks == 1 ? "block" : "blocks")}. Before that, a reorg can cost you the bitcoin.";
  }

  int? GetHeightListed(string name)
  {
    return Listed.TryGetProperty(name, out JsonElement height) ? height.GetInt32() : null;
  }
}
