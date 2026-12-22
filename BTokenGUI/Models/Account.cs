using System.Collections.Generic;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BTokenGUI.Models;

public partial class Wallet
{
  public partial class Account : ObservableObject
  {
    public string Address { get; }

    [ObservableProperty]
    public partial long Balance { get; set; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial string IDCustomToken { get; set; }

    [ObservableProperty]
    public partial decimal Circulation { get; set; }

    [ObservableProperty]
    public partial bool IsCustomTokenConfirmed { get; set; }

    [ObservableProperty]
    public partial Logos.Logo Logo { get; set; }

    [ObservableProperty]
    public partial string WarningName { get; set; }

    internal long ReserveRent { get; private set; }

    internal List<FormCustomTokens.Offer> Offers { get; private set; }

    long RentSweepNext;

    const int COUNT_SWEEPS_RESERVED = 6;


    public Account(string address)
    {
      Address = address;
    }

    internal void Update(JsonElement balance, Logos logos)
    {
      Balance = balance.GetProperty("balance").GetInt64();
      IDCustomToken = balance.GetProperty("iDCustomToken").GetString();
      Logo = logos.Get(balance.GetProperty("hashContract").GetString());
      Name = balance.GetProperty("name").GetString();
      Circulation = Name == null ? 0 : balance.GetProperty("circulation").GetDecimal();
      IsCustomTokenConfirmed = Name != null && balance.GetProperty("isCustomTokenConfirmed").GetBoolean();
      RentSweepNext = balance.GetProperty("rentSweepNext").GetInt64();
      Offers = FormCustomTokens.ReadOffers(balance.GetProperty("offers"), logos);
      ReserveRent = Name != null || balance.GetProperty("customTokens").GetArrayLength() > 0 || Offers.Count > 0 ? COUNT_SWEEPS_RESERVED * RentSweepNext : 0;
      WarningName = Name == null ? null : CreateWarningRent("this account", "the name is");
    }

    internal string CreateWarningRent(string account, string loss)
    {
      return Balance < ReserveRent
        ? $"The BToken of {account} runs out soon. Sweeps of the rent it still covers: {(Balance - 1) / RentSweepNext}. Once it has run out, {loss} lost."
        : null;
    }

    internal long GetBalanceSpendable()
    {
      return Balance - ReserveRent;
    }
  }
}
