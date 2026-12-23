using System;
using System.IO;
using Stride.Core.Mathematics;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Compositing;

namespace LostInLimbo.LevelEditor.Spike;

/// <summary>
/// TEMPORARY spike code: copies the finished 3D image of a frame. Must stand after the forward renderer and before the UI
/// in the compositor.
/// </summary>
internal sealed class SpikeCapture : SceneRendererBase
{
  /// <summary>Whether the next drawn frame is to be captured.</summary>
  public bool IsRequested { get; set; }

  /// <summary>File the captured frame is also saved to (PNG); null = none.</summary>
  public string? FilePath { get; set; }

  /// <summary>Captured pixels, row by row from the top; null until the requested frame was drawn.</summary>
  public Color[]? Pixels { get; set; }

  /// <summary>Width of the captured image.</summary>
  public int Width { get; private set; }

  /// <summary>Draw calls of the captured frame up to the end of the 3D image.</summary>
  public int DrawCalls { get; private set; }

  /// <summary>Triangles of the captured frame up to the end of the 3D image.</summary>
  public int Triangles { get; private set; }

  /// <summary>Height of the captured image.</summary>
  public int Height { get; private set; }

  /// <inheritdoc />
  protected override void DrawCore(RenderContext context, RenderDrawContext drawContext)
  {
    if (!IsRequested) return;
    IsRequested = false;
    DrawCalls = (int)drawContext.GraphicsDevice.FrameDrawCalls;
    Triangles = (int)drawContext.GraphicsDevice.FrameTriangleCount;
    Texture target = drawContext.CommandList.RenderTarget;
    Width = target.ViewWidth;
    Height = target.ViewHeight;
    Color[] pixels = target.GetData<Color>(drawContext.CommandList);
    // The alpha of the back buffer holds leftovers of the post effects; image viewers would blend with it.
    bool isBgra = target.ViewFormat is PixelFormat.B8G8R8A8_UNorm or PixelFormat.B8G8R8A8_UNorm_SRgb;
    for (int index = 0; index < pixels.Length; index++)
    {
      Color pixel = pixels[index];
      pixels[index] = isBgra ? new Color(pixel.B, pixel.G, pixel.R, byte.MaxValue) : new Color(pixel.R, pixel.G, pixel.B, byte.MaxValue);
    }
    if (FilePath is { } path)
    {
      Save(path, pixels, Width, Height);
      FilePath = null;
    }
    Pixels = pixels;
  }

  /// <summary>
  /// Saves pixels as PNG.
  /// </summary>
  /// <param name="path">File to write.</param>
  /// <param name="pixels">Pixels, row by row from the top.</param>
  /// <param name="width">Width.</param>
  /// <param name="height">Height.</param>
  public static void Save(string path, Color[] pixels, int width, int height)
  {
    using Image image = Image.New2D(width, height, 1, PixelFormat.R8G8B8A8_UNorm_SRgb);
    image.PixelBuffer[0].SetPixels(pixels);
    using FileStream stream = File.Create(path);
    image.Save(stream, ImageFileType.Png);
  }
}
