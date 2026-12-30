using System;
using Stride.Core.Serialization;
using Stride.Core.Serialization.Contents;
using Stride.Graphics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// The pixels of a texture asset, for code that works with them itself. Such a texture never gets onto the graphics card.
/// </summary>
/// <remarks>
/// Loaded by the content manager like any asset, once <see cref="TexturePixelsSerializer"/> is registered there. The asset must not be
/// streamed: its pixels would be somewhere else.
/// </remarks>
public sealed class TexturePixels : IDisposable
{
  /// <summary>The pixels; null before it is loaded, and for a texture that is streamed.</summary>
  public Image? Image { get; internal set; }

  /// <inheritdoc />
  public void Dispose()
  {
    Image?.Dispose();
    Image = null;
  }
}

/// <summary>
/// Reads the pixels of texture assets. Stride has the same for its own tools (<c>ImageTextureSerializer</c>), but not for others.
/// </summary>
public sealed class TexturePixelsSerializer : ContentSerializerBase<TexturePixels>
{
  /// <inheritdoc />
  public override Type SerializationType => typeof(Texture);

  /// <inheritdoc />
  public override object Construct(ContentSerializerContext context) => new TexturePixels();

  /// <inheritdoc />
  /// <exception cref="NotSupportedException">Pixels are written instead of read.</exception>
  public override void Serialize(ContentSerializerContext context, SerializationStream stream, TexturePixels obj)
  {
    if (context.Mode != ArchiveMode.Deserialize) throw new NotSupportedException("The pixels of a texture can only be read.");
    bool isStreamed = stream.ReadBoolean();
    if (!isStreamed) obj.Image = Image.Load(stream.UnderlyingStream);
  }
}
