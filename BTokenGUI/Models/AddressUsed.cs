using System.Text.Json;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BTokenGUI.Models;

public partial class WalletKeys
{
  public partial class AddressUsed : ObservableObject
  {
    public string Address { get; }

    internal int Index { get; }

    [ObservableProperty]
    public partial string Label { get; set; }

    [ObservableProperty]
    public partial string Name { get; private set; }

    [ObservableProperty]
    public partial long? Balance { get; private set; }

    [ObservableProperty]
    public partial string PaymentRequest { get; set; }

    [ObservableProperty]
    public partial string StateReceiveLast { get; set; }

    internal bool IsFull { get; private set; }

    WalletKeys Wallet;


    internal AddressUsed(WalletKeys wallet, int index)
    {
      Wallet = wallet;
      Index = index;
      Address = wallet.Addresses[index];
      Label = wallet.Stored[NAME_FIELD_LABELS][index.ToString()].AsString;
      ShowName();
    }

    void ShowName()
    {
      Name = ChooseName(Label, Index == 0 ? "Main address" : $"Address {Index + 1}");
    }

    partial void OnLabelChanged(string value)
    {
      ShowName();

      if (Wallet.TryStore(Wallet.Stored[NAME_FIELD_LABELS].AsDocument, Index.ToString(), ChooseName(value, null)))
        Dispatcher.UIThread.Post(Wallet.ShowAddresses);
    }

    internal bool IsLabelled()
    {
      return !string.IsNullOrWhiteSpace(Label);
    }

    internal void Update(JsonElement balance)
    {
      Balance = balance.GetProperty("balance").GetInt64();
      IsFull = !balance.GetProperty("canReceive").GetBoolean();

      if (IsFull)
        PaymentRequest = null;
    }

    internal void ForgetBalance()
    {
      Balance = null;
      IsFull = false;
    }
  }
}
