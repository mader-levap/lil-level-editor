using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace LostInLimbo.LevelEditor.AssetGen.Checks;

/// <summary>
/// What is known about an existing picture of a lamp's light.
/// </summary>
/// <param name="Size">Its size.</param>
/// <param name="Stamp">Stands for what it was made from (<see cref="Blender.LightPictureJob.Stamp"/>); null when it has none.</param>
public sealed record LightPictureFile(ColorImage Size, string? Stamp)
{
  /// <summary>Name under which the PNG has the stamp. The script writes the same.</summary>
  private const string Keyword = "lil-light";

  /// <summary>
  /// Reads a picture.
  /// </summary>
  /// <param name="file">Path.</param>
  /// <returns>What is known about it; null when there is no such file or it is no PNG.</returns>
  public static LightPictureFile? Read(string file)
  {
    if (ColorImage.Read(file) is not { } size) return null;
    // After the signature, blocks follow one another: length of the content, name, content, checksum.
    const int signature = 8, nameLength = 4, header = 8, checksum = 4;
    ReadOnlySpan<byte> rest = File.ReadAllBytes(file).AsSpan(signature);
    while (rest.Length >= header)
    {
      int length = BinaryPrimitives.ReadInt32BigEndian(rest);
      if (length < 0 || length > rest.Length - header) break;
      ReadOnlySpan<byte> name = rest.Slice(header - nameLength, nameLength), content = rest.Slice(header, length);
      // Text is a name, a zero and the text itself.
      if (name.SequenceEqual("tEXt"u8) && content.IndexOf((byte)0) is >= 0 and var end && Encoding.Latin1.GetString(content[..end]) == Keyword)
        return new LightPictureFile(size, Encoding.Latin1.GetString(content[(end + 1)..]));
      rest = rest[Math.Min(rest.Length, header + length + checksum)..];
    }
    return new LightPictureFile(size, null);
  }
}
