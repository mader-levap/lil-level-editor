using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Graphics;
using Stride.Graphics.GeometricPrimitives;
using Stride.Rendering;
using Stride.Rendering.ProceduralModels;
using Buffer = Stride.Graphics.Buffer;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Shared meshes of the level realization. Every box is the same unit cube, sized through its transform scale and given
/// its own material per entity (see <c>Docs/Stride/STRIDE-RENDERING.md</c>, section 2); flat rectangles are instances of
/// one unit rectangle.
/// </summary>
/// <remarks>Owns the GPU buffers of the generated models and disposes them.</remarks>
public sealed class LevelMeshes : IDisposable
{
  /// <summary>Vertex of <see cref="UnitRectangle"/>. The order of the fields is that of <see cref="RectangleLayout"/>.</summary>
  /// <param name="Position">Position, meters.</param>
  /// <param name="Normal">Normal.</param>
  /// <param name="TextureCoordinate">Texture coordinates, from the top left corner.</param>
  /// <param name="Tangent">Tangent for normal maps; W = handedness.</param>
  [StructLayout(LayoutKind.Sequential, Pack = 4)]
  private readonly record struct RectangleVertex(Vector3 Position, Vector3 Normal, Vector2 TextureCoordinate, Vector4 Tangent);

  /// <summary>Layout of <see cref="RectangleVertex"/>.</summary>
  private static readonly VertexDeclaration RectangleLayout = new(VertexElement.Position<Vector3>(), VertexElement.Normal<Vector3>(),
    VertexElement.TextureCoordinate<Vector2>(), VertexElement.Tangent<Vector4>());

  /// <summary>Services used to generate procedural models.</summary>
  private readonly IServiceRegistry _services;

  /// <summary>GPU buffers of the generated models, disposed in <see cref="Dispose"/>.</summary>
  private readonly List<Buffer> _ownedBuffers = [];

  /// <summary>Unit cube; null until first requested.</summary>
  private Model? _unitCube;

  /// <summary>Unit cube with one material slot per axis; null until first requested.</summary>
  private Model? _unitCubeByAxis;

  /// <summary>Unit two-sided pane; null until first requested.</summary>
  private Model? _unitPane;

  /// <summary>Unit capsule; null until first requested.</summary>
  private Model? _unitCapsule;

  /// <summary>Unit sphere; null until first requested.</summary>
  private Model? _unitSphere;

  /// <summary>Unit cylinder; null until first requested.</summary>
  private Model? _unitCylinder;

  /// <summary>Unit cone; null until first requested.</summary>
  private Model? _unitCone;

  /// <summary>Unit wire cube; null until first requested.</summary>
  private Model? _unitWireCube;

  /// <summary>Unit rectangle for instancing; null until first requested.</summary>
  private Model? _unitRectangle;

  /// <summary>Radius of the unit round meshes (diameter 1).</summary>
  private const float UnitRadius = 0.5f;

  /// <summary>Length or height of the unit round meshes along their axis.</summary>
  private const float UnitLength = 1.0f;

  /// <summary>Whether <see cref="Dispose"/> has run.</summary>
  private bool _disposed;

  /// <summary>
  /// Creates the mesh set. Models are generated on first use (the graphics device must exist by then).
  /// </summary>
  /// <param name="services">Game services.</param>
  /// <exception cref="ArgumentNullException"><paramref name="services"/> is null.</exception>
  public LevelMeshes(IServiceRegistry services)
  {
    _services = services ?? throw new ArgumentNullException(nameof(services));
  }

  /// <summary>
  /// Unit cube: 1 × 1 × 1 m, centered on its origin, one material slot (index 0).
  /// </summary>
  /// <exception cref="ObjectDisposedException">The mesh set was disposed.</exception>
  public Model UnitCube
  {
    get
    {
      ObjectDisposedException.ThrowIf(_disposed, this);
      _unitCube ??= Generate(new CubeProceduralModel { Size = Vector3.One });
      return _unitCube;
    }
  }

  /// <summary>
  /// Unit cube like <see cref="UnitCube"/>, but with three meshes, one per material slot, so each pair of opposite
  /// sides can take its own material (notch fillers whose finishes differ). Slots follow <b>library</b> axes
  /// (<see cref="AxisCubeSplit"/>): 0 = sides perpendicular to library X (Stride X), 1 = library Y (Stride Z),
  /// 2 = library Z (Stride Y). Override all three per entity; the shared model stays untouched.
  /// </summary>
  /// <exception cref="InvalidOperationException">The graphics device does not exist yet.</exception>
  /// <exception cref="ObjectDisposedException">The mesh set was disposed.</exception>
  public Model UnitCubeByAxis
  {
    get
    {
      ObjectDisposedException.ThrowIf(_disposed, this);
      _unitCubeByAxis ??= CreateCubeByAxis();
      return _unitCubeByAxis;
    }
  }

  /// <summary>
  /// Unit pane: a flat 1 × 1 m rectangle in local X/Y (normal along local Z), centered on its origin, made of two
  /// faces back to back so it is visible from both sides; no thickness, so neighboring panes meet without a
  /// visible seam (glass). One material slot (index 0).
  /// </summary>
  /// <exception cref="ObjectDisposedException">The mesh set was disposed.</exception>
  public Model UnitPane
  {
    get
    {
      ObjectDisposedException.ThrowIf(_disposed, this);
      _unitPane ??= Generate(new PlaneProceduralModel
      {
        Size = Vector2.One,
        Normal = NormalDirection.UpZ,
        GenerateBackFace = true,
      });
      return _unitPane;
    }
  }

  /// <summary>
  /// Unit rectangle for instanced groups (<see cref="LevelEntities.SpawnRectangles"/>): the shape of
  /// <see cref="Conversion.UnitRectangle"/>, seen from its front only, with the bounds of a unit cube. One material slot
  /// (index 0).
  /// </summary>
  /// <exception cref="InvalidOperationException">The graphics device does not exist yet.</exception>
  /// <exception cref="ObjectDisposedException">The mesh set was disposed.</exception>
  public Model UnitRectangle
  {
    get
    {
      ObjectDisposedException.ThrowIf(_disposed, this);
      _unitRectangle ??= CreateRectangle();
      return _unitRectangle;
    }
  }

  /// <summary>
  /// Creates the instances of one group of <see cref="UnitRectangle"/>s. They belong to the caller, not to this mesh set.
  /// </summary>
  /// <param name="rectangles">Placements, Stride coordinates; at least one.</param>
  /// <returns>The instances; free them with <see cref="LevelEntities.ReleaseInstances"/> once their entity is removed.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="rectangles"/> is null.</exception>
  /// <exception cref="ArgumentException">There are no rectangles.</exception>
  /// <exception cref="InvalidOperationException">The graphics device does not exist yet.</exception>
  /// <exception cref="ObjectDisposedException">The mesh set was disposed.</exception>
  public RectangleInstances CreateInstances(IReadOnlyList<LevelRectangle> rectangles)
  {
    ObjectDisposedException.ThrowIf(_disposed, this);
    GraphicsDevice graphicsDevice = _services.GetService<IGraphicsDeviceService>()?.GraphicsDevice
      ?? throw new InvalidOperationException("LevelMeshes: the graphics device does not exist yet.");
    return new RectangleInstances(graphicsDevice, rectangles);
  }

  /// <summary>
  /// Unit capsule: radius 0.5, 1 m between its sphere centers, so it spans 1 × 2 × 1 m along Y; centered
  /// on its origin; one material slot (index 0).
  /// </summary>
  /// <exception cref="ObjectDisposedException">The mesh set was disposed.</exception>
  public Model UnitCapsule
  {
    get
    {
      ObjectDisposedException.ThrowIf(_disposed, this);
      _unitCapsule ??= Generate(new CapsuleProceduralModel { Radius = UnitRadius, Length = UnitLength });
      return _unitCapsule;
    }
  }

  /// <summary>
  /// Unit sphere: diameter 1, centered on its origin; one material slot (index 0).
  /// </summary>
  /// <exception cref="ObjectDisposedException">The mesh set was disposed.</exception>
  public Model UnitSphere
  {
    get
    {
      ObjectDisposedException.ThrowIf(_disposed, this);
      _unitSphere ??= Generate(new SphereProceduralModel { Radius = UnitRadius });
      return _unitSphere;
    }
  }

  /// <summary>
  /// Unit cylinder: diameter 1, height 1 along Y, centered on its origin; one material slot (index 0).
  /// </summary>
  /// <exception cref="ObjectDisposedException">The mesh set was disposed.</exception>
  public Model UnitCylinder
  {
    get
    {
      ObjectDisposedException.ThrowIf(_disposed, this);
      _unitCylinder ??= Generate(new CylinderProceduralModel { Radius = UnitRadius, Height = UnitLength });
      return _unitCylinder;
    }
  }

  /// <summary>
  /// Unit cone: base diameter 1, height 1 along Y with the tip at +Y, centered on its origin; one material
  /// slot (index 0).
  /// </summary>
  /// <exception cref="ObjectDisposedException">The mesh set was disposed.</exception>
  public Model UnitCone
  {
    get
    {
      ObjectDisposedException.ThrowIf(_disposed, this);
      _unitCone ??= Generate(new ConeProceduralModel { Radius = UnitRadius, Height = UnitLength });
      return _unitCone;
    }
  }

  /// <summary>
  /// Unit wire cube: the 12 edges of the unit cube (1 × 1 × 1 m, centered on its origin) as 1-pixel lines, sized
  /// through the transform scale like <see cref="UnitCube"/> (overlay boxes). One material slot (index 0); use an
  /// unlit material.
  /// </summary>
  /// <exception cref="InvalidOperationException">The graphics device does not exist yet.</exception>
  /// <exception cref="ObjectDisposedException">The mesh set was disposed.</exception>
  public Model UnitWireCube
  {
    get
    {
      ObjectDisposedException.ThrowIf(_disposed, this);
      _unitWireCube ??= CreateLines(WireBoxEdges.UnitCube);
      return _unitWireCube;
    }
  }

  /// <summary>
  /// Builds a line model: each pair of points is one segment, drawn 1 pixel wide (Direct3D has no line width).
  /// One material slot (index 0); override it per entity. The model is owned by this mesh set.
  /// </summary>
  /// <param name="segmentEnds">Segment end points in model space, two per segment.</param>
  /// <returns>Line model.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="segmentEnds"/> is null.</exception>
  /// <exception cref="ArgumentException">No points, or an odd number of points.</exception>
  /// <exception cref="InvalidOperationException">The graphics device does not exist yet.</exception>
  /// <exception cref="ObjectDisposedException">The mesh set was disposed.</exception>
  public Model CreateLines(IReadOnlyList<Vector3> segmentEnds)
  {
    ObjectDisposedException.ThrowIf(_disposed, this);
    ArgumentNullException.ThrowIfNull(segmentEnds);
    if (segmentEnds.Count == 0 || segmentEnds.Count % 2 != 0)
    {
      throw new ArgumentException("Line points must come in pairs (at least one segment).", nameof(segmentEnds));
    }

    GraphicsDevice graphicsDevice = _services.GetService<IGraphicsDeviceService>()?.GraphicsDevice
      ?? throw new InvalidOperationException("LevelMeshes: the graphics device does not exist yet.");

    var vertices = new VertexPositionNormalTexture[segmentEnds.Count];
    var minimum = new Vector3(float.MaxValue);
    var maximum = new Vector3(float.MinValue);
    for (int index = 0; index < segmentEnds.Count; index++)
    {
      Vector3 point = segmentEnds[index];
      // Lines have no meaningful normal; up is used (line materials are unlit anyway).
      vertices[index] = new VertexPositionNormalTexture(point, Vector3.UnitY, Vector2.Zero);
      minimum = Vector3.Min(minimum, point);
      maximum = Vector3.Max(maximum, point);
    }
    var bounds = new BoundingBox(minimum, maximum);

    Buffer vertexBuffer = Buffer.Vertex.New(graphicsDevice, vertices, GraphicsResourceUsage.Immutable);
    _ownedBuffers.Add(vertexBuffer);

    var mesh = new Mesh
    {
      Draw = new MeshDraw
      {
        PrimitiveType = PrimitiveType.LineList,
        DrawCount = vertices.Length,
        VertexBuffers = [new VertexBufferBinding(vertexBuffer, VertexPositionNormalTexture.Layout, vertices.Length)],
      },
      // Needed for frustum culling; a mesh without bounds is culled away.
      BoundingBox = bounds,
      MaterialIndex = 0,
    };

    var model = new Model();
    model.Meshes.Add(mesh);
    model.Materials.Add(new MaterialInstance());
    return model;
  }

  /// <summary>
  /// Disposes the GPU buffers of all generated models. Entities must no longer use them.
  /// </summary>
  public void Dispose()
  {
    if (_disposed) return;
    _disposed = true;

    foreach (Buffer buffer in _ownedBuffers) buffer.Dispose();
    _ownedBuffers.Clear();
    _unitCube = null;
    _unitCubeByAxis = null;
    _unitPane = null;
    _unitCapsule = null;
    _unitSphere = null;
    _unitCylinder = null;
    _unitCone = null;
    _unitWireCube = null;
    _unitRectangle = null;
  }

  /// <summary>
  /// Builds <see cref="UnitCubeByAxis"/>: Stride's own cube data (winding and normals as <see cref="UnitCube"/>), its
  /// triangles regrouped per axis, one shared vertex and index buffer, and three meshes drawing one run each.
  /// </summary>
  /// <returns>The model; its buffers are owned by this mesh set.</returns>
  /// <exception cref="InvalidOperationException">The graphics device does not exist yet.</exception>
  private Model CreateCubeByAxis()
  {
    GraphicsDevice graphicsDevice = _services.GetService<IGraphicsDeviceService>()?.GraphicsDevice
      ?? throw new InvalidOperationException("LevelMeshes: the graphics device does not exist yet.");

    GeometricMeshData<VertexPositionNormalTexture> data = GeometricPrimitive.Cube.New(Vector3.One, toLeftHanded: false);
    var normals = new Vector3[data.Vertices.Length];
    for (int index = 0; index < normals.Length; index++) normals[index] = data.Vertices[index].Normal;
    AxisCubeSplitResult split = AxisCubeSplit.Split(normals, data.Indices);

    Buffer vertexBuffer = Buffer.Vertex.New(graphicsDevice, data.Vertices, GraphicsResourceUsage.Immutable);
    _ownedBuffers.Add(vertexBuffer);
    Buffer indexBuffer = Buffer.Index.New(graphicsDevice, split.Indices, GraphicsResourceUsage.Immutable);
    _ownedBuffers.Add(indexBuffer);

    var bounds = new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f));
    var model = new Model();
    for (int slot = 0; slot < AxisCubeSplit.SlotCount; slot++)
    {
      IndexRun run = split.Runs[slot];
      model.Meshes.Add(new Mesh
      {
        Draw = new MeshDraw
        {
          PrimitiveType = PrimitiveType.TriangleList,
          StartLocation = run.Start,
          DrawCount = run.Count,
          VertexBuffers = [new VertexBufferBinding(vertexBuffer, VertexPositionNormalTexture.Layout, data.Vertices.Length)],
          IndexBuffer = new IndexBufferBinding(indexBuffer, is32Bit: true, split.Indices.Length),
        },
        // Needed for frustum culling; a mesh without bounds is culled away.
        BoundingBox = bounds,
        MaterialIndex = slot,
      });
      model.Materials.Add(new MaterialInstance());
    }
    return model;
  }

  /// <summary>
  /// Builds <see cref="UnitRectangle"/>.
  /// </summary>
  /// <returns>The model; its buffers are owned by this mesh set.</returns>
  /// <exception cref="InvalidOperationException">The graphics device does not exist yet.</exception>
  private Model CreateRectangle()
  {
    GraphicsDevice graphicsDevice = _services.GetService<IGraphicsDeviceService>()?.GraphicsDevice
      ?? throw new InvalidOperationException("LevelMeshes: the graphics device does not exist yet.");

    // Texture coordinates run from the top left corner, like an image.
    RectangleVertex[] vertices = Conversion.UnitRectangle.Corners
      .Select(corner => new RectangleVertex(corner, Conversion.UnitRectangle.Normal, new Vector2(corner.X + 0.5f, 0.5f - corner.Y),
                                            Conversion.UnitRectangle.Tangent))
      .ToArray();
    ushort[] indices = [.. Conversion.UnitRectangle.Indices];
    Buffer vertexBuffer = Buffer.Vertex.New(graphicsDevice, vertices, GraphicsResourceUsage.Immutable);
    _ownedBuffers.Add(vertexBuffer);
    Buffer indexBuffer = Buffer.Index.New(graphicsDevice, indices, GraphicsResourceUsage.Immutable);
    _ownedBuffers.Add(indexBuffer);

    var model = new Model();
    model.Meshes.Add(new Mesh
    {
      Draw = new MeshDraw
      {
        PrimitiveType = PrimitiveType.TriangleList,
        DrawCount = indices.Length,
        VertexBuffers = [new VertexBufferBinding(vertexBuffer, RectangleLayout, vertices.Length)],
        IndexBuffer = new IndexBufferBinding(indexBuffer, is32Bit: false, indices.Length),
      },
      BoundingBox = Conversion.UnitRectangle.MeshBounds,
      MaterialIndex = 0,
    });
    model.Materials.Add(new MaterialInstance());
    return model;
  }

  /// <summary>
  /// Generates a procedural model and takes ownership of its GPU buffers.
  /// </summary>
  /// <param name="proceduralModel">Procedural model description.</param>
  /// <returns>Generated model.</returns>
  private Model Generate(PrimitiveProceduralModelBase proceduralModel)
  {
    Model model = proceduralModel.Generate(_services);
    foreach (Mesh mesh in model.Meshes)
    {
      foreach (VertexBufferBinding binding in mesh.Draw.VertexBuffers) _ownedBuffers.Add(binding.Buffer);
      if (mesh.Draw.IndexBuffer != null) _ownedBuffers.Add(mesh.Draw.IndexBuffer.Buffer);
    }
    return model;
  }
}
