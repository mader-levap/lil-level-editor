using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.Effects;
using Stride.Engine;
using Stride.Rendering.Compositing;
using Stride.Rendering.Images;

namespace LostInLimbo.LevelEditor.Services.Lighting;

/// <summary>
/// Switches what surrounds and lights the level in the 3D view. The level's own lights are the same in every scene lighting.
/// </summary>
public interface ISceneLightingService
{
  /// <summary>Current scene lighting. Setting it changes the next frame.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value set is not a member of the enumeration.</exception>
  EnSceneLighting Lighting { get; set; }
}

/// <summary>
/// Default <see cref="ISceneLightingService"/>: switches backgrounds and lights of the scene, found by the names of their entities,
/// and the tone mapping of the graphics compositor.
/// </summary>
/// <remarks>
/// Nothing is changed before <see cref="Lighting"/> is set for the first time. Daylight looks as set in the scene and compositor
/// assets. Game thread only.
/// </remarks>
public sealed class SceneLightingService : GameServiceBase, ISceneLightingService
{
  /// <summary>Entity with the daylight's background and sky light.</summary>
  public const string SkyEntityName = "Skybox";

  /// <summary>Entity with the sun.</summary>
  public const string SunEntityName = "Directional light";

  /// <summary>Entity with the background of the dark void.</summary>
  public const string DarkEntityName = "Darkbox";

  /// <summary>Entity with the background of the bloody red sky and its weak red light.</summary>
  public const string BloodEntityName = "Bloodbox";

  /// <summary>
  /// Exposure of the dark void: the image is multiplied by 2 to this power. It is fixed, since an adapting one would brighten the
  /// level the more, the more of the void is in view.
  /// </summary>
  public const float DarkExposure = -1.5f;

  /// <summary>Exposure under the bloody red sky, fixed like <see cref="DarkExposure"/>. It changes the sky and the level's lights alike.</summary>
  public const float BloodExposure = -1.5f;

  /// <summary>
  /// What makes up each scene lighting: the entity with its background (and light, if any), and its fixed exposure; null for one
  /// that adapts. The sun is there only in daylight.
  /// </summary>
  private static readonly IReadOnlyDictionary<EnSceneLighting, (string EntityName, float? Exposure)> Parts =
    new Dictionary<EnSceneLighting, (string EntityName, float? Exposure)>
    {
      [EnSceneLighting.Daylight] = (SkyEntityName, null),
      [EnSceneLighting.Darkbox] = (DarkEntityName, DarkExposure),
      [EnSceneLighting.Bloodbox] = (BloodEntityName, BloodExposure),
    };

  /// <summary>Returns the scene; null while there is none.</summary>
  private readonly Func<Scene?> _getScene;

  /// <summary>Returns the compositor's root renderer; null while there is none.</summary>
  private readonly Func<ISceneRenderer?> _getRenderer;

  /// <summary>Backing field of <see cref="Lighting"/>.</summary>
  private EnSceneLighting _lighting = EnSceneLighting.Daylight;

  /// <summary>Whether <see cref="_lighting"/> was applied completely.</summary>
  private bool _isApplied;

  /// <summary>Whether missing parts were reported.</summary>
  private bool _isMissingReported;

  /// <summary>The compositor's own tone mapping, used for daylight; null until found.</summary>
  private ToneMap? _daylightToneMap;

  /// <summary>
  /// Tone mappings of the scene lightings with a fixed exposure, copies of <see cref="_daylightToneMap"/>; empty until that is found.
  /// </summary>
  private readonly Dictionary<EnSceneLighting, ToneMap> _fixedToneMaps = [];

  /// <summary>
  /// Creates the service.
  /// </summary>
  /// <param name="getScene">Returns the scene, null while there is none. Called when the light is set.</param>
  /// <param name="getRenderer">Returns the compositor's root renderer, null while there is none. Called when the light is set.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public SceneLightingService(Func<Scene?> getScene, Func<ISceneRenderer?> getRenderer)
  {
    _getScene = getScene ?? throw new ArgumentNullException(nameof(getScene));
    _getRenderer = getRenderer ?? throw new ArgumentNullException(nameof(getRenderer));
  }

  /// <inheritdoc />
  public EnSceneLighting Lighting
  {
    get => _lighting;
    set
    {
      if (!Parts.ContainsKey(value)) throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown scene lighting.");
      if (_isApplied && _lighting == value) return;
      _lighting = value;
      Apply();
    }
  }

  /// <summary>
  /// Switches everything that can be found. Only the first time something is missing is reported; the next change tries again.
  /// </summary>
  private void Apply()
  {
    var missing = new List<string>();
    Scene? scene = _getScene();
    // Only one background may be on: Stride draws the first one it finds.
    foreach ((EnSceneLighting lighting, (string entityName, _)) in Parts) SwitchEntity(entityName, lighting == _lighting);
    SwitchEntity(SunEntityName, _lighting == EnSceneLighting.Daylight);
    if (!TrySwitchToneMap()) missing.Add("the tone mapping of the graphics compositor");

    _isApplied = missing.Count == 0;
    if (_isApplied || _isMissingReported) return;
    Log.Warning($"Scene lighting can't be switched completely, missing: {string.Join(", ", missing)}.");
    _isMissingReported = true;

    void SwitchEntity(string name, bool enabled)
    {
      if (FindEntity(scene, name) is not { } entity)
      {
        missing.Add($"entity \"{name}\"");
        return;
      }
      entity.Enable<BackgroundComponent>(enabled);
      entity.Enable<LightComponent>(enabled);
    }
  }

  /// <summary>
  /// Finds an entity by name, those nearer to the scene's root first.
  /// </summary>
  /// <param name="scene">Scene to search; null gives null.</param>
  /// <param name="name">Name of the entity.</param>
  /// <returns>The entity; null when there is none.</returns>
  private static Entity? FindEntity(Scene? scene, string name)
  {
    if (scene == null) return null;
    var waiting = new Queue<Entity>(scene.Entities);
    while (waiting.TryDequeue(out Entity? entity))
    {
      if (entity.Name == name) return entity;
      foreach (TransformComponent child in entity.Transform.Children) waiting.Enqueue(child.Entity);
    }
    return null;
  }

  /// <summary>
  /// Puts the tone mapping of the current light into the post effects. It is replaced as a whole, because Stride goes on using the
  /// old exposure when only <see cref="ToneMap.AutoExposure"/> of the one in use is changed.
  /// </summary>
  /// <returns>False when there is no tone mapping.</returns>
  private bool TrySwitchToneMap()
  {
    if (PostEffectsFinder.Find(_getRenderer())?.ColorTransforms.Transforms is not { } transforms) return false;
    for (int index = 0; index < transforms.Count; index++)
    {
      if (transforms[index] is not ToneMap current) continue;
      if (_daylightToneMap == null || !ReferenceEquals(current, _daylightToneMap) && !_fixedToneMaps.ContainsValue(current))
      {
        _daylightToneMap = current;
        foreach ((EnSceneLighting lighting, (_, float? exposure)) in Parts)
        {
          if (exposure is { } value) _fixedToneMaps[lighting] = CreateFixedToneMap(current, value);
        }
      }
      ToneMap wanted = _fixedToneMaps.GetValueOrDefault(_lighting, _daylightToneMap);
      if (!ReferenceEquals(current, wanted)) transforms[index] = wanted;
      return true;
    }
    return false;
  }

  /// <summary>
  /// Copies a tone mapping, but with a fixed exposure.
  /// </summary>
  /// <param name="source">Tone mapping to copy.</param>
  /// <param name="exposure">Exposure.</param>
  /// <returns>The copy; it shares the operator.</returns>
  private static ToneMap CreateFixedToneMap(ToneMap source, float exposure) => new()
  {
    Enabled = source.Enabled,
    Operator = source.Operator,
    AutoKeyValue = source.AutoKeyValue,
    KeyValue = source.KeyValue,
    AutoExposure = false,
    Exposure = exposure,
    TemporalAdaptation = source.TemporalAdaptation,
    AdaptationRate = source.AdaptationRate,
    UseLocalLuminance = source.UseLocalLuminance,
    LuminanceLocalFactor = source.LuminanceLocalFactor,
    Contrast = source.Contrast,
    Brightness = source.Brightness,
  };
}
