using System;
using System.Collections.Generic;
using Stride.Core.Mathematics;
using Stride.Core.Serialization.Contents;
using Stride.Engine;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;
using Buffer = Stride.Graphics.Buffer;

namespace LostInLimbo.LevelEditor.Spike;

/// <summary>
/// TEMPORARY spike code: the shared 1 × 1 m rectangle, its placement in the six directions, instanced groups and their material.
/// </summary>
internal sealed class SpikeRectangles : IDisposable
{
  /// <summary>Glossiness of the material, as today's standard material.</summary>
  private const float Glossiness = 0.3f;

  /// <summary>The six directions a rectangle can face, in Stride axes.</summary>
  public static readonly Vector3[] Directions =
    [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];

  /// <summary>Graphics device.</summary>
  private readonly GraphicsDevice _device;

  /// <summary>Content manager, needed by materials for Stride's own lighting lookup texture.</summary>
  private readonly ContentManager _content;

  /// <summary>Vertices of the rectangle.</summary>
  private readonly Buffer _vertices;

  /// <summary>Indices of the rectangle.</summary>
  private readonly Buffer _indices;

  /// <summary>Rectangle whose bounds are those of a unit cube, so they hold for every direction.</summary>
  public Model CubeBounds { get; }

  /// <summary>Rectangle with its real, flat bounds (control for the culling check).</summary>
  public Model FlatBounds { get; }

  /// <summary>
  /// Creates the rectangle: local X/Y, facing +Z, centred on its origin.
  /// </summary>
  /// <param name="device">Graphics device.</param>
  /// <param name="content">Content manager.</param>
  public SpikeRectangles(GraphicsDevice device, ContentManager content)
  {
    _device = device;
    _content = content;
    VertexPositionNormalTexture[] corners =
    [
      new(new Vector3(-0.5f, 0.5f, 0.0f), Vector3.UnitZ, new Vector2(0.0f, 0.0f)),
      new(new Vector3(0.5f, 0.5f, 0.0f), Vector3.UnitZ, new Vector2(1.0f, 0.0f)),
      new(new Vector3(0.5f, -0.5f, 0.0f), Vector3.UnitZ, new Vector2(1.0f, 1.0f)),
      new(new Vector3(-0.5f, -0.5f, 0.0f), Vector3.UnitZ, new Vector2(0.0f, 1.0f)),
    ];
    ushort[] order = [0, 1, 2, 0, 2, 3];
    _vertices = Buffer.Vertex.New(device, corners, GraphicsResourceUsage.Immutable);
    _indices = Buffer.Index.New(device, order, GraphicsResourceUsage.Immutable);
    CubeBounds = CreateModel(new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f)));
    FlatBounds = CreateModel(new BoundingBox(new Vector3(-0.5f, -0.5f, 0.0f), new Vector3(0.5f, 0.5f, 0.0f)));
  }

  /// <summary>
  /// Placement of one rectangle. The scale along the normal stays 1, so the matrix can be inverted.
  /// </summary>
  /// <param name="center">Centre in Stride world space.</param>
  /// <param name="normal">One of <see cref="Directions"/>.</param>
  /// <param name="width">Size to the right as seen from the front, in metres.</param>
  /// <param name="height">Size upwards (floors: to the north, ceilings: to the south), in metres.</param>
  /// <returns>World matrix.</returns>
  public static Matrix Place(Vector3 center, Vector3 normal, float width = 1.0f, float height = 1.0f)
  {
    Vector3 up = normal.Y > 0.5f ? -Vector3.UnitZ : normal.Y < -0.5f ? Vector3.UnitZ : Vector3.UnitY;
    Vector3 right = Vector3.Cross(up, normal);
    Matrix matrix = Matrix.Identity;
    matrix.Row1 = new Vector4(right * width, 0.0f);
    matrix.Row2 = new Vector4(up * height, 0.0f);
    matrix.Row3 = new Vector4(normal, 0.0f);
    matrix.Row4 = new Vector4(center, 1.0f);
    return matrix;
  }

  /// <summary>
  /// Six rectangles forming a closed box seen from outside, or from inside.
  /// </summary>
  /// <param name="center">Centre of the box.</param>
  /// <param name="size">Edge lengths.</param>
  /// <param name="inward">Whether the rectangles face into the box.</param>
  /// <returns>Placements.</returns>
  public static IEnumerable<Matrix> Box(Vector3 center, Vector3 size, bool inward = false)
  {
    foreach (Vector3 direction in Directions)
    {
      bool isVertical = MathF.Abs(direction.Y) > 0.5f;
      float width = isVertical || MathF.Abs(direction.Z) > 0.5f ? size.X : size.Z;
      float height = isVertical ? size.Z : size.Y;
      yield return Place(center + direction * size * 0.5f, inward ? -direction : direction, width, height);
    }
  }

  /// <summary>
  /// Creates one entity drawing all given rectangles with one material in one instanced draw call.
  /// </summary>
  /// <param name="name">Entity name.</param>
  /// <param name="matrices">World matrices.</param>
  /// <param name="material">Material.</param>
  /// <param name="model">Rectangle model; null = <see cref="CubeBounds"/>.</param>
  /// <returns>Entity, not in a scene yet.</returns>
  public Entity CreateGroup(string name, Matrix[] matrices, Material material, Model? model = null)
  {
    var entity = new Entity(name);
    var component = new ModelComponent(model ?? CubeBounds);
    component.Materials[0] = material;
    entity.Add(component);
    var instances = new InstancingUserArray { ModelTransformUsage = ModelTransformUsage.Ignore };
    instances.UpdateWorldMatrices(matrices, matrices.Length);
    entity.Add(new InstancingComponent { Type = instances });
    return entity;
  }

  /// <summary>
  /// Creates today's standard material, with the diffuse colour taken from a world-tiled texture times a tint.
  /// </summary>
  /// <param name="texture">Grey or coloured pattern.</param>
  /// <param name="tint">Tint (sRGB).</param>
  /// <param name="filter">Texture filter.</param>
  /// <returns>Material.</returns>
  public Material CreateMaterial(Texture texture, Color tint, TextureFilter filter = TextureFilter.Linear)
  {
    var textureParameter = new ComputeColorParameterTexture();
    textureParameter.Texture.Texture = texture;
    var pattern = new ComputeShaderClassColor { MixinReference = "ComputeColorWorldTiled" };
    pattern.Generics.Add("TTexture", textureParameter);
    pattern.Generics.Add("TSampler", new ComputeColorParameterSampler { Filtering = filter });
    var descriptor = new MaterialDescriptor
    {
      Attributes = new MaterialAttributes
      {
        Diffuse = new MaterialDiffuseMapFeature(new ComputeBinaryColor(pattern, new ComputeColor(tint), BinaryOperator.Multiply)),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
        MicroSurface = new MaterialGlossinessMapFeature(new ComputeFloat(Glossiness)),
        Specular = new MaterialMetalnessMapFeature(new ComputeFloat(0.0f)),
        SpecularModel = new MaterialSpecularMicrofacetModelFeature(),
      },
    };
    return Material.New(_device, descriptor, _content);
  }

  /// <inheritdoc />
  public void Dispose()
  {
    _vertices.Dispose();
    _indices.Dispose();
  }

  /// <summary>
  /// Creates a model of the shared buffers.
  /// </summary>
  /// <param name="bounds">Bounds used for culling.</param>
  /// <returns>Model with one material slot.</returns>
  private Model CreateModel(BoundingBox bounds)
  {
    var model = new Model();
    model.Meshes.Add(new Mesh
    {
      Draw = new MeshDraw
      {
        PrimitiveType = PrimitiveType.TriangleList,
        DrawCount = 6,
        VertexBuffers = [new VertexBufferBinding(_vertices, VertexPositionNormalTexture.Layout, 4)],
        IndexBuffer = new IndexBufferBinding(_indices, is32Bit: false, 6),
      },
      BoundingBox = bounds,
      MaterialIndex = 0,
    });
    model.Materials.Add(new MaterialInstance());
    return model;
  }
}
