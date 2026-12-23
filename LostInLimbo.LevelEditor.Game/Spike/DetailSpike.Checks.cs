using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelGen.Data.Prop;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Colors;
using Stride.Rendering.Compositing;
using Stride.Rendering.Images;
using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Spike;

/// <summary>The checks of the spike; each writes its numbers to the report and saves the images worth looking at.</summary>
public sealed partial class DetailSpike
{
  /// <summary>Largest channel difference still counted as equal.</summary>
  private const int Tolerance = 2;

  /// <summary>The six directions a rectangle can face.</summary>
  private static readonly Vector3[] Directions =
    [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];

  /// <summary>Tint of the facade.</summary>
  private static readonly Color FacadeTint = new(170, 160, 145);

  /// <summary>Tint of the wooden floor.</summary>
  private static readonly Color WoodTint = new(150, 105, 65);

  /// <summary>White colour image.</summary>
  private Texture _white = default!;

  /// <summary>Normal map without relief.</summary>
  private Texture _flat = default!;

  /// <summary>Roughness 0.7, as today's glossiness of 0.3.</summary>
  private Texture _today = default!;

  /// <summary>Surface with neutral maps.</summary>
  private SpikeSurface _neutral = default!;

  /// <summary>The bricks.</summary>
  private SpikeSurface _facade = default!;

  /// <summary>The planks.</summary>
  private SpikeSurface _wood = default!;

  /// <summary>Runs all checks, or those named in the variable LIL_SPIKE_ONLY (comma-separated numbers).</summary>
  private async Task RunChecks()
  {
    _white = SpikeMaps.Plain(GraphicsDevice, Color.White, EnSpikeMap.Color);
    _flat = SpikeMaps.Plain(GraphicsDevice, new Color(128, 128, 255), EnSpikeMap.Data);
    _today = SpikeMaps.Plain(GraphicsDevice, new Color(179, 179, 179), EnSpikeMap.Data);
    _neutral = new SpikeSurface(_white, _flat, _today, SpikeMaps.Plain(GraphicsDevice, Color.White, EnSpikeMap.Data));
    _facade = Load("Facade", 1.0f, FacadeTint);
    _wood = Load("FloorWood", 2.0f, WoodTint);
    (int Number, Func<Task> Run)[] checks =
    [
      (1, CheckShaders), (2, CheckNeutral), (3, CheckDirection), (4, CheckStrips), (5, CheckRoughness), (6, CheckSpecular),
      (7, CheckOcclusion), (8, CheckScreenSpaceOcclusion), (9, CheckFlicker), (10, CheckCost), (11, CheckBothMaps),
    ];
    string[]? only = Environment.GetEnvironmentVariable("LIL_SPIKE_ONLY")?.Split(',');
    foreach ((int number, Func<Task> run) in checks)
    {
      if (only != null && !only.Contains(number.ToString())) continue;
      var watch = Stopwatch.StartNew();
      await run();
      SetLights(sun: true, sky: true);
      RestoreSun();
      SetExposure(Exposure);
      SetAntialiasing(true);
      Report($"  (check {number} took {watch.Elapsed.TotalSeconds:0.0} s)");
    }
  }

  #region Checks

  /// <summary>1: the shaders compile, and one texture size holds for all four maps.</summary>
  private async Task CheckShaders()
  {
    Look(new Vector3(0.0f, 1.0f, 3.0f), new Vector3(0.0f, 1.0f, 0.0f));
    IReadOnlyList<LevelRectangle> wall = Wall(new Vector3(-1, 0, 0), [1, 1], [1, 1]);
    SpikeSurface[] all =
    [
      _facade, _facade with { IsUnscaled = false }, _facade with { IsGreenUp = false }, _facade with { Specular = _today },
    ];
    var watch = Stopwatch.StartNew();
    foreach (SpikeSurface surface in all)
    {
      Entity[] shown = Show(_surfaces.Group(wall, _surfaces.Create(surface)));
      double lastChange = 0.0, start = watch.Elapsed.TotalSeconds;
      Color[]? previous = null;
      while (watch.Elapsed.TotalSeconds - start < Math.Max(3.0, lastChange + 3.0))
      {
        Color[] image = await Capture(settle: 2);
        if (previous != null && Compare(previous, image).Pixels > 0) lastChange = watch.Elapsed.TotalSeconds - start;
        previous = image;
      }
      Report($"1 shaders: image stopped changing after {lastChange:0.0} s");
      Hide(shown);
    }

    SetAntialiasing(false);
    foreach ((string name, SpikeSurface surface) in new[]
    {
      ("colour", _neutral with { Color = _facade.Color }), ("normal", _neutral with { Normal = _facade.Normal }),
      ("occlusion", _neutral with { Occlusion = _facade.Occlusion }), ("all", _facade),
    })
    {
      Material material = _surfaces.Create(surface);
      Entity[] shown = Show(_surfaces.Group(wall, material));
      Color[] one = await Capture($"01-size-1-{name}");
      SpikeSurfaces.SetSize(material, 2.0f);
      Color[] two = await Capture($"01-size-2-{name}", settle: 1);
      Hide(shown);
      Report($"1 texture size 1 -> 2, {name}: {Compare(one, two)}");
    }

    // Roughness shows only in a highlight: a dark floor with a lamp mirrored in it.
    SetLights(sun: false, sky: false);
    SetExposure(1.0f);
    Look(new Vector3(0.0f, 1.0f, 1.5f), new Vector3(0.0f, 0.0f, -1.0f));
    Material rough = _surfaces.Create(_neutral with { Tint = new Color(40, 40, 40), Roughness = _wood.Roughness });
    Entity[] floor = Show(_surfaces.Group(Floor(new Vector3(-2, 0, 1), 4, 4), rough), Lamp(new Vector3(0.0f, 1.0f, -2.0f), 10.0f));
    Color[] small = await Capture("01-size-1-roughness");
    SpikeSurfaces.SetSize(rough, 2.0f);
    Color[] large = await Capture("01-size-2-roughness", settle: 1);
    Hide(floor);
    Report($"1 texture size 1 -> 2, roughness: {Compare(small, large)}");
  }

  /// <summary>2: neutral maps against today's textured material, on a box seen from three sides.</summary>
  private async Task CheckNeutral()
  {
    SetAntialiasing(false);
    var center = new Vector3(3.0f, 2.0f, -4.0f);
    LevelRectangle[] box = [.. Directions.Select(direction => new LevelRectangle(center + direction * 0.5f, direction, 1.0f, 1.0f))];
    Material today = _materials.GetTextured("Facade.png", 1.0f, FacadeTint);
    Material neutral = _surfaces.Create(_neutral with { Color = _facade.Color, Tint = FacadeTint });
    foreach (bool withPoint in new[] { false, true })
    {
      Entity[] light = withPoint ? Show(Lamp(center + new Vector3(1.5f, 1.2f, 1.0f), 30.0f), Lamp(center - new Vector3(1.5f, 1.2f, 1.0f), 30.0f)) : [];
      Vector3[] views = [new(1.4f, 1.2f, 1.6f), new(-1.4f, -1.2f, -1.6f), new(-1.8f, 0.9f, 1.2f)];
      for (int view = 0; view < views.Length; view++)
      {
        Look(center + views[view], center);
        Color[] expected = await Shoot(null, _surfaces.Group(box, today));
        Color[] actual = await Shoot($"02-neutral-{withPoint}-{view}", _surfaces.Group(box, neutral));
        Report($"2 neutral maps, lamps {withPoint}, view {view}: {Compare(expected, actual)}");
      }
      Hide(light);
    }
  }

  /// <summary>3: a bump seen straight on in all six directions, lit from the image's upper left.</summary>
  private async Task CheckDirection()
  {
    SetLights(sun: false, sky: false);
    SetExposure(0.0f);
    var center = new Vector3(0.5f, 0.5f, 0.5f);
    using Texture extrusion = SpikeMaps.Load(GraphicsDevice, TestPath("TN_Extrusion"), EnSpikeMap.Normal);
    using Texture indent = SpikeMaps.Load(GraphicsDevice, TestPath("TN_Indent"), EnSpikeMap.Normal);
    using Texture round = SpikeMaps.Load(GraphicsDevice, TestPath("TN_Round"), EnSpikeMap.Normal);
    foreach ((string name, SpikeSurface surface) in new[]
    {
      ("extrusion", _neutral with { Normal = extrusion }), ("indent", _neutral with { Normal = indent }), ("round", _neutral with { Normal = round }),
      ("facade", _facade), ("wood", _wood),
    })
    {
      Material material = _surfaces.Create(surface);
      var parts = new List<Color[]>();
      foreach (Vector3 normal in Directions)
      {
        // Centred on a whole repeat of the pattern (0..1 on both axes, which are mirrored for some directions).
        var rectangle = new LevelRectangle(center * (Vector3.One - normal * normal), normal, 1.0f, 1.0f);
        Vector3 middle = rectangle.Center;
        Look(middle + normal * 1.2f, middle, rectangle.Up);
        Entity[] light = Show(Lamp(middle + normal * 0.8f + (rectangle.Up - rectangle.Right) * 1.2f, 8.0f));
        Color[] image = await Shoot(null, _surfaces.Group([rectangle], material));
        Hide(light);
        parts.Add(image);
        if (name is not ("extrusion" or "indent")) continue;
        // The four faces of the pyramid: 0.2 m from the middle.
        double Side(Vector3 offset)
        {
          (int x, int y) = Project(middle + offset * 0.2f);
          return Luminance(At(image, x, y));
        }
        Report($"3 {name}, direction {normal}: up {Side(rectangle.Up):0}, left {Side(-rectangle.Right):0}, right {Side(rectangle.Right):0}, down {Side(-rectangle.Up):0} (lit from up left)");
      }
      SaveSheet($"03-direction-{name}", parts, _capture.Width, _capture.Height, 3, 2);
    }
    await ReleaseMaterial();
  }

  /// <summary>4: a wall with strips must look like the same wall of 1 m rectangles.</summary>
  private async Task CheckStrips()
  {
    SetLights(sun: false, sky: false);
    SetExposure(0.0f);
    SetAntialiasing(false);
    IReadOnlyList<LevelRectangle> whole = Wall(Vector3.Zero, [1, 1, 1], [1, 1]);
    IReadOnlyList<LevelRectangle> strips = Wall(Vector3.Zero, [0.1f, 0.9f, 0.5f, 0.3f, 0.2f, 0.75f, 0.25f], [0.1f, 0.9f, 0.4f, 0.6f]);
    Entity[] light = Show(Lamp(new Vector3(0.5f, 1.9f, 0.8f), 10.0f));
    Look(new Vector3(1.5f, 1.0f, 2.2f), new Vector3(1.5f, 1.0f, 0.0f));
    foreach (bool isUnscaled in new[] { true, false })
    {
      Material material = _surfaces.Create(_facade with { IsUnscaled = isUnscaled });
      string name = isUnscaled ? "ours" : "stride";
      Color[] expected = await Shoot($"04-strips-{name}-whole", _surfaces.Group(whole, material));
      Color[] actual = await Shoot($"04-strips-{name}-strips", _surfaces.Group(strips, material));
      Report($"4 strips against 1 m rectangles, {name}: {Compare(expected, actual)}");
    }
    Hide(light);
  }

  /// <summary>5: roughness from 0 to 1 under each kind of light, and the sky's reflection in a closed room.</summary>
  private async Task CheckRoughness()
  {
    const int Steps = 6;
    Material[] materials = [.. Enumerable.Range(0, Steps).Select(step =>
    {
      byte value = (byte)MathF.Round(255.0f * step / (Steps - 1));
      return _surfaces.Create(_neutral with { Tint = WoodTint, Roughness = SpikeMaps.Plain(GraphicsDevice, new Color(value, value, value), EnSpikeMap.Data) });
    })];
    Entity[] floor = [.. materials.Select((material, step) => _surfaces.Group(Floor(new Vector3(step - 3, 0, 0), 1, 4), material))];
    foreach (string kind in new[] { "lamp", "sun", "sky" })
    {
      SetLights(kind == "sun", kind == "sky");
      SetExposure(kind == "sun" ? -2.0f : 0.0f);
      Entity[] light = kind == "lamp" ? Show([.. Enumerable.Range(0, Steps).Select(step => Lamp(new Vector3(step - 2.5f, 1.0f, -3.0f), 3.0f))]) : [];
      if (kind == "sun") Look(new Vector3(0.0f, 2.2f, 1.8f), new Vector3(0.0f, 0.0f, -2.0f));
      else Look(new Vector3(0.0f, 1.4f, 1.8f), new Vector3(0.0f, 0.0f, -2.0f));
      Color[] image = await Shoot($"05-roughness-{kind}", floor);
      Report($"5 roughness, {kind}: brightest pixel per step {string.Join(", ", Enumerable.Range(0, Steps).Select(step => Brightest(image, step - 3)))}");
      Hide(light);
    }

    // A closed room: any sky that is seen in its floor doesn't belong there.
    SetLights(sun: false, sky: true);
    SetExposure(0.0f);
    var center = new Vector3(0.0f, 1.5f, 0.0f);
    foreach (float roughness in new[] { 0.0f, 0.45f, 0.7f, 0.95f })
    {
      byte value = (byte)MathF.Round(255.0f * roughness);
      Material material = _surfaces.Create(_neutral with { Tint = WoodTint, Roughness = SpikeMaps.Plain(GraphicsDevice, new Color(value, value, value), EnSpikeMap.Data) });
      Look(center + new Vector3(0.0f, 0.0f, 1.9f), center + new Vector3(0.0f, -1.2f, -2.0f));
      Color[] image = await Shoot($"05-sky-indoors-{value}", _surfaces.Group(Room(center), material));
      Report($"5 sky indoors, roughness {roughness}: average brightness {image.Average(Luminance):0.0}");
    }
  }

  /// <summary>6: metalness 0 against specular maps.</summary>
  private async Task CheckSpecular()
  {
    // As strong as the roughness suggests: 0.08 for varnish (0.45), nearly nothing for mortar (0.95).
    static Color Strength(Color roughness)
    {
      byte value = (byte)MathF.Round(255.0f * 0.08f * Math.Min(1.0f, (1.0f - roughness.R / 255.0f) / 0.55f));
      return new Color(value, value, value);
    }
    using Texture facadeSpecular = SpikeMaps.Load(GraphicsDevice, TestPath("Facade_R"), EnSpikeMap.Data, Strength);
    using Texture woodSpecular = SpikeMaps.Load(GraphicsDevice, TestPath("FloorWood_R"), EnSpikeMap.Data, Strength);
    using Texture two = SpikeMaps.Plain(GraphicsDevice, new Color(5, 5, 5), EnSpikeMap.Data);
    using Texture four = SpikeMaps.Plain(GraphicsDevice, new Color(10, 10, 10), EnSpikeMap.Data);
    Color[]? metal = null;
    foreach (string kind in new[] { "lamp", "sun" })
    {
      SetLights(kind == "sun", sky: kind == "sun");
      SetExposure(kind == "sun" ? -2.0f : 0.5f);
      AimSun(new Vector3(0.45f, -0.6f, -0.65f));
      Entity[] light = kind == "lamp" ? Show(Lamp(new Vector3(0.3f, 1.6f, -1.0f), 3.0f)) : [];
      Look(new Vector3(0.0f, 1.5f, 1.9f), new Vector3(0.0f, 0.55f, -2.0f));
      var parts = new List<Color[]>();
      foreach ((string name, Texture? brick, Texture? plank) in new[]
      {
        ("metalness", null, null), ("map 0.02", two, two), ("map 0.04", four, four), ("map from roughness", facadeSpecular, woodSpecular),
      })
      {
        Color[] image = await Shoot($"06-specular-{kind}-{name.Replace(' ', '-')}",
          _surfaces.Group(Wall(new Vector3(-2, 0, -2), [1, 1, 1, 1], [1, 1, 1]), _surfaces.Create(_facade with { Specular = brick })),
          _surfaces.Group(Floor(new Vector3(-2, 0, 0), 4, 4), _surfaces.Create(_wood with { Specular = plank })));
        if (name == "metalness") metal = image;
        else Report($"6 specular, {kind}, {name} against metalness: {Compare(metal!, image)}, average change {metal!.Zip(image, (a, b) => Luminance(b) - Luminance(a)).Average():0.00}");
        parts.Add(image);
      }
      SaveSheet($"06-specular-{kind}", parts, _capture.Width, _capture.Height, 2, 2);
      Hide(light);
    }
    await ReleaseMaterial();
  }

  /// <summary>7: the occlusion map at three strengths for direct light.</summary>
  private async Task CheckOcclusion()
  {
    var parts = new List<Color[]>();
    IReadOnlyList<LevelRectangle> wall = Wall(new Vector3(-1, 0, 0), [1, 1], [1]);
    foreach (string kind in new[] { "lamp", "sun", "sky" })
    {
      SetLights(kind == "sun", kind == "sky");
      SetExposure(kind == "sun" ? -2.0f : 0.0f);
      AimSun(new Vector3(0.6f, -0.6f, -0.5f));
      Entity[] light = kind == "lamp" ? Show(Lamp(new Vector3(-0.6f, 1.4f, 1.2f), 4.0f)) : [];
      Look(new Vector3(0.0f, 0.5f, 0.9f), new Vector3(0.0f, 0.5f, 0.0f));
      foreach (float factor in new[] { 0.0f, 0.5f, 1.0f })
        parts.Add(await Shoot(null, _surfaces.Group(wall, _surfaces.Create(_facade with { DirectOcclusion = factor }))));
      Color[] without = await Shoot(null, _surfaces.Group(wall, _surfaces.Create(_facade with { Occlusion = _neutral.Occlusion })));
      for (int index = 0; index < 3; index++)
        Report($"7 occlusion map, {kind}, factor {index * 0.5f}: average brightness {parts[^(3 - index)].Average(Luminance):0.0}, without map {without.Average(Luminance):0.0}");
      Hide(light);
    }
    SaveSheet("07-occlusion", parts, _capture.Width, _capture.Height, 3, 2);
  }

  /// <summary>8: screen-space occlusion in a generated room.</summary>
  private async Task CheckScreenSpaceOcclusion()
  {
    AmbientOcclusion effect = Effects().AmbientOcclusion;
    Report($"8 defaults: enabled {effect.Enabled}, samples {effect.NumberOfSamples}, scale {effect.ParamProjScale}, intensity {effect.ParamIntensity}, bias {effect.ParamBias}, radius {effect.ParamRadius}, blurs {effect.NumberOfBounces}, size {effect.TempSize}");
    ILevelRealService level = await Generate();
    (string Name, Vector3 From, Vector3 To)[] views = RoomViews();
    SetExposure(RoomExposure);
    foreach (bool withOverlay in new[] { false, true })
    {
      level.DebugOverlayVisible = withOverlay;
      foreach ((string name, Vector3 from, Vector3 to) in withOverlay ? views[..1] : views)
      {
        Look(from, to);
        string prefix = $"08-ssao-{name}{(withOverlay ? "-overlay" : "")}";
        effect.Enabled = false;
        Color[] off = await Capture(prefix + "-off");
        effect.Enabled = true;
        foreach ((string setting, float intensity, float radius, float scale) in new[]
        {
          ("default", 0.2f, 1.0f, 0.5f), ("strong", 0.6f, 1.0f, 0.5f), ("near", 1.0f, 0.5f, 0.5f), ("wide", 0.4f, 1.0f, 1.0f),
        })
        {
          (effect.ParamIntensity, effect.ParamRadius, effect.ParamProjScale) = (intensity, radius, scale);
          Color[] on = await Capture($"{prefix}-{setting}");
          Report($"8 {name}, overlay {withOverlay}, {setting}: average change {off.Zip(on, (a, b) => Luminance(b) - Luminance(a)).Average():0.00}, darkest {off.Zip(on, (a, b) => Luminance(b) - Luminance(a)).Min():0}");
        }
        (effect.ParamIntensity, effect.ParamRadius, effect.ParamProjScale) = (0.2f, 1.0f, 0.5f);
        effect.Enabled = false;
        Color[] again = await Capture();
        Report($"8 {name}: switched off again {Compare(off, again)}");
      }
    }
    level.DebugOverlayVisible = false;
    await MeasureFrames("8 room, without screen-space occlusion");
    effect.Enabled = true;
    await MeasureFrames("8 room, with it");
    effect.TempSize = AmbientOcclusion.TemporaryBufferSize.Size0612;
    await Capture("08-ssao-half-size");
    await MeasureFrames("8 room, with it at half size");
    effect.TempSize = AmbientOcclusion.TemporaryBufferSize.SizeFull;
    effect.Enabled = false;
    Services.GetService<ILevelGenService>()!.Clear();
    await Wait(1.0f);
  }

  /// <summary>9: a long wall and floor at a flat angle with small camera steps.</summary>
  private async Task CheckFlicker()
  {
    const int Steps = 24;
    // Grazing sun, so the relief shows; without shadows, whose noise differs from frame to frame.
    AimSun(new Vector3(0.7f, -0.6f, -0.4f));
    var sun = (LightDirectional)Sun().Get<LightComponent>().Type;
    sun.Shadow.Enabled = false;
    using Texture facadeRaw = SpikeMaps.Load(GraphicsDevice, TestPath("Facade_N"), EnSpikeMap.Data);
    using Texture woodRaw = SpikeMaps.Load(GraphicsDevice, TestPath("FloorWood_N"), EnSpikeMap.Data);
    LevelRectangle[] wall = [.. Wall(Vector3.Zero, [.. Enumerable.Repeat(1.0f, 80)], [1, 1, 1])];
    foreach ((string pattern, string file, SpikeSurface surface, Texture raw) in new[]
    {
      ("facade", "Facade.png", _facade, facadeRaw), ("wood", "FloorWood.png", _wood, woodRaw),
    })
      foreach ((string name, Material material) in new[]
      {
        ("colour only", _materials.GetTextured(file, surface.Size, surface.Tint)),
        ("all maps", _surfaces.Create(surface)),
        ("all maps, normals not normalized", _surfaces.Create(surface with { Normal = raw })),
        ("all maps, anisotropic", _surfaces.Create(surface with { Filter = TextureFilter.Anisotropic })),
      })
      {
        Entity[] shown = Show(_surfaces.Group(wall, material));
        if (name.EndsWith("anisotropic")) await Wait(1.0f);
        foreach ((string distance, float near, float far) in new[] { ("2-8 m", 2.0f, 8.0f), ("15-60 m", 15.0f, 60.0f) })
        {
          double flicker = 0.0, brightness = 0.0;
          Color[]? previous = null;
          for (int step = 0; step < Steps; step++)
          {
            var position = new Vector3(-1.0f + 0.013f * step, 1.5f, 1.2f);
            Look(position, position + new Vector3(1.0f, 0.0f, -0.1f));
            Color[] image = await Capture(step == 0 && near < 10.0f ? $"09-flicker-{pattern}-{name.Replace(",", "").Replace(' ', '-')}" : null, step == 0 ? SettleFrames : 1);
            Color[] part = WallPart(image, position, near, far);
            brightness += part.Average(Luminance) / Steps;
            if (previous != null && previous.Length == part.Length) flicker += part.Zip(previous, (a, b) => Math.Abs(Luminance(a) - Luminance(b))).Average() / (Steps - 1);
            previous = part;
          }
          Report($"9 {pattern}, {name}, {distance}: brightness {brightness:0.0}, change per camera step {flicker:0.000}");
        }
        Hide(shown);
      }
    sun.Shadow.Enabled = true;
    await ReleaseMaterial();
  }

  /// <summary>10: frame time and draw calls of a wall that fills the image; memory over many rebuilds.</summary>
  private async Task CheckCost()
  {
    Look(new Vector3(20.0f, 10.0f, 10.0f), new Vector3(20.0f, 10.0f, 0.0f));
    IReadOnlyList<LevelRectangle> wall = Wall(Vector3.Zero, [.. Enumerable.Repeat(1.0f, 40)], [.. Enumerable.Repeat(1.0f, 20)]);
    Material detailed = _surfaces.Create(_facade);
    (string, Material)[] measured =
    [
      ("colour only", _materials.GetTextured("Facade.png", 1.0f, FacadeTint)), ("all maps", detailed),
      ("all maps, specular map", _surfaces.Create(_facade with { Specular = _today })),
    ];
    // Three rounds: the first one still contains warm-up.
    foreach ((string name, Material material) in measured.Concat(measured).Concat(measured))
    {
      Entity[] shown = Show(_surfaces.Group(wall, material));
      await Capture();
      Report($"10 {name}: {_capture.DrawCalls} draw calls");
      await MeasureFrames("10 " + name);
      Hide(shown);
    }
    for (int rebuild = 0; rebuild <= 300; rebuild++)
    {
      Entity[] shown = Show([.. Enumerable.Range(0, 8).Select(group => _surfaces.Group([.. wall.Take(1 + (rebuild * 37 + group * 91) % 600)], detailed))]);
      await Script.NextFrame();
      await Script.NextFrame();
      Hide(shown);
      if (rebuild % 100 != 0) continue;
      await Wait(0.5f);
      Report($"10 rebuild {rebuild}: buffers {GraphicsDevice.BuffersMemory / 1048576.0:0.00} MB, textures {GraphicsDevice.TextureMemory / 1048576.0:0.00} MB");
    }
  }

  /// <summary>11: a specular and a metalness map in one material, against Stride's metalness feature.</summary>
  private async Task CheckBothMaps()
  {
    static Color Grey(int value) => new((byte)value, (byte)value, (byte)value);
    using Texture two = SpikeMaps.Plain(GraphicsDevice, Grey(64), EnSpikeMap.Data);
    using Texture eight = SpikeMaps.Plain(GraphicsDevice, Grey(255), EnSpikeMap.Data);
    using Texture none = SpikeMaps.Plain(GraphicsDevice, Grey(0), EnSpikeMap.Data);
    // Bricks are smoother than mortar: bricks become metal, mortar doesn't.
    using Texture bricks = SpikeMaps.Load(GraphicsDevice, TestPath("Facade_R"), EnSpikeMap.Data, roughness => Grey(roughness.R < 230 ? 255 : 0));
    using Texture polished = SpikeMaps.Load(GraphicsDevice, TestPath("Facade_R"), EnSpikeMap.Data, roughness => Grey(roughness.R < 230 ? 90 : 242));
    SpikeSurface wall = _facade with { Roughness = polished };
    (string Name, SpikeSurface Expected, SpikeSurface Actual)[] pairs =
    [
      ("strength 2 %, metalness 0 as a constant", wall, wall with { Strength = two }),
      ("strength 2 %, metalness 0 as a map", wall, wall with { Strength = two, Metalness = none }),
      ("strength 8 %, metalness 1 as a constant", wall with { MetalnessValue = 1.0f }, wall with { Strength = eight, MetalnessValue = 1.0f }),
      ("strength 2 %, metal bricks as a map", wall with { Metalness = bricks }, wall with { Strength = two, Metalness = bricks }),
      ("control: strength 8 % against 2 %", wall, wall with { Strength = eight }),
    ];
    SetExposure(0.0f);
    SetAntialiasing(false);
    SetLights(sun: false, sky: true);
    Entity[] light = Show(Lamp(new Vector3(0.3f, 1.4f, -0.8f), 3.0f));
    Look(new Vector3(0.0f, 1.2f, 1.2f), new Vector3(0.0f, 1.0f, -2.0f));
    IReadOnlyList<LevelRectangle> place = Wall(new Vector3(-2, 0, -2), [1, 1, 1, 1], [1, 1, 1]);
    var parts = new List<Color[]>();
    foreach ((string name, SpikeSurface expected, SpikeSurface actual) in pairs)
    {
      Color[] stride = await Shoot(null, _surfaces.Group(place, _surfaces.Create(expected)));
      Color[] ours = await Shoot(null, _surfaces.Group(place, _surfaces.Create(actual)));
      Report($"11 {name}: {Compare(stride, ours)}");
      if (name.Contains("as a map") || name.StartsWith("control")) parts.Add(ours);
    }
    Material both = _surfaces.Create(wall with { Strength = polished, Metalness = bricks });
    Entity[] shown = Show(_surfaces.Group(place, both));
    Color[] one = await Capture();
    SpikeSurfaces.SetSize(both, 2.0f);
    parts.Add(await Capture(settle: 1));
    Report($"11 texture size 1 -> 2 with five maps: {Compare(one, parts[^1])}");
    Hide(shown);
    Hide(light);
    SaveSheet("11-both-maps", parts, _capture.Width, _capture.Height, 2, 2);
    await ReleaseMaterial();
  }

  #endregion

  #region Scene helpers

  /// <summary>Exposure for views of the generated room.</summary>
  private const float RoomExposure = -1.0f;

  /// <summary>Loads a pattern's set of maps.</summary>
  /// <param name="name">Name of the pattern.</param>
  /// <param name="size">Metres per repeat.</param>
  /// <param name="tint">Tint.</param>
  /// <returns>Surface.</returns>
  private SpikeSurface Load(string name, float size, Color tint) => new(
    SpikeMaps.Load(GraphicsDevice, TestPath(name), EnSpikeMap.Color), SpikeMaps.Load(GraphicsDevice, TestPath(name + "_N"), EnSpikeMap.Normal),
    SpikeMaps.Load(GraphicsDevice, TestPath(name + "_R"), EnSpikeMap.Data), SpikeMaps.Load(GraphicsDevice, TestPath(name + "_AO"), EnSpikeMap.Data))
  { Size = size, Tint = tint };

  /// <summary>Generates the placeholder room and waits until it is drawn.</summary>
  /// <returns>Level realization.</returns>
  private async Task<ILevelRealService> Generate()
  {
    ILevelRealService level = Services.GetService<ILevelRealService>()!;
    level.UseAdvancedRealizer = true;
    level.DebugOverlayVisible = false;
    if (!Services.GetService<ILevelGenService>()!.Start(PropMain.Default with { TextSeed = "p3-c" })) throw new InvalidOperationException("Generation didn't start.");
    await Wait(3.0f);
    while (!level.IsInSync) await Script.NextFrame();
    return level;
  }

  /// <summary>Views of the generated room: from its lamps, and from outside.</summary>
  /// <returns>Name, position and target of each view.</returns>
  private (string Name, Vector3 From, Vector3 To)[] RoomViews()
  {
    Entity root = SceneSystem.SceneInstance.RootScene.Entities.First(entity => entity.Name == "Level");
    BoundingBox bounds = BoundingBox.Empty;
    foreach (Entity entity in Below(root))
      if (entity.Get<InstancingComponent>()?.Type is RectangleInstances group) bounds = BoundingBox.Merge(bounds, group.BoundingBox);
    Vector3 center = bounds.Center, half = bounds.Extent;
    Vector3[] lamps = [.. Below(root).Where(entity => entity.Get<LightComponent>()?.Type is LightPoint).Select(entity => entity.Transform.WorldMatrix.TranslationVector)];
    Report($"8 room: from {bounds.Minimum} to {bounds.Maximum}, lamps {string.Join("; ", lamps)}");
    float eye = bounds.Minimum.Y + 1.9f;
    var middle = new Vector3(center.X, eye, center.Z);
    return
    [
      ("inside-1", middle + new Vector3(half.X * 0.6f, 0, half.Z * 0.6f), middle - new Vector3(half.X, 0.6f, half.Z)),
      ("inside-2", middle - new Vector3(half.X * 0.6f, 0, half.Z * 0.6f), middle + new Vector3(half.X, -0.6f, half.Z)),
      ("inside-3", middle + new Vector3(half.X * 0.6f, 0, -half.Z * 0.6f), middle + new Vector3(-half.X, 0.6f, half.Z)),
      ("outside", center + new Vector3(half.X * 1.6f, half.Y * 1.5f, half.Z * 2.0f), center),
      ("far", center + new Vector3(half.X * 6.0f, half.Y * 4.0f, half.Z * 8.0f), center),
    ];
  }

  /// <summary>An entity and everything below it.</summary>
  /// <param name="root">Entity.</param>
  /// <returns>Entities.</returns>
  private static IEnumerable<Entity> Below(Entity root) => root.Transform.Children.SelectMany(child => Below(child.Entity)).Prepend(root);

  /// <summary>A wall facing +Z.</summary>
  /// <param name="origin">Lower left corner.</param>
  /// <param name="widths">Column widths.</param>
  /// <param name="heights">Row heights.</param>
  /// <returns>Rectangles.</returns>
  private static IReadOnlyList<LevelRectangle> Wall(Vector3 origin, float[] widths, float[] heights)
  {
    var result = new List<LevelRectangle>();
    float x = 0.0f;
    foreach (float width in widths)
    {
      float y = 0.0f;
      foreach (float height in heights)
      {
        result.Add(new LevelRectangle(origin + new Vector3(x + width / 2, y + height / 2, 0.0f), Vector3.UnitZ, width, height));
        y += height;
      }
      x += width;
    }
    return result;
  }

  /// <summary>A floor of 1 m rectangles, going away from the origin along −Z.</summary>
  /// <param name="origin">Near left corner.</param>
  /// <param name="columns">Metres along X.</param>
  /// <param name="rows">Metres along −Z.</param>
  /// <returns>Rectangles.</returns>
  private static IReadOnlyList<LevelRectangle> Floor(Vector3 origin, int columns, int rows) =>
    [.. from x in Enumerable.Range(0, columns) from z in Enumerable.Range(0, rows)
        select new LevelRectangle(origin + new Vector3(x + 0.5f, 0.0f, -z - 0.5f), Vector3.UnitY, 1.0f, 1.0f)];

  /// <summary>The inner sides of a closed room of 4 × 3 × 4 m.</summary>
  /// <param name="center">Centre.</param>
  /// <returns>Rectangles.</returns>
  private static IReadOnlyList<LevelRectangle> Room(Vector3 center)
  {
    var result = new List<LevelRectangle>();
    foreach (Vector3 direction in Directions)
    {
      bool isLevel = MathF.Abs(direction.Y) > 0.5f;
      Vector3 middle = center + direction * new Vector3(2.0f, 1.5f, 2.0f);
      var probe = new LevelRectangle(middle, -direction, 1.0f, 1.0f);
      for (int column = 0; column < 4; column++)
        for (int row = 0; row < (isLevel ? 4 : 3); row++)
          result.Add(new LevelRectangle(middle + probe.Right * (column - 1.5f) + probe.Up * (row - (isLevel ? 1.5f : 1.0f)), -direction, 1.0f, 1.0f));
    }
    return result;
  }

  /// <summary>A lamp without shadows, in the level's lamp colour.</summary>
  /// <param name="position">Position.</param>
  /// <param name="intensity">Intensity; the level's lamps have 3.</param>
  /// <returns>Entity.</returns>
  private static Entity Lamp(Vector3 position, float intensity)
  {
    var light = new LightPoint { Radius = 12.0f, Color = new ColorRgbProvider(new Color3(1.0f, 0.9f, 0.75f)), Shadow = { Enabled = false } };
    var entity = new Entity("Spike lamp") { new LightComponent { Type = light, Intensity = intensity } };
    entity.Transform.Position = position;
    return entity;
  }

  /// <summary>Switches the scene's own lights.</summary>
  /// <param name="sun">Whether the sun shines.</param>
  /// <param name="sky">Whether the sky lights the scene.</param>
  private void SetLights(bool sun, bool sky)
  {
    foreach (Entity entity in SceneSystem.SceneInstance.RootScene.Entities.SelectMany(Below))
      if (entity.Get<LightComponent>() is { } light)
      {
        if (light.Type is LightDirectional) light.Enabled = sun;
        if (light.Type is LightSkybox) light.Enabled = sky;
      }
  }

  /// <summary>Rotation the sun had before <see cref="AimSun"/>.</summary>
  private Quaternion? _userSun;

  /// <summary>The entity of the sun.</summary>
  /// <returns>Entity.</returns>
  private Entity Sun() => SceneSystem.SceneInstance.RootScene.Entities.SelectMany(Below).First(entity => entity.Get<LightComponent>()?.Type is LightDirectional);

  /// <summary>Turns the sun.</summary>
  /// <param name="direction">Direction in which its light travels.</param>
  private void AimSun(Vector3 direction)
  {
    Entity sun = Sun();
    _userSun ??= sun.Transform.Rotation;
    sun.Transform.Rotation = Quaternion.BetweenDirections(-Vector3.UnitZ, Vector3.Normalize(direction));
  }

  /// <summary>Turns the sun back.</summary>
  private void RestoreSun()
  {
    if (_userSun is { } rotation) Sun().Transform.Rotation = rotation;
    _userSun = null;
  }

  /// <summary>The compositor's post effects.</summary>
  /// <returns>Post effects.</returns>
  private PostProcessingEffects Effects() => (PostProcessingEffects)((ForwardRenderer)FindForwardCollection(SceneSystem.GraphicsCompositor.Game)!
    .Children.First(child => child is ForwardRenderer)).PostEffects;

  /// <summary>Sets the exposure of the images.</summary>
  /// <param name="exposure">Exposure in stops.</param>
  private void SetExposure(float exposure) => FixExposure(exposure);

  /// <summary>Shows entities, takes an image and removes them again.</summary>
  /// <param name="name">Name of the PNG; null = none.</param>
  /// <param name="entities">Entities.</param>
  /// <returns>Pixels.</returns>
  private async Task<Color[]> Shoot(string? name, params Entity[] entities)
  {
    foreach (Entity entity in entities) SceneSystem.SceneInstance.RootScene.Entities.Add(entity);
    Color[] image = await Capture(name);
    foreach (Entity entity in entities) SceneSystem.SceneInstance.RootScene.Entities.Remove(entity);
    return image;
  }

  /// <summary>Adds entities to the scene.</summary>
  /// <param name="entities">Entities.</param>
  /// <returns>The same entities.</returns>
  private Entity[] Show(params Entity[] entities)
  {
    foreach (Entity entity in entities) SceneSystem.SceneInstance.RootScene.Entities.Add(entity);
    return entities;
  }

  /// <summary>Removes entities from the scene and frees their instances.</summary>
  /// <param name="entities">Entities.</param>
  private void Hide(Entity[] entities)
  {
    foreach (Entity entity in entities)
    {
      SceneSystem.SceneInstance.RootScene.Entities.Remove(entity);
      LevelEntities.ReleaseInstances(entity);
    }
  }

  /// <summary>Lets frames pass, so nothing drawn uses textures about to be disposed.</summary>
  private async Task ReleaseMaterial()
  {
    await Script.NextFrame();
    await Script.NextFrame();
  }

  /// <summary>Reports the median frame time without waiting for the screen.</summary>
  /// <param name="label">Text before the number.</param>
  private async Task MeasureFrames(string label)
  {
    var game = (Game)Game;
    PresentInterval interval = GraphicsDevice.Presenter.PresentInterval;
    bool isFixed = game.IsFixedTimeStep;
    GraphicsDevice.Presenter.PresentInterval = PresentInterval.Immediate;
    game.IsFixedTimeStep = false;
    for (int frame = 0; frame < 60; frame++) await Script.NextFrame();
    var times = new List<double>();
    var watch = Stopwatch.StartNew();
    for (int frame = 0; frame < 600; frame++)
    {
      watch.Restart();
      await Script.NextFrame();
      times.Add(watch.Elapsed.TotalMilliseconds);
    }
    times.Sort();
    Report($"{label}: median frame {times[times.Count / 2]:0.00} ms (tenth {times[times.Count / 10]:0.00}, ninetieth {times[times.Count * 9 / 10]:0.00})");
    GraphicsDevice.Presenter.PresentInterval = interval;
    game.IsFixedTimeStep = isFixed;
  }

  #endregion

  #region Image helpers

  /// <summary>Difference of two images.</summary>
  /// <param name="Largest">Largest difference of a channel.</param>
  /// <param name="Pixels">Number of pixels further apart than <see cref="Tolerance"/>.</param>
  private readonly record struct Difference(int Largest, int Pixels)
  {
    /// <inheritdoc />
    public override string ToString() => $"largest difference {Largest}, {Pixels} pixels above {Tolerance}";
  }

  /// <summary>Compares two images of the same size.</summary>
  /// <param name="expected">First image.</param>
  /// <param name="actual">Second image.</param>
  /// <returns>Difference.</returns>
  private static Difference Compare(Color[] expected, Color[] actual)
  {
    int largest = 0, count = 0;
    for (int index = 0; index < expected.Length; index++)
    {
      Color a = expected[index], b = actual[index];
      int difference = Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));
      largest = Math.Max(largest, difference);
      if (difference > Tolerance) count++;
    }
    return new Difference(largest, count);
  }

  /// <summary>Brightness of a pixel, 0 to 255.</summary>
  /// <param name="pixel">Pixel.</param>
  /// <returns>Brightness.</returns>
  private static double Luminance(Color pixel) => 0.2126 * pixel.R + 0.7152 * pixel.G + 0.0722 * pixel.B;

  /// <summary>Brightest pixel of a 1 m wide strip of the floor.</summary>
  /// <param name="image">Image.</param>
  /// <param name="left">Left edge of the strip, metres.</param>
  /// <returns>Brightness.</returns>
  private string Brightest(Color[] image, float left)
  {
    double brightest = 0.0;
    for (float x = left + 0.1f; x < left + 0.9f; x += 0.01f)
      for (float z = -3.9f; z < -0.1f; z += 0.01f)
      {
        (int column, int row) = Project(new Vector3(x, 0.0f, z));
        if (column >= 0 && row >= 0 && column < _capture.Width && row < _capture.Height) brightest = Math.Max(brightest, Luminance(At(image, column, row)));
      }
    return $"{brightest:0}";
  }

  /// <summary>Cuts a part of the long wall out of an image.</summary>
  /// <param name="image">Image.</param>
  /// <param name="position">Camera position.</param>
  /// <param name="near">Nearest distance, metres.</param>
  /// <param name="far">Farthest distance, metres.</param>
  /// <returns>Pixels.</returns>
  private Color[] WallPart(Color[] image, Vector3 position, float near, float far)
  {
    (int a, int upper) = Project(new Vector3(position.X + near, 1.9f, 0.0f));
    (int b, _) = Project(new Vector3(position.X + far, 1.9f, 0.0f));
    (_, int lower) = Project(new Vector3(position.X + near, 1.1f, 0.0f));
    int left = Math.Clamp(Math.Min(a, b), 0, _capture.Width - 1), right = Math.Clamp(Math.Max(a, b), left + 1, _capture.Width);
    int middle = (upper + lower) / 2, half = Math.Max(1, (lower - upper) / 4);
    int width = right - left;
    var result = new Color[width * 2 * half];
    for (int row = 0; row < 2 * half; row++) Array.Copy(image, (middle - half + row) * _capture.Width + left, result, row * width, width);
    return result;
  }

  /// <summary>Pixel at which the camera shows a point.</summary>
  /// <param name="point">Point in world space.</param>
  /// <returns>Column and row.</returns>
  private (int X, int Y) Project(Vector3 point)
  {
    CameraComponent camera = _camera!.Get<CameraComponent>();
    Vector3 projected = Vector3.TransformCoordinate(point, camera.ViewProjectionMatrix);
    return ((int)((projected.X + 1.0f) / 2.0f * _capture.Width), (int)((1.0f - projected.Y) / 2.0f * _capture.Height));
  }

  #endregion
}
