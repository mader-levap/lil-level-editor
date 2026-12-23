using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Graphics;
using Buffer = Stride.Graphics.Buffer;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Instances of one group of rectangles, in GPU buffers that are written once.
/// </summary>
/// <remarks>
/// Stride's own <see cref="InstancingUserArray"/> creates both buffers of every group anew in each frame, which took about
/// 0.5 ms per group. The price of buffers of our own: Stride doesn't free them, so whoever removes the group's entity calls
/// <see cref="LevelEntities.ReleaseInstances"/>.
/// </remarks>
public sealed class RectangleInstances : InstancingUserBuffer, IDisposable
{
  /// <summary>
  /// Creates the buffers.
  /// </summary>
  /// <param name="graphicsDevice">Graphics device.</param>
  /// <param name="rectangles">Placements, Stride coordinates; at least one.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">There are no rectangles.</exception>
  public RectangleInstances(GraphicsDevice graphicsDevice, IReadOnlyList<LevelRectangle> rectangles)
  {
    ArgumentNullException.ThrowIfNull(graphicsDevice);
    RectangleTransforms transforms = RectangleTransforms.Of(rectangles);

    ModelTransformUsage = ModelTransformUsage.Ignore;
    InstanceCount = rectangles.Count;
    BoundingBox = transforms.Centers;
    InstanceWorldBuffer = Buffer.Structured.New(graphicsDevice, transforms.World);
    try
    {
      InstanceWorldInverseBuffer = Buffer.Structured.New(graphicsDevice, transforms.Inverse);
    }
    catch
    {
      Dispose();
      throw;
    }
  }

  /// <summary>
  /// Frees the buffers. The group's entity must be out of the scene by then.
  /// </summary>
  public void Dispose()
  {
    InstanceCount = 0;
    InstanceWorldBuffer?.Dispose();
    InstanceWorldBuffer = null;
    InstanceWorldInverseBuffer?.Dispose();
    InstanceWorldInverseBuffer = null;
  }
}

/// <summary>
/// What Stride needs to know about a group's instances.
/// </summary>
/// <param name="World">World matrix of every rectangle.</param>
/// <param name="Inverse">Inverse of each world matrix (the shader turns normals with it).</param>
/// <param name="Centers">Box around the centers; Stride widens it by the size of the mesh.</param>
public sealed record RectangleTransforms(Matrix[] World, Matrix[] Inverse, BoundingBox Centers)
{
  /// <summary>
  /// Calculates the transforms of a group.
  /// </summary>
  /// <param name="rectangles">Placements, Stride coordinates; at least one.</param>
  /// <returns>The transforms, in the order of the rectangles.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="rectangles"/> is null.</exception>
  /// <exception cref="ArgumentException">There are no rectangles.</exception>
  public static RectangleTransforms Of(IReadOnlyList<LevelRectangle> rectangles)
  {
    ArgumentNullException.ThrowIfNull(rectangles);
    if (rectangles.Count == 0) throw new ArgumentException("A group needs at least one rectangle.", nameof(rectangles));

    var world = new Matrix[rectangles.Count];
    var inverse = new Matrix[rectangles.Count];
    BoundingBox centers = BoundingBox.Empty;
    for (int index = 0; index < world.Length; index++)
    {
      world[index] = rectangles[index].ToMatrix();
      Matrix.Invert(ref world[index], out inverse[index]);
      Vector3 center = rectangles[index].Center;
      BoundingBox.Merge(ref centers, ref center, out centers);
    }
    return new RectangleTransforms(world, inverse, centers);
  }
}
