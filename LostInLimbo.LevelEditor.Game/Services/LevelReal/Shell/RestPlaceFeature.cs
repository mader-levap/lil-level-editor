using System;
using System.Linq;
using System.Runtime.InteropServices;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering;
using Stride.Rendering.Compositing;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Tells the shader of damaged models (<c>WearModel</c>) where each model rests. Its damage lies at another place on each object, which follows
/// from where the object is. Without this it would change all the time while something moves, such as a drawer or a falling cup.
/// </summary>
public sealed class RestPlaceFeature : SubRenderFeature
{
  /// <summary>Place of the value among those that each draw has.</summary>
  private ConstantBufferOffsetReference _restPlace;

  /// <summary>Where the value of each object is kept from <see cref="Extract"/> to <see cref="Prepare"/>.</summary>
  private ObjectPropertyKey<Vector3> _restPlaces;

  /// <summary>
  /// Adds this to what draws the level.
  /// </summary>
  /// <param name="compositor">The compositor.</param>
  /// <returns>Whether there was something to add it to, without one already.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="compositor"/> is null.</exception>
  public static bool AddTo(GraphicsCompositor compositor)
  {
    ArgumentNullException.ThrowIfNull(compositor);
    MeshRenderFeature? meshes = compositor.RenderFeatures.OfType<MeshRenderFeature>().FirstOrDefault();
    if (meshes == null || meshes.RenderFeatures.OfType<RestPlaceFeature>().Any()) return false;
    meshes.RenderFeatures.Add(new RestPlaceFeature());
    return true;
  }

  /// <summary>
  /// Finds out which place decides about the damage of a model: where it was spawned, if that is known (<see cref="RestPlaceComponent"/>).
  /// </summary>
  /// <param name="model">Entity of the model; null when it isn't known.</param>
  /// <param name="current">Where it is now, in the level; the answer for a model that remembers nothing.</param>
  /// <returns>Place in the level. It stays exactly the same while a model that remembers it moves.</returns>
  public static Vector3 Of(Entity? model, Vector3 current) => model?.Get<RestPlaceComponent>()?.Place ?? current;

  /// <inheritdoc />
  protected override void InitializeCore()
  {
    base.InitializeCore();
    _restPlaces = RootRenderFeature.RenderData.CreateObjectKey<Vector3>();
    _restPlace = ((RootEffectRenderFeature)RootRenderFeature).CreateDrawCBufferOffsetSlot(WearModelKeys.RestPlace.Name);
  }

  /// <inheritdoc />
  public override void Extract()
  {
    ObjectPropertyData<Vector3> places = RootRenderFeature.RenderData.GetData(_restPlaces);
    foreach (ObjectNodeReference reference in RootRenderFeature.ObjectNodeReferences)
    {
      if (RootRenderFeature.GetObjectNode(reference).RenderObject is not RenderMesh mesh) continue;
      places[reference] = Of((mesh.Source as ModelComponent)?.Entity, mesh.World.TranslationVector);
    }
  }

  /// <inheritdoc />
  public override void Prepare(RenderDrawContext context)
  {
    ObjectPropertyData<Vector3> places = RootRenderFeature.RenderData.GetData(_restPlaces);
    foreach (RenderNode node in RootRenderFeature.RenderNodes)
    {
      // Only shaders that ask for the value have a place for it.
      if (node.RenderEffect.Reflection?.PerDrawLayout is not { } layout) continue;
      int offset = layout.GetConstantBufferOffset(_restPlace);
      if (offset < 0) continue;
      Vector3 place = places[node.RenderObject.ObjectNode];
      for (int axis = 0; axis < 3; axis++) Marshal.WriteInt32(node.Resources.ConstantBuffer.Data, offset + axis * sizeof(float), BitConverter.SingleToInt32Bits(place[axis]));
    }
  }
}
