using System;
using System.Collections.Generic;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Graphics;
using Stride.Graphics.GeometricPrimitives;
using Stride.Rendering;
using Stride.Rendering.ProceduralModels;
using Buffer = Stride.Graphics.Buffer;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Shared meshes of the level realization. Every box is the same unit cube, sized through its
/// transform scale and given its own material per entity (see <c>Docs/STRIDE-RENDERING.md</c>).
/// </summary>
/// <remarks>Owns the GPU buffers of the generated models and disposes them.</remarks>
public sealed class LevelMeshes : IDisposable
{
  /// <summary>Services used to generate procedural models.</summary>
  private readonly IServiceRegistry _services;

  /// <summary>GPU buffers of the generated models, disposed in <see cref="Dispose"/>.</summary>
  private readonly List<Buffer> _ownedBuffers = [];

  /// <summary>Unit cube; null until first requested.</summary>
  private Model? _unitCube;

  /// <summary>Unit two-sided pane; null until first requested.</summary>
  private Model? _unitPane;

  /// <summary>Unit capsule; null until first requested.</summary>
  private Model? _unitCapsule;

  /// <summary>Unit cylinder; null until first requested.</summary>
  private Model? _unitCylinder;

  /// <summary>Unit cone; null until first requested.</summary>
  private Model? _unitCone;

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
  public LevelMeshes(IServiceRegistry services)
  {
    _services = services ?? throw new ArgumentNullException(nameof(services));
  }

  /// <summary>
  /// Unit cube: 1 × 1 × 1 m, centred on its origin, one material slot (index 0).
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
  /// Unit pane: a flat 1 × 1 m rectangle in local X/Y (normal along local Z), centred on its origin, made of two
  /// faces back to back so it is visible from both sides; no thickness, so neighbouring panes meet without a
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
  /// Unit capsule: radius 0.5, 1 m between its sphere centres, so it spans 1 × 2 × 1 m along Y; centred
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
  /// Unit cylinder: diameter 1, height 1 along Y, centred on its origin; one material slot (index 0).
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
  /// Unit cone: base diameter 1, height 1 along Y with the tip at +Y, centred on its origin; one material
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
  /// Builds a line model: each pair of points is one segment, drawn 1 pixel wide (Direct3D has no line width).
  /// One material slot (index 0); override it per entity. The model is owned by this mesh set.
  /// </summary>
  /// <param name="segmentEnds">Segment end points in model space, two per segment.</param>
  /// <returns>Line model.</returns>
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
    _unitPane = null;
    _unitCapsule = null;
    _unitCylinder = null;
    _unitCone = null;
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
