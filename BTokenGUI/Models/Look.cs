using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;

namespace BTokenGUI.Models;

public class Look
{
  public IBrush BrushHeader { get; }

  public IBrush BrushForm { get; }

  public ThemeVariant VariantHeader { get; }

  const double GAMMA = 2.2;
  const double LUMINANCE_FORM = 0.004;
  const double LUMINANCE_HEADER_LIGHT = 0.25;

  internal static readonly Look[] Palette = [.. new[]
  {
    "#F2D93B",
    "#9BD43A",
    "#1C8038",
    "#2FD0C0",
    "#6FBEF5",
    "#2456E6",
    "#7A3FE0",
    "#C0189C",
    "#F79AC8",
    "#C9CED6"
  }.Select(color => new Look(Color.Parse(color)))];


  Look(Color color)
  {
    double luminance = 0.2126 * Math.Pow(color.R / 255.0, GAMMA) + 0.7152 * Math.Pow(color.G / 255.0, GAMMA) + 0.0722 * Math.Pow(color.B / 255.0, GAMMA);
    double factor = Math.Pow(LUMINANCE_FORM / luminance, 1 / GAMMA);

    BrushHeader = new ImmutableSolidColorBrush(color);
    BrushForm = new ImmutableSolidColorBrush(Color.FromRgb((byte)(factor * color.R), (byte)(factor * color.G), (byte)(factor * color.B)));
    VariantHeader = luminance > LUMINANCE_HEADER_LIGHT ? ThemeVariant.Light : ThemeVariant.Dark;
  }

  internal static Look Choose(string address)
  {
    return Palette[SHA256.HashData(Encoding.ASCII.GetBytes(address))[0] % Palette.Length];
  }
}
