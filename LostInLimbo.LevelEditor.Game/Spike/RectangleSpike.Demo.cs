using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Graphics;
using Stride.Input;
using Stride.Rendering;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;

namespace LostInLimbo.LevelEditor.Spike;

/// <summary>
/// Demo of the known limits, one scene each: keys 1 to 4 choose the scene, the same key again switches to the scene without the
/// issue and back. The camera can be moved as usual.
/// </summary>
public sealed partial class RectangleSpike
{
  /// <summary>Environment variable asking for the demo: "show" = interactive, "check" = save an image of every scene and exit,
  /// "test" = interactive with simulated key presses.</summary>
  private const string DemoVariable = "LIL_SPIKE_DEMO";

  /// <summary>Fixed exposure of the demo, in stops; brighter than in the checks, for the eye.</summary>
  private const float DemoExposure = -1.0f;

  /// <summary>Keys of the scenes, in order.</summary>
  private static readonly Keys[] SceneKeys = [Keys.D1, Keys.D2, Keys.D3, Keys.D4];

  /// <summary>Bright colour behind the wall of the gap scene.</summary>
  private static readonly Color GapColor = new(255, 0, 255);

  /// <summary>Requested demo mode; null = no demo.</summary>
  private static string? DemoMode => Environment.GetEnvironmentVariable(DemoVariable);

  /// <summary>A text shown at a point of the scene.</summary>
  /// <param name="Point">Point in world space.</param>
  /// <param name="Text">Text (ASCII).</param>
  private readonly record struct Label(Vector3 Point, string Text);

  /// <summary>One demo scene in one variant.</summary>
  /// <param name="Title">What is shown.</param>
  /// <param name="Hint">What to look at.</param>
  /// <param name="Entities">Everything to draw.</param>
  /// <param name="Position">Camera position.</param>
  /// <param name="Target">Point the camera looks at.</param>
  /// <param name="Labels">Texts in the scene.</param>
  /// <param name="MarksGaps">Whether pixels of <see cref="GapColor"/> are searched for and marked.</param>
  private sealed record DemoScene(string Title, string Hint, Entity[] Entities, Vector3 Position, Vector3 Target, Label[] Labels, bool MarksGaps = false);

  /// <summary>Pattern textures of the demo.</summary>
  private Texture _bricks = default!, _stripes = default!, _grid = default!;

  /// <summary>Prepares the demo and runs it in the requested mode.</summary>
  private async Task RunDemo()
  {
    FixExposure(DemoExposure);
    _bricks = CreatePattern(BrickAt);
    _stripes = CreatePattern(StripeAt);
    _grid = LoadTest("TEX_UV_Grid_Coord");
    Func<bool, DemoScene>[] scenes = [CornerScene, SlopeScene, LeakScene, GapScene];
    if (DemoMode == "check") await CheckDemo(scenes);
    else
    {
      if (DemoMode == "test") Script.AddTask(PressKeys);
      await ShowDemo(scenes);
    }
  }

  /// <summary>Presses the scene keys on a simulated keyboard, 3 seconds apart, to test the switching without a user.</summary>
  private async Task PressKeys()
  {
    var source = new InputSourceSimulated();
    Input.Sources.Add(source);
    // Stride answers key queries from the keyboard with the highest priority only, and sorts when a device is added.
    var keyboard = new KeyboardSimulated(source) { Priority = int.MaxValue };
    source.Devices.Add(keyboard.Id, keyboard);
    int press = 0;
    foreach (Keys key in new[] { Keys.D2, Keys.D3, Keys.D3, Keys.D4, Keys.D4, Keys.D1 })
    {
      await Wait(3.0f);
      keyboard.SimulateDown(key);
      Report($"pressing {key}; keyboard captured by the UI: {GumFocus.IsKeyboardCaptured()}, window focused: {Game.Window.Focused}, keyboard read: {Input.Keyboard?.Name}");
      await Script.NextFrame();
      await Script.NextFrame();
      keyboard.SimulateUp(key);
      await Wait(1.0f);
      _capture.FilePath = System.IO.Path.Combine(_folder, $"press-{++press}-{key}.png");
      _capture.IsRequested = true;
    }
  }

  /// <summary>Interactive loop; ends with the app.</summary>
  /// <param name="scenes">Scene builders; the argument says whether the issue is shown.</param>
  private async Task ShowDemo(Func<bool, DemoScene>[] scenes)
  {
    // The editor saves the camera when it closes; the user finds it where it was before the demo.
    Game.Window.Closing += (_, _) => (_camera!.Transform.Position, _camera.Transform.Rotation) = _userCamera;
    int current = 0;
    bool withIssue = true;
    DemoScene scene = Enter(scenes[current](withIssue));
    var gaps = new List<Int2>();
    Matrix lastPose = default;
    int stillFrames = 0;
    while (true)
    {
      int pressed = GumFocus.IsKeyboardCaptured() ? -1 : Array.FindIndex(SceneKeys, key => Input.IsKeyPressed(key));
      if (pressed >= 0)
      {
        withIssue = pressed != current || !withIssue;
        Hide(scene.Entities);
        // Comparing the two variants keeps the camera where the user moved it.
        (Vector3, Quaternion) pose = (_camera!.Transform.Position, _camera.Transform.Rotation);
        bool isSameScene = pressed == current;
        current = pressed;
        scene = Enter(scenes[current](withIssue));
        if (isSameScene) (_camera.Transform.Position, _camera.Transform.Rotation) = pose;
        gaps.Clear();
        stillFrames = 0;
        Report($"  now scene {current + 1}, with issue {withIssue}");
      }

      // Gaps are searched for once the camera has stopped, since reading the image back takes a moment.
      Matrix worldPose = _camera!.Transform.WorldMatrix;
      if (worldPose != lastPose)
      {
        gaps.Clear();
        stillFrames = 0;
      }
      lastPose = worldPose;
      if (scene.MarksGaps && ++stillFrames == SettleFrames) gaps = FindGaps(await Capture(settle: 0));

      PrintScene(current, withIssue, scene, gaps);
      await Script.NextFrame();
    }
  }

  /// <summary>Saves both variants of every scene and searches the view with the most gaps.</summary>
  /// <param name="scenes">Scene builders.</param>
  private async Task CheckDemo(Func<bool, DemoScene>[] scenes)
  {
    await WarmUp();
    for (int index = 0; index < scenes.Length; index++)
    {
      foreach (bool withIssue in new[] { true, false })
      {
        DemoScene scene = Enter(scenes[index](withIssue));
        await Wait(1.0f);
        Color[] image = await Capture($"demo-{index + 1}-{(withIssue ? "issue" : "reference")}");
        Report($"demo {index + 1}, with issue {withIssue}: {FindGaps(image).Count} gap pixels");
        Hide(scene.Entities);
      }
    }

    DemoScene gapScene = Enter(GapScene(true));
    var random = new Random(3);
    var found = new List<(int Count, Vector3 Position, Vector3 Target)>();
    for (int view = 0; view < 250; view++)
    {
      var target = new Vector3(2.5f + 3.0f * random.NextSingle(), 2.0f + 2.0f * random.NextSingle(), 0.0f);
      var away = new Vector3(2.0f * random.NextSingle() - 1.0f, 1.0f * random.NextSingle() - 0.5f, 1.0f);
      Vector3 position = target + Vector3.Normalize(away) * (1.5f + 2.5f * random.NextSingle());
      Look(position, target);
      found.Add((FindGaps(await Capture(settle: MoveFrames)).Count, position, target));
    }
    Hide(gapScene.Entities);
    foreach ((int count, Vector3 position, Vector3 target) in found.OrderByDescending(view => view.Count).Take(5))
      Report(FormattableString.Invariant($"{count} gaps from new({position.X:R}f, {position.Y:R}f, {position.Z:R}f) to new({target.X:R}f, {target.Y:R}f, {target.Z:R}f)"));
  }

  /// <summary>Shows a scene and places the camera.</summary>
  /// <param name="scene">Scene.</param>
  /// <returns>The same scene.</returns>
  private DemoScene Enter(DemoScene scene)
  {
    Show(scene.Entities);
    Look(scene.Position, scene.Target);
    return scene;
  }

  #region Scenes

  /// <summary>1: a room corner. The pattern of the right wall starts anew, since its position runs along another axis.</summary>
  /// <param name="withIssue">False = the corner lies on whole metres, where the patterns happen to meet.</param>
  /// <returns>Scene.</returns>
  private DemoScene CornerScene(bool withIssue)
  {
    const float Height = 1.5f, Length = 4.0f;
    var corner = new Vector3(withIssue ? 0.4f : 0.0f, 0.0f, 0.0f);
    Matrix[] Walls(float bottom) =>
    [
      SpikeRectangles.Place(corner + new Vector3(-Length / 2, bottom + Height / 2, 0.0f), Vector3.UnitZ, Length, Height),
      SpikeRectangles.Place(corner + new Vector3(0.0f, bottom + Height / 2, Length / 2), -Vector3.UnitX, Length, Height),
    ];
    Matrix floor = SpikeRectangles.Place(corner + new Vector3(-Length / 2, 0.0f, Length / 2), Vector3.UnitY, Length, Length);
    return new DemoScene("Pattern jumps sideways around a corner",
      withIssue ? "Follow the red stripe spacing and the bricks across the corner: courses meet, vertical lines don't."
        : "Corner on whole metres: here both walls happen to fit.",
      [
        _rectangles.CreateGroup("Bricks", Walls(0.0f), _rectangles.CreateMaterial(_bricks, Color.White)),
        _rectangles.CreateGroup("Stripes", Walls(Height), _rectangles.CreateMaterial(_stripes, Color.White)),
        _rectangles.CreateGroup("Floor", [floor], Flat(WallColor)),
      ],
      corner + new Vector3(-1.9f, 1.6f, 1.9f), corner + new Vector3(0.0f, 1.5f, 0.0f), []);
  }

  /// <summary>2: surfaces that aren't axis-aligned get a stretched or squeezed pattern.</summary>
  /// <param name="withIssue">False = the same surfaces with coordinates of their own, as they should look.</param>
  /// <returns>Scene.</returns>
  private DemoScene SlopeScene(bool withIssue)
  {
    const float Spacing = 2.6f;
    (string Text, Vector3 Normal, Vector3 Up)[] surfaces =
    [
      ("wall: correct", Vector3.UnitZ, Vector3.UnitY),
      ("wall turned 45 deg: squeezed to 71 %", Vector3.Normalize(new Vector3(1.0f, 0.0f, 1.0f)), Vector3.UnitY),
      Ramp("ramp 30 deg: stretched to 115 %", 30.0f),
      Ramp("ramp 55 deg: stretched to 174 %", 55.0f),
    ];
    var places = new List<Matrix>();
    var labels = new List<Label>();
    for (int index = 0; index < surfaces.Length; index++)
    {
      (string text, Vector3 normal, Vector3 up) = surfaces[index];
      Vector3 right = Vector3.Cross(up, normal);
      var foot = new Vector3(Spacing * (index - 1.5f), 0.0f, 0.0f);
      foreach (float x in new[] { -0.5f, 0.5f })
      {
        foreach (float y in new[] { 0.5f, 1.5f })
        {
          Matrix matrix = Matrix.Identity;
          matrix.Row1 = new Vector4(right, 0.0f);
          matrix.Row2 = new Vector4(up, 0.0f);
          matrix.Row3 = new Vector4(normal, 0.0f);
          matrix.Row4 = new Vector4(foot + right * x + up * y, 1.0f);
          places.Add(matrix);
        }
      }
      labels.Add(new Label(foot + new Vector3(-0.9f, -0.15f, 0.0f), withIssue ? text : text.Split(':')[0]));
    }
    return new DemoScene("Slopes and turned walls distort the texture",
      withIssue ? "Every cell of the grid should be a square of 10 cm." : "The same surfaces as they should look.",
      [_rectangles.CreateGroup("Surfaces", [.. places], withIssue ? _rectangles.CreateMaterial(_grid, Color.White) : CreateMeshMappedMaterial(_grid))],
      new Vector3(0.0f, 3.8f, 7.4f), new Vector3(0.0f, 0.8f, 0.0f), [.. labels]);

    static (string, Vector3, Vector3) Ramp(string text, float degrees)
    {
      (float sine, float cosine) = MathF.SinCos(MathUtil.DegreesToRadians(degrees));
      return (text, new Vector3(0.0f, cosine, sine), new Vector3(0.0f, sine, -cosine));
    }
  }

  /// <summary>3: a closed room with a lamp outside. Drawn with inner sides only, light enters along the corner.</summary>
  /// <param name="withIssue">False = the outer sides of the walls are drawn, too.</param>
  /// <returns>Scene.</returns>
  private DemoScene LeakScene(bool withIssue)
  {
    const float Thickness = 0.1f;
    var center = new Vector3(0.0f, 1.5f, 0.0f);
    var inner = new Vector3(4.0f, 3.0f, 4.0f);
    var places = new List<Matrix>(SpikeRectangles.Box(center, inner, inward: true));
    if (!withIssue) places.AddRange(SpikeRectangles.Box(center, inner + new Vector3(2 * Thickness)));
    return new DemoScene("Light leaks into a closed room along its corners",
      withIssue ? "Only inner wall sides are drawn; a lamp shines outside. Look at the thin bright line in the corner."
        : "Both sides of the walls are drawn: no light gets in.",
      [_rectangles.CreateGroup("Room", [.. places], Flat(WallColor)), PointLight(center + new Vector3(2.6f, 1.0f, 0.4f), withShadow: true)],
      center + new Vector3(0.6f, 0.3f, 0.6f), center + new Vector3(2.0f, 0.0f, 2.0f), []);
  }

  /// <summary>4: a wall before a bright backdrop. Where long edges meet short ones, single pixels show through.</summary>
  /// <param name="withIssue">False = all edges meet one to one.</param>
  /// <returns>Scene.</returns>
  private DemoScene GapScene(bool withIssue)
  {
    const int Width = 8, Rows = 6;
    float[] ones = [.. Enumerable.Repeat(1.0f, Width)];
    float[] strips = [0.1f, 0.25f, 0.65f, 0.3f, 0.7f, 0.45f, 0.55f, 0.1f, 0.9f, 0.37f, 0.63f, 0.2f, 0.8f, 0.15f, 0.85f, 1.0f];
    var places = new List<Matrix>();
    for (int row = 0; row < Rows; row++) places.AddRange(Grid(new Vector3(0.0f, row, 0.0f), withIssue && row % 2 == 1 ? strips : ones, [1.0f]));
    Matrix backdrop = SpikeRectangles.Place(new Vector3(Width / 2.0f, Rows / 2.0f, -0.05f), Vector3.UnitZ, Width - 1.0f, Rows - 1.0f);
    return new DemoScene("Single pixels show through between long and short edges",
      withIssue ? "A magenta sheet stands behind the wall. Arrows point at pixels showing it; move the camera and stop for new ones."
        : "All edges meet one to one: no pixel shows through.",
      [
        _rectangles.CreateGroup("Wall", [.. places], _materials.Get(EnMaterialKind.Unlit, new Color(70, 70, 70))),
        _rectangles.CreateGroup("Backdrop", [backdrop], _materials.Get(EnMaterialKind.Unlit, GapColor)),
      ],
      GapPosition, GapTarget, [], MarksGaps: true);
  }

  /// <summary>Camera of the gap scene: the view with the most gaps found at 1920 × 1080.</summary>
  private static readonly Vector3 GapPosition = new(4.119269f, 2.6890523f, 2.710452f), GapTarget = new(3.8674994f, 3.026627f, 0.0f);

  #endregion

  #region Helpers

  /// <summary>Material showing the whole texture once per rectangle, by the mesh's own texture coordinates.</summary>
  /// <param name="texture">Texture.</param>
  /// <returns>Material.</returns>
  private Material CreateMeshMappedMaterial(Texture texture) => Material.New(GraphicsDevice, new MaterialDescriptor
  {
    Attributes = new MaterialAttributes
    {
      Diffuse = new MaterialDiffuseMapFeature(new ComputeTextureColor(texture)),
      DiffuseModel = new MaterialDiffuseLambertModelFeature(),
      MicroSurface = new MaterialGlossinessMapFeature(new ComputeFloat(0.3f)),
      Specular = new MaterialMetalnessMapFeature(new ComputeFloat(0.0f)),
      SpecularModel = new MaterialSpecularMicrofacetModelFeature(),
    },
  }, Content);

  /// <summary>Creates a 1 m pattern texture.</summary>
  /// <param name="colorAt">Colour at a point of the image, both coordinates 0 to 1, from the top left.</param>
  /// <returns>Texture.</returns>
  private Texture CreatePattern(Func<float, float, Color> colorAt)
  {
    const int Size = 512;
    var pixels = new Color[Size * Size];
    for (int y = 0; y < Size; y++)
      for (int x = 0; x < Size; x++) pixels[y * Size + x] = colorAt((x + 0.5f) / Size, (y + 0.5f) / Size);
    return SpikeTextures.Create(GraphicsDevice, pixels, Size, Size, withMipmaps: true);
  }

  /// <summary>Bricks of 25 × 12.5 cm, every other course shifted by half a brick.</summary>
  /// <param name="u">Column, 0 to 1.</param>
  /// <param name="v">Row, 0 to 1.</param>
  /// <returns>Colour.</returns>
  private static Color BrickAt(float u, float v)
  {
    const float Joint = 0.012f;
    float course = v * 8.0f;
    float along = (u + ((int)course % 2) * 0.125f) % 0.25f;
    return along < Joint || course % 1.0f / 8.0f < Joint ? new Color(215, 210, 200) : new Color(165, 95, 75);
  }

  /// <summary>Stripes of 12.5 cm; one per metre is red.</summary>
  /// <param name="u">Column, 0 to 1.</param>
  /// <param name="v">Row, 0 to 1.</param>
  /// <returns>Colour.</returns>
  private static Color StripeAt(float u, float v)
  {
    int stripe = (int)(u * 8.0f);
    return stripe == 0 ? new Color(200, 40, 40) : stripe % 2 == 0 ? new Color(120, 140, 170) : new Color(225, 225, 215);
  }

  /// <summary>Finds pixels clearly tinted in <see cref="GapColor"/>.</summary>
  /// <param name="image">Captured image.</param>
  /// <returns>Their positions.</returns>
  private List<Int2> FindGaps(Color[] image)
  {
    const int Excess = 12;
    var gaps = new List<Int2>();
    for (int index = 0; index < image.Length; index++)
      if (image[index].R > image[index].G + Excess && image[index].B > image[index].G + Excess)
        gaps.Add(new Int2(index % _capture.Width, index / _capture.Width));
    return gaps;
  }

  /// <summary>Writes the texts of a scene over the image, for this frame.</summary>
  /// <param name="number">Index of the scene.</param>
  /// <param name="withIssue">Whether the issue is shown.</param>
  /// <param name="scene">Scene.</param>
  /// <param name="gaps">Pixels to mark.</param>
  private void PrintScene(int number, bool withIssue, DemoScene scene, List<Int2> gaps)
  {
    const int Left = 420, Top = 60, LineHeight = 20, MostMarks = 60;
    DebugText.Visible = true;
    DebugText.Print($"{number + 1}: {scene.Title}  [{(withIssue ? "WITH ISSUE" : "WITHOUT ISSUE")}]", new Int2(Left, Top), Color.Yellow);
    DebugText.Print(scene.Hint, new Int2(Left, Top + LineHeight), Color.White);
    DebugText.Print("Keys 1-4: scene, same key again: with / without the issue. Fly: right mouse button + WASD, Q, E.",
      new Int2(Left, Top + 2 * LineHeight), Color.White);
    if (scene.MarksGaps)
      DebugText.Print($"Pixels showing through in this view: {gaps.Count}", new Int2(Left, Top + 3 * LineHeight), Color.Yellow);
    foreach (Int2 gap in gaps.Take(MostMarks)) DebugText.Print("<-- gap", new Int2(gap.X + 6, gap.Y - 8), Color.Yellow);

    Vector3 forward = Vector3.TransformNormal(-Vector3.UnitZ, _camera!.Transform.WorldMatrix);
    foreach (Label label in scene.Labels)
    {
      if (Vector3.Dot(label.Point - _camera.Transform.Position, forward) <= 0.0f) continue;
      Vector3 projected = Vector3.TransformCoordinate(label.Point, _camera.Get<CameraComponent>().ViewProjectionMatrix);
      Texture target = GraphicsDevice.Presenter.BackBuffer;
      DebugText.Print(label.Text, new Int2((int)((projected.X + 1.0f) / 2.0f * target.Width), (int)((1.0f - projected.Y) / 2.0f * target.Height)), Color.Yellow);
    }
  }

  #endregion
}
