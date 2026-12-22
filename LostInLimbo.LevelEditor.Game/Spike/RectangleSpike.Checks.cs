using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Colors;
using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Spike;

/// <summary>The checks of the spike; each writes its numbers to the report and saves the images worth looking at.</summary>
public sealed partial class RectangleSpike
{
  /// <summary>Largest channel difference still counted as equal.</summary>
  private const int Tolerance = 2;

  /// <summary>Frames drawn after a mere camera move.</summary>
  private const int MoveFrames = 1;

  /// <summary>Wall colour of the checks.</summary>
  private static readonly Color WallColor = new(150, 140, 120);

  /// <summary>White texture: the material then shows the plain tint.</summary>
  private Texture _white = default!;

  /// <summary>Runs all checks, or those named in the variable LIL_SPIKE_ONLY (comma-separated numbers).</summary>
  private async Task RunChecks()
  {
    _white = SpikeTextures.Create(GraphicsDevice, [.. Enumerable.Repeat(Color.White, 16)], 4, 4, withMipmaps: true);
    await WarmUp();
    (int Number, Func<Task> Run)[] checks =
    [
      (2, CheckOrientation), (3, CheckContinuity), (4, CheckTint), (5, CheckLighting), (6, CheckShadows), (7, CheckCulling),
      (8, CheckCracks), (9, CheckMipmaps), (10, CheckMemory), (11, CheckTextureSize), (12, CheckDrawCalls),
    ];
    string[]? only = Environment.GetEnvironmentVariable("LIL_SPIKE_ONLY")?.Split(',');
    foreach ((int number, Func<Task> run) in checks)
    {
      if (only != null && !only.Contains(number.ToString())) continue;
      var watch = Stopwatch.StartNew();
      await run();
      Report($"  (check {number} took {watch.Elapsed.TotalSeconds:0.0} s)");
    }
  }

  /// <summary>Draws every kind of material once, so no later image is taken while a shader still compiles.</summary>
  private async Task WarmUp()
  {
    Material tiled = _rectangles.CreateMaterial(_white, Color.Gray);
    Look(new Vector3(0.0f, 0.0f, 6.0f), Vector3.Zero);
    Entity[] shown = Show(
      _rectangles.CreateGroup("Warm-up", [SpikeRectangles.Place(new Vector3(-2, 0, 0), Vector3.UnitZ)], tiled),
      _rectangles.CreateGroup("Warm-up flat", [SpikeRectangles.Place(Vector3.Zero, Vector3.UnitZ)], Flat(Color.Gray)),
      Cube(new Vector3(2, 0, 0), Vector3.One, Flat(Color.Gray)));
    // Until the new shaders are compiled, Stride draws the objects with a stand-in effect; the last change marks the end.
    var watch = Stopwatch.StartNew();
    double lastChange = 0.0;
    Color[]? previous = null;
    while (watch.Elapsed.TotalSeconds < Math.Max(4.0, lastChange + 4.0))
    {
      Color[] image = await Capture(previous == null ? "01-warm-up-first" : null, settle: 2);
      if (previous != null && Compare(previous, image).Pixels > 0) lastChange = watch.Elapsed.TotalSeconds;
      previous = image;
    }
    await Capture("01-warm-up");
    Report($"1 shaders: the image stopped changing after {lastChange:0.0} s");
    Hide(shown);
  }

  #region Checks

  /// <summary>2: the test textures straight on, in all six directions.</summary>
  private async Task CheckOrientation()
  {
    foreach (string name in new[] { "TEX_Arrows", "TEX_UV_Grid_Coord" })
    {
      using Texture texture = LoadTest(name);
      Material material = _rectangles.CreateMaterial(texture, Color.White);
      var parts = new List<Color[]>();
      var center = new Vector3(12.0f, 5.0f, -7.0f);
      foreach (Vector3 normal in SpikeRectangles.Directions)
      {
        Matrix basis = SpikeRectangles.Place(center, normal);
        Vector3 right = (Vector3)basis.Row1, up = (Vector3)basis.Row2;
        Matrix[] places = [.. from x in new[] { -0.5f, 0.5f } from y in new[] { -0.5f, 0.5f } select SpikeRectangles.Place(center + right * x + up * y, normal)];
        Entity[] shown = Show(_rectangles.CreateGroup("Orientation", places, material));
        Look(center + normal * 2.6f, center, up);
        parts.Add(Crop(await Capture(), 420, 0, 1080, 1080));
        Hide(shown);
      }
      SaveSheet("02-orientation-" + name, parts, 1080, 1080, columns: 3, reduce: 2);
      await ReleaseMaterial();
    }
    Report("2 orientation: images 02-*, order +X, -X, +Y (floor) / -Y (ceiling), +Z, -Z");
  }

  /// <summary>3: a wall with strips must look exactly like the same wall of 1 m rectangles.</summary>
  private async Task CheckContinuity()
  {
    using Texture texture = LoadTest("TEX_UV_Grid_Coord");
    Material material = _rectangles.CreateMaterial(texture, Color.White);
    foreach (bool isSmoothed in new[] { true, false })
    {
      SetAntialiasing(isSmoothed);
      foreach (float offset in new[] { 0.0f, 400.0f })
      {
        var origin = new Vector3(offset - 2.0f, 0.0f, offset);
        Matrix[] whole = Grid(origin, [1, 1, 1, 1], [1, 1, 1]);
        Matrix[] strips = Grid(origin, [1, 0.1f, 0.25f, 0.65f, 1, 0.5f, 0.5f], [1, 0.25f, 0.65f, 0.1f, 1]);
        Look(origin + new Vector3(2.0f, 1.5f, 3.8f), origin + new Vector3(2.0f, 1.5f, 0.0f));
        Entity[] shown = Show(_rectangles.CreateGroup("Whole", whole, material));
        Color[] expected = await Capture();
        Hide(shown);
        shown = Show(_rectangles.CreateGroup("Strips", strips, material));
        Color[] actual = await Capture(offset == 0.0f && isSmoothed ? "03-continuity-strips" : null);
        Hide(shown);
        // Which columns and rows of the image hold the differences: joints give whole lines.
        var columns = new Dictionary<int, int>();
        var rows = new Dictionary<int, int>();
        for (int index = 0; index < expected.Length; index++)
        {
          if (Compare([expected[index]], [actual[index]]).Pixels == 0) continue;
          columns[index % _capture.Width] = columns.GetValueOrDefault(index % _capture.Width) + 1;
          rows[index / _capture.Width] = rows.GetValueOrDefault(index / _capture.Width) + 1;
        }
        Report($"3 continuity at {offset} m, FXAA {isSmoothed}: {Compare(expected, actual)}; "
          + $"most in columns {Most(columns)}, rows {Most(rows)}");
      }
    }
    SetAntialiasing(true);
    await ReleaseMaterial();

    static string Most(Dictionary<int, int> counts) =>
      string.Join(" ", counts.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key).Take(4).Select(pair => $"{pair.Key}:{pair.Value}"));
  }

  /// <summary>4: white texture times a tint against today's flat material, on the same rectangles.</summary>
  private async Task CheckTint()
  {
    Matrix[] wall = Grid(new Vector3(-2.0f, 0.0f, 0.0f), [1, 1, 1, 1], [1, 1, 1]);
    Look(new Vector3(0.0f, 1.5f, 3.0f), new Vector3(0.0f, 1.5f, 0.0f));
    foreach (Color color in new[] { WallColor, new Color(200, 30, 30), new Color(20, 60, 160), new Color(12, 12, 12), Color.White })
    {
      Entity[] shown = Show(_rectangles.CreateGroup("Flat", wall, Flat(color)));
      Color[] expected = await Capture();
      Hide(shown);
      shown = Show(_rectangles.CreateGroup("Tinted", wall, _rectangles.CreateMaterial(_white, color)));
      Color[] actual = await Capture();
      Hide(shown);
      Report($"4 tint {color}: centre {At(expected, 960, 540)} / {At(actual, 960, 540)}; {Compare(expected, actual)}");
    }
  }

  /// <summary>5: six rectangles against today's cube, same place, seen from three sides, with and without a point light.</summary>
  private async Task CheckLighting()
  {
    var center = new Vector3(3.0f, 2.0f, -4.0f);
    var size = new Vector3(2.0f, 1.0f, 0.5f);
    Material tiled = _rectangles.CreateMaterial(_white, WallColor);
    foreach (bool withPoint in new[] { false, true })
    {
      Entity[] light = withPoint ? Show(PointLight(center + new Vector3(1.5f, 1.2f, 1.0f), withShadow: false),
        PointLight(center + new Vector3(-1.5f, -1.2f, -1.0f), withShadow: false)) : [];
      Vector3[] views = [new(1.4f, 1.2f, 1.6f), new(-1.4f, -1.2f, -1.6f), new(-1.8f, 0.9f, 1.2f)];
      for (int view = 0; view < views.Length; view++)
      {
        Look(center + views[view], center);
        Entity[] shown = Show(Cube(center, size, Flat(WallColor)));
        Color[] expected = await Capture($"05-lighting-{(withPoint ? "point" : "sun")}-{view}-cube");
        Hide(shown);
        shown = Show(_rectangles.CreateGroup("Rectangles", [.. SpikeRectangles.Box(center, size)], tiled));
        Color[] actual = await Capture($"05-lighting-{(withPoint ? "point" : "sun")}-{view}-rectangles");
        Hide(shown);
        Report($"5 lighting, point lights {withPoint}, view {view}: {Compare(expected, actual)}");
      }
      Hide(light);
    }
  }

  /// <summary>6: closed rooms seen from inside and outside: slabs as cubes, as rectangles on both sides, and as inner sides only.</summary>
  private async Task CheckShadows()
  {
    const float Thickness = 0.1f;
    var center = new Vector3(0.0f, 1.5f, 0.0f);
    var inner = new Vector3(4.0f, 3.0f, 4.0f);
    Vector3 outer = inner + new Vector3(2 * Thickness);
    Material flat = Flat(WallColor);
    Entity[] Cubes() =>
      [.. SpikeRectangles.Directions.Select(direction =>
      {
        Vector3 along = Absolute(direction);
        return Cube(center + direction * (inner + new Vector3(Thickness)) * 0.5f, outer * (Vector3.One - along) + along * Thickness, flat);
      })];
    Entity[] BothSides() =>
      [_rectangles.CreateGroup("Room", [.. SpikeRectangles.Box(center, inner, inward: true), .. SpikeRectangles.Box(center, outer)], flat)];
    Entity[] InnerOnly() => [_rectangles.CreateGroup("Room", [.. SpikeRectangles.Box(center, inner, inward: true)], flat)];

    SetAntialiasing(false);
    foreach (bool withPoint in new[] { false, true })
    {
      // The point light stands outside, close to a wall and an edge: whatever arrives inside is a leak.
      Entity[] light = withPoint ? Show(PointLight(center + new Vector3(2.6f, 1.9f, 0.4f), withShadow: true)) : [];
      (string Name, Vector3 From, Vector3 To)[] views =
      [
        ("inside-low-corner", center + new Vector3(-1.6f, 1.1f, -1.6f), center + new Vector3(2.0f, -1.5f, 2.0f)),
        ("inside-high-corner", center + new Vector3(-1.6f, -1.1f, 1.6f), center + new Vector3(2.0f, 1.5f, -2.0f)),
        ("outside", center + new Vector3(5.0f, 3.5f, 5.0f), center),
      ];
      foreach ((string name, Vector3 from, Vector3 to) in views)
      {
        string prefix = $"06-shadows-{(withPoint ? "point" : "sun")}-{name}";
        Look(from, to);
        Entity[] shown = Show(Cubes());
        Color[] expected = await Capture(prefix + "-cubes");
        Hide(shown);
        shown = Show(BothSides());
        Color[] both = await Capture(prefix + "-both");
        Hide(shown);
        shown = Show(InnerOnly());
        Color[] single = await Capture(prefix + "-inner");
        Hide(shown);
        Report($"6 shadows, outside point light {withPoint}, {name}: both sides {Compare(expected, both)}{Place(Compare(expected, both))}; inner sides only {Compare(expected, single)}");
      }
      Hide(light);
    }
    SetAntialiasing(true);
  }

  /// <summary>7: turns the camera away from a small group until it leaves the view; a plain model shows when it really does.</summary>
  private async Task CheckCulling()
  {
    Material red = Flat(new Color(255, 0, 0));
    int lostFlat = 0, lostCube = 0, visible = 0, gone = 0;
    foreach (Vector3 normal in SpikeRectangles.Directions)
    {
      Matrix place = SpikeRectangles.Place(new Vector3(0.0f, 1000.0f, 0.0f), normal);
      Vector3 center = place.TranslationVector, right = (Vector3)place.Row1, up = (Vector3)place.Row2;
      // Both ways out of the view: sideways and upwards.
      foreach (bool sideways in new[] { true, false })
      {
        // Around the angle at which the rectangle leaves the view: half the field of view plus half its own angle.
        foreach (int degrees in Enumerable.Range(0, 8).Select(step => (sideways ? 38 : 24) + 2 * step))
        {
          Vector3 position = center + normal * 2.0f;
          float angle = MathUtil.DegreesToRadians(degrees);
          Look(position, position - normal * MathF.Cos(angle) + (sideways ? right : up) * MathF.Sin(angle), up);
          int plain = await CountRed(PlainRectangle(place, red));
          int flat = await CountRed(_rectangles.CreateGroup("Flat bounds", [place], red, _rectangles.FlatBounds));
          int cube = await CountRed(_rectangles.CreateGroup("Cube bounds", [place], red));
          if (plain == 0)
          {
            gone++;
            continue;
          }
          visible++;
          if (flat == 0) lostFlat++;
          if (cube == 0) lostCube++;
        }
      }
    }
    Report($"7 culling: {visible} views show the rectangle, {gone} no longer do; of the first, missing with flat bounds {lostFlat}, with cube bounds {lostCube}");

    async Task<int> CountRed(Entity entity)
    {
      Entity[] shown = Show(entity);
      Color[] pixels = await Capture(settle: MoveFrames);
      Hide(shown);
      return pixels.Count(pixel => pixel.R > 40 && pixel.R > 3 * pixel.G && pixel.R > 3 * pixel.B);
    }
  }

  /// <summary>8: walls before a bright backdrop, then before a backdrop of the wall's colour; any difference is light through a crack.</summary>
  private async Task CheckCracks()
  {
    const int Views = 30;
    Material wallMaterial = _materials.Get(EnMaterialKind.Unlit, new Color(70, 70, 70));
    Material bright = _materials.Get(EnMaterialKind.Unlit, new Color(255, 0, 255));
    float[] ones = [1, 1, 1, 1, 1, 1];
    float[] strips = [0.1f, 0.25f, 0.65f, 0.3f, 0.7f, 0.45f, 0.55f, 0.1f, 0.9f, 0.37f, 0.63f, 1];
    // Without FXAA, which would blur or hide single pixels.
    SetAntialiasing(false);
    foreach ((string name, float offset, bool isJunction, bool isSnapped) in new[]
    {
      ("aligned", 0.0f, false, false), ("aligned strips", 333.3f, false, false), ("aligned strips snapped", 333.3f, false, true),
      ("T-junctions", 0.0f, true, false), ("T-junctions snapped", 333.3f, true, true),
    })
    {
      var origin = new Vector3(offset, 0.0f, offset);
      var places = new List<Matrix>();
      for (int row = 0; row < 4; row++)
        places.AddRange(Grid(origin + new Vector3(0.0f, row, 0.0f), (isJunction && row % 2 == 1) || name.Contains("strips") ? strips : ones, [1], isSnapped));
      Matrix[] backdrop = [SpikeRectangles.Place(origin + new Vector3(3.0f, 2.0f, -0.05f), Vector3.UnitZ, 5.0f, 3.0f)];
      Entity[] shown = Show(_rectangles.CreateGroup("Wall", [.. places], wallMaterial));
      Entity[] behindBright = [_rectangles.CreateGroup("Bright", backdrop, bright)];
      Entity[] behindSame = [_rectangles.CreateGroup("Same", backdrop, wallMaterial)];
      int cracked = 0, total = 0, strongest = 0;
      var random = new Random(1);
      for (int view = 0; view < Views; view++)
      {
        Vector3 target = origin + new Vector3(1.5f + 3.0f * random.NextSingle(), 1.0f + 2.0f * random.NextSingle(), 0.0f);
        var away = new Vector3(3.0f * random.NextSingle() - 1.5f, 2.0f * random.NextSingle() - 1.0f, 0.3f + random.NextSingle());
        Look(target + Vector3.Normalize(away) * (1.0f + 5.0f * random.NextSingle()), target);
        Show(behindBright);
        Color[] actual = await Capture(settle: MoveFrames);
        Hide(behindBright);
        Show(behindSame);
        Color[] expected = await Capture(settle: MoveFrames);
        Hide(behindSame);
        Difference difference = Compare(expected, actual);
        if (difference.Pixels == 0) continue;
        cracked++;
        total += difference.Pixels;
        if (difference.Largest <= strongest) continue;
        strongest = difference.Largest;
        SavePixels($"08-cracks-{name.Replace(' ', '-')}-{offset:0}", actual, _capture.Width, _capture.Height);
      }
      Hide(shown);
      Report($"8 cracks, {name} at {offset} m: {cracked} of {Views} views, {total} pixels in all, largest difference {strongest}");
    }
    SetAntialiasing(true);
  }

  /// <summary>9: a long wall at a flat angle with small camera steps: flicker and brightness of its far part.</summary>
  private async Task CheckMipmaps()
  {
    const int Steps = 24;
    using Texture mipmapped = LoadTest("TEX_UV_Grid_Coord");
    using Texture plain = LoadTest("TEX_UV_Grid_Coord", withMipmaps: false);
    using Texture average = SpikeTextures.CreateAverage(GraphicsDevice, TestPath("TEX_UV_Grid_Coord"));
    Matrix[] wall = Grid(Vector3.Zero, [.. Enumerable.Repeat(1.0f, 80)], [1, 1, 1]);
    var results = new Dictionary<string, double>();
    foreach ((string name, Texture texture, TextureFilter filter) in new[]
    {
      ("average colour", average, TextureFilter.Linear), ("no mipmaps", plain, TextureFilter.Linear),
      ("mipmaps", mipmapped, TextureFilter.Linear), ("mipmaps, anisotropic", mipmapped, TextureFilter.Anisotropic),
    })
    {
      Entity[] shown = Show(_rectangles.CreateGroup("Long wall", wall, _rectangles.CreateMaterial(texture, Color.White, filter)));
      if (filter == TextureFilter.Anisotropic) await Wait(1.0f);
      double flicker = 0.0, brightness = 0.0;
      Color[]? previous = null;
      for (int step = 0; step < Steps; step++)
      {
        var position = new Vector3(-1.0f + 0.013f * step, 1.5f, 1.2f);
        Look(position, position + new Vector3(1.0f, 0.0f, -0.1f));
        Color[] image = await Capture(step == 0 ? "09-mipmaps-" + name.Replace(" ", "-").Replace(",", "") : null, step == 0 ? SettleFrames : MoveFrames);
        // The part of the wall 15 to 60 m away, around the point the camera looks at (the wall's far end is near the centre).
        Color[] far = FarPart(image, position);
        brightness += far.Average(Luminance) / Steps;
        if (previous != null && previous.Length == far.Length)
          flicker += far.Zip(previous, (a, b) => Math.Abs(Luminance(a) - Luminance(b))).Average() / (Steps - 1);
        previous = far;
      }
      Hide(shown);
      results[name] = brightness;
      Report($"9 mipmaps, {name}: far part brightness {brightness:0.00}, change per camera step {flicker:0.000}");
    }
    await ReleaseMaterial();
  }

  /// <summary>10: rebuilds groups many times with changing sizes, then loads and releases textures.</summary>
  private async Task CheckMemory()
  {
    const int Rebuilds = 300, Groups = 8, LargestGroup = 600;
    Look(new Vector3(10.0f, 8.0f, 40.0f), new Vector3(10.0f, 5.0f, 0.0f));
    Material material = _rectangles.CreateMaterial(_white, WallColor);
    var random = new Random(2);
    for (int rebuild = 0; rebuild <= Rebuilds; rebuild++)
    {
      Entity[] shown = Show([.. Enumerable.Range(0, Groups).Select(group => _rectangles.CreateGroup("Group", [.. Enumerable.Range(0, random.Next(1, LargestGroup))
        .Select(i => SpikeRectangles.Place(new Vector3(i % 20, i / 20, -group), Vector3.UnitZ))], material))]);
      await Script.NextFrame();
      await Script.NextFrame();
      Hide(shown);
      if (rebuild % 50 != 0) continue;
      await ReportMemory($"10 memory, rebuild {rebuild}");
    }

    await ReportMemory("10 textures, before");
    for (int round = 1; round <= 3; round++)
    {
      Texture[] textures = [.. Enumerable.Range(0, 20).Select(i => LoadTest(i % 2 == 0 ? "TEX_UV_Grid_Coord" : "TEX_Arrows"))];
      Entity[] shown = Show([.. textures.Select((texture, i) => _rectangles.CreateGroup("Textured",
        [SpikeRectangles.Place(new Vector3(i, 5.0f, 20.0f), Vector3.UnitZ)], _rectangles.CreateMaterial(texture, Color.White)))]);
      await ReportMemory($"10 textures, round {round} loaded");
      Hide(shown);
      await Script.NextFrame();
      foreach (Texture texture in textures) texture.Dispose();
      await ReportMemory($"10 textures, round {round} disposed");
    }
  }

  /// <summary>11: changes the texture size of a living material, and shows two sizes side by side.</summary>
  private async Task CheckTextureSize()
  {
    using Texture texture = LoadTest("TEX_Arrows");
    Material left = _rectangles.CreateMaterial(texture, Color.White), right = _rectangles.CreateMaterial(texture, Color.White);
    Entity[] shown = Show(_rectangles.CreateGroup("Left", Grid(new Vector3(-2, 0, 0), [1, 1], [1, 1]), left),
      _rectangles.CreateGroup("Right", Grid(Vector3.Zero, [1, 1], [1, 1]), right));
    Look(new Vector3(0.0f, 1.0f, 3.0f), new Vector3(0.0f, 1.0f, 0.0f));
    SetAntialiasing(false);
    Color[] before = await Capture();
    ParameterCollection parameters = right.Passes[0].Parameters;
    int permutations = parameters.PermutationCounter, layouts = parameters.LayoutCounter;
    parameters.Set(ComputeColorWorldTiledKeys.TextureSize, 2.0f);
    // One frame only: a shader that had to be compiled anew could not be ready yet.
    Color[] after = await Capture("11-texture-size", settle: 0);
    int width = _capture.Width, height = _capture.Height;
    Report($"11 texture size: left half {Compare(Crop(before, 0, 0, width / 2, height), Crop(after, 0, 0, width / 2, height))}; "
      + $"right half {Compare(Crop(before, width / 2, 0, width / 2, height), Crop(after, width / 2, 0, width / 2, height))}; "
      + $"shader permutations {permutations} -> {parameters.PermutationCounter}, layouts {layouts} -> {parameters.LayoutCounter}");
    SetAntialiasing(true);
    Hide(shown);
    await ReleaseMaterial();
  }

  /// <summary>12: draw calls of the same wall as cubes and as one group.</summary>
  private async Task CheckDrawCalls()
  {
    const int Columns = 40, Rows = 25;
    Material material = Flat(WallColor);
    Look(new Vector3(20.0f, 12.5f, 40.0f), new Vector3(20.0f, 12.5f, 0.0f));
    await Capture();
    Report($"12 draw calls, empty scene: {_capture.DrawCalls} calls, {_capture.Triangles} triangles");
    Entity[] shown = Show([.. from x in Enumerable.Range(0, Columns) from y in Enumerable.Range(0, Rows)
      select Cube(new Vector3(x + 0.5f, y + 0.5f, 0.0f), new Vector3(1.0f, 1.0f, 0.1f), material)]);
    await Capture();
    Report($"12 draw calls, {Columns * Rows} cubes: {_capture.DrawCalls} calls, {_capture.Triangles} triangles");
    Hide(shown);
    shown = Show(_rectangles.CreateGroup("Wall", Grid(Vector3.Zero, [.. Enumerable.Repeat(1.0f, Columns)], [.. Enumerable.Repeat(1.0f, Rows)]), material));
    await Capture();
    Report($"12 draw calls, {Columns * Rows} rectangles in one group: {_capture.DrawCalls} calls, {_capture.Triangles} triangles");
    Hide(shown);
  }

  #endregion

  #region Scene helpers

  /// <summary>Adds entities to the scene.</summary>
  /// <param name="entities">Entities.</param>
  /// <returns>The same entities.</returns>
  private Entity[] Show(params Entity[] entities)
  {
    foreach (Entity entity in entities) SceneSystem.SceneInstance.RootScene.Entities.Add(entity);
    return entities;
  }

  /// <summary>Removes entities from the scene.</summary>
  /// <param name="entities">Entities.</param>
  private void Hide(Entity[] entities)
  {
    foreach (Entity entity in entities) SceneSystem.SceneInstance.RootScene.Entities.Remove(entity);
  }

  /// <summary>Lets a frame pass, so nothing drawn uses textures about to be disposed.</summary>
  private async Task ReleaseMaterial()
  {
    await Script.NextFrame();
    await Script.NextFrame();
  }

  /// <summary>Today's flat material.</summary>
  /// <param name="color">Colour (sRGB).</param>
  /// <returns>Material.</returns>
  private Material Flat(Color color) => _materials.Get(EnMaterialKind.Standard, color);

  /// <summary>Today's box: the unit cube, resized.</summary>
  /// <param name="center">Centre.</param>
  /// <param name="size">Edge lengths.</param>
  /// <param name="material">Material.</param>
  /// <returns>Entity.</returns>
  private Entity Cube(Vector3 center, Vector3 size, Material material)
  {
    var entity = new Entity("Cube");
    entity.Add(new ModelComponent(_meshes.UnitCube) { Materials = { [0] = material } });
    entity.Transform.Position = center;
    entity.Transform.Scale = size;
    return entity;
  }

  /// <summary>One rectangle drawn without instancing.</summary>
  /// <param name="place">World matrix.</param>
  /// <param name="material">Material.</param>
  /// <returns>Entity.</returns>
  private Entity PlainRectangle(Matrix place, Material material)
  {
    var entity = new Entity("Plain");
    entity.Add(new ModelComponent(_rectangles.CubeBounds) { Materials = { [0] = material } });
    entity.Transform.UseTRS = false;
    entity.Transform.LocalMatrix = place;
    return entity;
  }

  /// <summary>A strong point light.</summary>
  /// <param name="position">Position.</param>
  /// <param name="withShadow">Whether it casts shadows.</param>
  /// <returns>Entity.</returns>
  private static Entity PointLight(Vector3 position, bool withShadow)
  {
    var light = new LightPoint { Radius = 12.0f, Color = new ColorRgbProvider(new Color3(1.0f, 0.8f, 0.5f)), Shadow = { Enabled = withShadow } };
    var entity = new Entity("Point light") { new LightComponent { Type = light, Intensity = 30.0f } };
    entity.Transform.Position = position;
    return entity;
  }

  /// <summary>A wall facing +Z made of columns and rows.</summary>
  /// <param name="origin">Lower left corner.</param>
  /// <param name="widths">Column widths.</param>
  /// <param name="heights">Row heights.</param>
  /// <param name="isSnapped">Whether edges are moved to multiples of <see cref="SnapStep"/>.</param>
  /// <returns>Placements.</returns>
  private static Matrix[] Grid(Vector3 origin, float[] widths, float[] heights, bool isSnapped = false)
  {
    var places = new List<Matrix>();
    float bottom = 0.0f;
    foreach (float height in heights)
    {
      float left = 0.0f;
      foreach (float width in widths)
      {
        if (isSnapped)
        {
          float x0 = Snap(origin.X + left), x1 = Snap(origin.X + left + width), y0 = Snap(origin.Y + bottom), y1 = Snap(origin.Y + bottom + height);
          places.Add(SpikeRectangles.Place(new Vector3((x0 + x1) / 2, (y0 + y1) / 2, origin.Z), Vector3.UnitZ, x1 - x0, y1 - y0));
        }
        else
        {
          places.Add(SpikeRectangles.Place(origin + new Vector3(left + width / 2, bottom + height / 2, 0.0f), Vector3.UnitZ, width, height));
        }
        left += width;
      }
      bottom += height;
    }
    return [.. places];
  }

  /// <summary>Grid for edges, in metres: a power of two, so centres and half sizes are exact in single precision.</summary>
  private const float SnapStep = 1.0f / 1024.0f;

  /// <summary>Moves a coordinate to the nearest multiple of <see cref="SnapStep"/>.</summary>
  /// <param name="value">Coordinate in metres.</param>
  /// <returns>Snapped coordinate.</returns>
  private static float Snap(float value) => MathF.Round(value / SnapStep) * SnapStep;

  /// <summary>Absolute value per component.</summary>
  /// <param name="vector">Vector.</param>
  /// <returns>Absolute vector.</returns>
  private static Vector3 Absolute(Vector3 vector) => new(MathF.Abs(vector.X), MathF.Abs(vector.Y), MathF.Abs(vector.Z));

  /// <summary>Reports the engine's and the process's memory after a garbage collection.</summary>
  /// <param name="label">Text before the numbers.</param>
  private async Task ReportMemory(string label)
  {
    // Released GPU resources are freed once the GPU has finished the frames using them.
    await Wait(0.5f);
    GC.Collect();
    GC.WaitForPendingFinalizers();
    GC.Collect();
    using var process = Process.GetCurrentProcess();
    const double Megabyte = 1024.0 * 1024.0;
    // Held for a while, so the GPU memory Windows reports can be sampled from outside at this moment.
    Report($"{DateTime.Now:HH:mm:ss} {label}: buffers {GraphicsDevice.BuffersMemory / Megabyte:0.00} MB, textures {GraphicsDevice.TextureMemory / Megabyte:0.00} MB, "
      + $"managed {GC.GetTotalMemory(false) / Megabyte:0.0} MB, process {process.PrivateMemorySize64 / Megabyte:0} MB");
    await Wait(2.0f);
  }

  #endregion

  #region Image helpers

  /// <summary>Difference of two images.</summary>
  /// <param name="Largest">Largest difference of a channel.</param>
  /// <param name="Pixels">Number of pixels further apart than <see cref="Tolerance"/>.</param>
  /// <param name="First">Index of the first such pixel; -1 = none.</param>
  /// <param name="Last">Index of the last such pixel; -1 = none.</param>
  private readonly record struct Difference(int Largest, int Pixels, int First, int Last)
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
    int largest = 0, count = 0, first = -1, last = -1;
    for (int index = 0; index < expected.Length; index++)
    {
      Color a = expected[index], b = actual[index];
      int difference = Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));
      largest = Math.Max(largest, difference);
      if (difference <= Tolerance) continue;
      count++;
      if (first < 0) first = index;
      last = index;
    }
    return new Difference(largest, count, first, last);
  }

  /// <summary>Where the differences of a whole captured image lie.</summary>
  /// <param name="difference">Difference.</param>
  /// <returns>First and last pixel as text; empty if there is no difference.</returns>
  private string Place(Difference difference) => difference.Pixels == 0 ? "" :
    $" (from {difference.First % _capture.Width},{difference.First / _capture.Width} to {difference.Last % _capture.Width},{difference.Last / _capture.Width})";

  /// <summary>Brightness of a pixel, 0 to 255.</summary>
  /// <param name="pixel">Pixel.</param>
  /// <returns>Brightness.</returns>
  private static double Luminance(Color pixel) => 0.2126 * pixel.R + 0.7152 * pixel.G + 0.0722 * pixel.B;

  /// <summary>Cuts a part out of a captured image.</summary>
  /// <param name="pixels">Image as large as the capture.</param>
  /// <param name="left">Left edge.</param>
  /// <param name="top">Top edge.</param>
  /// <param name="width">Width.</param>
  /// <param name="height">Height.</param>
  /// <returns>Pixels of the part.</returns>
  private Color[] Crop(Color[] pixels, int left, int top, int width, int height)
  {
    var result = new Color[width * height];
    for (int row = 0; row < height; row++) Array.Copy(pixels, (top + row) * _capture.Width + left, result, row * width, width);
    return result;
  }

  /// <summary>Cuts out the part of the long wall 15 to 60 m away, half a wall high.</summary>
  /// <param name="image">Captured image.</param>
  /// <param name="position">Camera position.</param>
  /// <returns>Pixels of the part.</returns>
  private Color[] FarPart(Color[] image, Vector3 position)
  {
    (int left, int upper) = Project(new Vector3(position.X + 15.0f, 1.9f, 0.0f));
    (int right, _) = Project(new Vector3(position.X + 60.0f, 1.9f, 0.0f));
    (_, int lower) = Project(new Vector3(position.X + 15.0f, 1.1f, 0.0f));
    (left, right) = (Math.Min(left, right), Math.Max(left, right));
    // The wall narrows towards its end; the strip stays inside the wall at the far edge.
    int middle = (upper + lower) / 2;
    int half = Math.Max(1, (lower - upper) / 4);
    return Crop(image, left, middle - half, Math.Max(1, right - left), 2 * half);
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
