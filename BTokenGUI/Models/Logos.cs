using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Avalonia.Media.Imaging;
using LiteDB;
using SkiaSharp;

namespace BTokenGUI.Models;

public class Logos
{
  public record Logo(byte[] File)
  {
    public Bitmap Picture { get; } = new(new MemoryStream(File));
  }

  ILiteCollection<BsonDocument> LogosStored;
  Dictionary<string, Logo> LogosDecoded = [];

  const string NAME_LOGO = "logo";
  const string NAME_FIELD_FILE = "file";
  const int COUNT_BYTES_MAX = 1 << 20;
  const int COUNT_PIXELS_SIDE_MAX = 1024;


  public Logos(LiteDatabase liteDatabase)
  {
    LogosStored = liteDatabase.GetCollection<BsonDocument>("logos");

    foreach (BsonDocument logo in LogosStored.FindAll())
      LogosDecoded[logo["_id"].AsString] = new(logo[NAME_FIELD_FILE].AsBinary);
  }

  internal static Logo Find(byte[] contract)
  {
    try
    {
      using ZipArchive archive = new(new MemoryStream(contract));

      ZipArchiveEntry entry = archive.Entries.FirstOrDefault(entry => entry.FullName == entry.Name && Path.GetFileNameWithoutExtension(entry.Name).Equals(NAME_LOGO, StringComparison.OrdinalIgnoreCase));

      if (entry == null || entry.Length > COUNT_BYTES_MAX)
        return null;

      byte[] file = new byte[entry.Length];
      using Stream stream = entry.Open();
      stream.ReadExactly(file);

      if (!Images.IsPNGOrJPEG(file))
        return null;

      SKImageInfo bounds = SKBitmap.DecodeBounds(file);

      return bounds.Width > COUNT_PIXELS_SIDE_MAX || bounds.Height > COUNT_PIXELS_SIDE_MAX ? null : new(file);
    }
    catch (Exception)
    {
      return null;
    }
  }

  internal void Store(string hashContract, Logo logo)
  {
    if (logo == null)
      return;

    LogosStored.Upsert(new BsonDocument { ["_id"] = hashContract, [NAME_FIELD_FILE] = logo.File });
    LogosDecoded[hashContract] = logo;
  }

  internal Logo Get(string hashContract)
  {
    return hashContract == null ? null : LogosDecoded.GetValueOrDefault(hashContract);
  }
}
