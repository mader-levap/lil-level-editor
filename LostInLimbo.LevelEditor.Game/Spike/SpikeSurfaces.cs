using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;
using Stride.Core.Serialization.Contents;
using Stride.Engine;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;
using Buffer = Stride.Graphics.Buffer;

namespace LostInLimbo.LevelEditor.Spike;

/// <summary>TEMPORARY spike code: what a test material is made of.</summary>
/// <param name="Color">Colour image.</param>
/// <param name="Normal">Normal map.</param>
/// <param name="Roughness">Roughness map.</param>
/// <param name="Occlusion">Ambient occlusion map.</param>
internal sealed record SpikeSurface(Texture Color, Texture Normal, Texture Roughness, Texture Occlusion)
{
  /// <summary>Tint (sRGB).</summary>
  public Color Tint { get; init; } = Stride.Core.Mathematics.Color.White;

  /// <summary>Whether green points up in the normal map.</summary>
  public bool IsGreenUp { get; init; } = true;

  /// <summary>Whether the rectangle's size is divided out of the normal.</summary>
  public bool IsUnscaled { get; init; } = true;

  /// <summary>How much the occlusion map also dims lamps and the sun.</summary>
  public float DirectOcclusion { get; init; }

  /// <summary>Specular map; null = metalness workflow with metalness 0.</summary>
  public Texture? Specular { get; init; }

  /// <summary>Strength map (0 to 1 for 0 to 8 %) for our own feature, which combines it with metalness; null = Stride's features.</summary>
  public Texture? Strength { get; init; }

  /// <summary>Metalness map; null = <see cref="MetalnessValue"/>.</summary>
  public Texture? Metalness { get; init; }

  /// <summary>Metalness without a map.</summary>
  public float MetalnessValue { get; init; }

  /// <summary>Metres per repeat.</summary>
  public float Size { get; init; } = 1.0f;

  /// <summary>Texture filter.</summary>
  public TextureFilter Filter { get; init; } = TextureFilter.Linear;
}

/// <summary>TEMPORARY spike code: the unit rectangle with a tangent, groups of it, and the test materials.</summary>
internal sealed class SpikeSurfaces : IDisposable
{
  /// <summary>Corner of the rectangle.</summary>
  /// <param name="Position">Position.</param>
  /// <param name="Normal">Normal.</param>
  /// <param name="Coordinates">Texture coordinates.</param>
  /// <param name="Tangent">Direction of the image's right side; w = 1 when up is normal × tangent.</param>
  [StructLayout(LayoutKind.Sequential, Pack = 4)]
  private readonly record struct Corner(Vector3 Position, Vector3 Normal, Vector2 Coordinates, Vector4 Tangent);

  /// <summary>Graphics device.</summary>
  private readonly GraphicsDevice _device;

  /// <summary>Content manager.</summary>
  private readonly ContentManager _content;

  /// <summary>Vertices.</summary>
  private readonly Buffer _vertices;

  /// <summary>Indices.</summary>
  private readonly Buffer _indices;

  /// <summary>Rectangle with a tangent.</summary>
  public Model Rectangle { get; }

  /// <summary>Creates the rectangle.</summary>
  /// <param name="device">Graphics device.</param>
  /// <param name="content">Content manager.</param>
  public SpikeSurfaces(GraphicsDevice device, ContentManager content)
  {
    _device = device;
    _content = content;
    Corner[] corners = [.. UnitRectangle.Corners.Select(corner =>
      new Corner(corner, UnitRectangle.Normal, new Vector2(corner.X + 0.5f, 0.5f - corner.Y), new Vector4(1.0f, 0.0f, 0.0f, 1.0f)))];
    ushort[] indices = [.. UnitRectangle.Indices];
    _vertices = Buffer.Vertex.New(device, corners, GraphicsResourceUsage.Immutable);
    _indices = Buffer.Index.New(device, indices, GraphicsResourceUsage.Immutable);
    var layout = new VertexDeclaration(VertexElement.Position<Vector3>(), VertexElement.Normal<Vector3>(),
      VertexElement.TextureCoordinate<Vector2>(), VertexElement.Tangent<Vector4>());
    Rectangle = new Model();
    Rectangle.Meshes.Add(new Mesh
    {
      Draw = new MeshDraw
      {
        PrimitiveType = PrimitiveType.TriangleList,
        DrawCount = indices.Length,
        VertexBuffers = [new VertexBufferBinding(_vertices, layout, corners.Length)],
        IndexBuffer = new IndexBufferBinding(_indices, is32Bit: false, indices.Length),
      },
      BoundingBox = UnitRectangle.MeshBounds,
    });
    Rectangle.Materials.Add(new MaterialInstance());
  }

  /// <summary>Creates one instanced group, not in a scene yet.</summary>
  /// <param name="rectangles">Placements.</param>
  /// <param name="material">Material.</param>
  /// <returns>Entity.</returns>
  public Entity Group(IReadOnlyList<LevelRectangle> rectangles, Material material)
  {
    var model = new ModelComponent(Rectangle);
    model.Materials[0] = material;
    return new Entity("Spike group") { model, new InstancingComponent { Type = new RectangleInstances(_device, rectangles) } };
  }

  /// <summary>Creates a material.</summary>
  /// <param name="surface">What it is made of.</param>
  /// <returns>Material.</returns>
  public Material Create(SpikeSurface surface)
  {
    ComputeShaderClassScalar Scalar(Texture texture) => Fill(new ComputeShaderClassScalar { MixinReference = "SpikeColorWorldTiled" }, texture, surface.Filter);
    ComputeShaderClassColor Colour(Texture texture) => Fill(new ComputeShaderClassColor { MixinReference = "SpikeColorWorldTiled" }, texture, surface.Filter);
    ComputeShaderClassColor normal = Fill(new ComputeShaderClassColor { MixinReference = "SpikeNormalWorldTiled" }, surface.Normal, surface.Filter);
    normal.Generics.Add("TGreen", new ComputeColorParameterFloat { Value = surface.IsGreenUp ? 1.0f : -1.0f });
    normal.Generics.Add("TUnscale", new ComputeColorParameterBool { Value = surface.IsUnscaled });
    IComputeScalar metalness = surface.Metalness == null ? new ComputeFloat(surface.MetalnessValue) : Scalar(surface.Metalness);
    IMaterialSpecularFeature specular = surface.Strength != null ? new SpikeSpecularMetalnessFeature(Scalar(surface.Strength), metalness)
      : surface.Specular != null ? new MaterialSpecularMapFeature { SpecularMap = Colour(surface.Specular) }
      : new MaterialMetalnessMapFeature(metalness);
    var descriptor = new MaterialDescriptor
    {
      Attributes = new MaterialAttributes
      {
        Diffuse = new MaterialDiffuseMapFeature(new ComputeBinaryColor(Colour(surface.Color), new ComputeColor(surface.Tint), BinaryOperator.Multiply)),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
        Surface = new MaterialNormalMapFeature(normal) { ScaleAndBias = false, IsXYNormal = false },
        MicroSurface = new MaterialGlossinessMapFeature(Scalar(surface.Roughness)) { Invert = true },
        Specular = specular,
        SpecularModel = new MaterialSpecularMicrofacetModelFeature(),
        Occlusion = new MaterialOcclusionMapFeature
        {
          AmbientOcclusionMap = Scalar(surface.Occlusion),
          DirectLightingFactor = new ComputeFloat(surface.DirectOcclusion),
          CavityMap = null,
        },
      },
    };
    Material material = Material.New(_device, descriptor, _content);
    SetSize(material, surface.Size);
    return material;
  }

  /// <summary>Sets the metres per repeat of all maps of a material.</summary>
  /// <param name="material">Material.</param>
  /// <param name="metres">Metres.</param>
  public static void SetSize(Material material, float metres) => material.Passes[0].Parameters.Set(SpikeWorldTilingKeys.TextureSize, metres);

  /// <inheritdoc />
  public void Dispose()
  {
    _vertices.Dispose();
    _indices.Dispose();
  }

  /// <summary>Adds texture and sampler to a shader node, in the order of the shader's parameters.</summary>
  /// <typeparam name="TNode">Kind of node.</typeparam>
  /// <param name="node">Node.</param>
  /// <param name="texture">Texture.</param>
  /// <param name="filter">Filter.</param>
  /// <returns>The node.</returns>
  private static TNode Fill<TNode>(TNode node, Texture texture, TextureFilter filter) where TNode : ComputeNode
  {
    var parameter = new ComputeColorParameterTexture();
    parameter.Texture.Texture = texture;
    ComputeColorParameters generics = node switch
    {
      ComputeShaderClassColor color => color.Generics,
      ComputeShaderClassScalar scalar => scalar.Generics,
      _ => throw new ArgumentException("Unexpected node."),
    };
    generics.Add("TTexture", parameter);
    generics.Add("TSampler", new ComputeColorParameterSampler { Filtering = filter });
    return node;
  }
}
