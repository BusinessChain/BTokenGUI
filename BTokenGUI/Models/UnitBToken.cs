using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BTokenGUI.Models;

public partial class UnitBToken : ObservableObject
{
  const string BTK = "BTK";
  const string BSAT = "bsat";
  const string SEPARATOR_THOUSANDS = "'";
  const decimal BSATS_PER_BTK = 100_000_000;
  const int COUNT_DECIMALS_BTK = 8;

  static readonly NumberFormatInfo FormatBsats = new() { NumberGroupSeparator = SEPARATOR_THOUSANDS };

  public static UnitBToken Chosen { get; } = new();

  [ObservableProperty]
  [NotifyPropertyChangedFor(nameof(Name))]
  public partial bool IsBsat { get; set; }

  public string Name
  {
    get
    {
      return IsBsat ? BSAT : BTK;
    }
  }


  internal static string FormatNumberBTK(long amount)
  {
    return $"{amount / BSATS_PER_BTK:0.########}";
  }

  internal string FormatNumber(long amount)
  {
    return IsBsat ? amount.ToString() : FormatNumberBTK(amount);
  }

  internal string Format(long amount)
  {
    return $"{(IsBsat ? amount.ToString("N0", FormatBsats) : FormatNumberBTK(amount))} {Name}";
  }

  internal long? Read(string text)
  {
    (NumberStyles style, decimal factor) = IsBsat ? (NumberStyles.None, 1) : (NumberStyles.AllowDecimalPoint, BSATS_PER_BTK);

    return decimal.TryParse(text?.Replace(SEPARATOR_THOUSANDS, ""), style, CultureInfo.CurrentCulture, out decimal number) && number.Scale <= COUNT_DECIMALS_BTK && number <= long.MaxValue / factor
      ? (long)(number * factor)
      : null;
  }

  internal string DescribeNumber()
  {
    return IsBsat ? "Enter a whole number." : $"Enter a number with at most {COUNT_DECIMALS_BTK} decimal places.";
  }
}
