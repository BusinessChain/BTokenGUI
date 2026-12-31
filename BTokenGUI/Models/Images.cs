using System;
using System.IO;
using SkiaSharp;

namespace BTokenGUI.Models;

internal static class Images
{
  static readonly byte[] SignaturePNG = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
  static readonly byte[] SignatureJPEG = [0xFF, 0xD8, 0xFF];

  internal const string REASON_UNREADABLE = "This image cannot be read. Choose another one.";
  const int COUNT_PIXELS_MAX = 64_000_000;
  const int COUNT_PIXELS_SIDE_REDUCED = 2048;
  const int QUALITY_REDUCED = 85;


  internal static bool IsPNGOrJPEG(ReadOnlySpan<byte> file)
  {
    return file.StartsWith(SignaturePNG) || file.StartsWith(SignatureJPEG);
  }

  internal static byte[] Reduce(Stream stream)
  {
    byte[] start = new byte[SignaturePNG.Length];
    int countStart = stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);

    if (!IsPNGOrJPEG(start.AsSpan(0, countStart)))
      throw new InvalidOperationException("This file is no PNG or JPEG image. Choose another one.");

    using MemoryStream file = new();
    file.Write(start);
    stream.CopyTo(file);

    using SKData data = SKData.CreateCopy(file.GetBuffer().AsSpan(0, (int)file.Length));
    using SKCodec codec = SKCodec.Create(data) ?? throw new InvalidOperationException(REASON_UNREADABLE);

    if ((long)codec.Info.Width * codec.Info.Height > COUNT_PIXELS_MAX)
      throw new InvalidOperationException($"This image has more than {COUNT_PIXELS_MAX / 1_000_000} megapixels. Choose a smaller one.");

    float scale = Math.Min(1, (float)COUNT_PIXELS_SIDE_REDUCED / Math.Max(codec.Info.Width, codec.Info.Height));
    using SKColorSpace colorSpace = SKColorSpace.CreateSrgb();
    using SKBitmap decoded = new(new SKImageInfo(codec.Info.Width, codec.Info.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul, colorSpace).WithSize(codec.GetScaledDimensions(scale)));

    if (codec.GetPixels(decoded.Info, decoded.GetPixels()) != SKCodecResult.Success)
      throw new InvalidOperationException(REASON_UNREADABLE);

    int width = Math.Max(1, (int)Math.Round(codec.Info.Width * scale));
    int height = Math.Max(1, (int)Math.Round(codec.Info.Height * scale));

    SKMatrix rotation = codec.EncodedOrigin switch
    {
      SKEncodedOrigin.TopRight => new(-1, 0, width, 0, 1, 0, 0, 0, 1),
      SKEncodedOrigin.BottomRight => new(-1, 0, width, 0, -1, height, 0, 0, 1),
      SKEncodedOrigin.BottomLeft => new(1, 0, 0, 0, -1, height, 0, 0, 1),
      SKEncodedOrigin.LeftTop => new(0, 1, 0, 1, 0, 0, 0, 0, 1),
      SKEncodedOrigin.RightTop => new(0, -1, height, 1, 0, 0, 0, 0, 1),
      SKEncodedOrigin.RightBottom => new(0, -1, height, -1, 0, width, 0, 0, 1),
      SKEncodedOrigin.LeftBottom => new(0, 1, 0, -1, 0, width, 0, 0, 1),
      _ => SKMatrix.Identity
    };

    using SKSurface surface = SKSurface.Create(new SKImageInfo(rotation.SkewX == 0 ? width : height, rotation.SkewX == 0 ? height : width, SKImageInfo.PlatformColorType, SKAlphaType.Opaque, colorSpace));
    using SKImage image = SKImage.FromPixels(decoded.PeekPixels());

    surface.Canvas.Clear(SKColors.Black);
    surface.Canvas.SetMatrix(rotation);
    surface.Canvas.DrawImage(image, SKRect.Create(width, height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));

    using SKImage reduced = surface.Snapshot();
    using SKData encoded = reduced.Encode(SKEncodedImageFormat.Jpeg, QUALITY_REDUCED);

    return encoded.ToArray();
  }
}
