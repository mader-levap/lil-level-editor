using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Input;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Games;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Compositing;
using Stride.Rendering.Images;

namespace LostInLimbo.LevelEditor.Spike;

/// <summary>
/// TEMPORARY research spike: textured flat rectangles drawn with a world-tiled shader and GPU instancing. Builds test scenes,
/// moves the camera, saves and compares images, writes <c>report.txt</c> and closes the app.
/// </summary>
/// <remarks>Runs only when the environment variable <see cref="FolderVariable"/> names an output folder.</remarks>
public sealed partial class RectangleSpike : AsyncScript
{
  /// <summary>Environment variable holding the output folder; unset = no spike.</summary>
  public const string FolderVariable = "LIL_SPIKE";

  /// <summary>Frames drawn before a capture, so new entities, shaders and shadows are in the image.</summary>
  private const int SettleFrames = 6;

  /// <summary>Output folder.</summary>
  private string _folder = "";

  /// <summary>Camera of the scene.</summary>
  private Entity? _camera;

  /// <summary>Position and rotation the camera had before the spike.</summary>
  private (Vector3 Position, Quaternion Rotation) _userCamera;

  /// <summary>Captures frames.</summary>
  private readonly SpikeCapture _capture = new();

  /// <summary>Fixed exposure of the images, in stops; puts lit surfaces in the middle of the tone curve.</summary>
  private const float Exposure = -2.0f;

  /// <summary>Today's flat materials, the reference look.</summary>
  private LevelMaterials _materials = default!;

  /// <summary>Today's meshes, the reference look.</summary>
  private LevelMeshes _meshes = default!;

  /// <summary>Rectangle, groups and materials.</summary>
  private SpikeRectangles _rectangles = default!;

  /// <summary>
  /// Adds the spike to the running game if the environment variable asks for it.
  /// </summary>
  /// <param name="game">The game, with its scene loaded.</param>
  public static void StartIfRequested(Game game)
  {
    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(FolderVariable))) return;
    game.Script.Add(new RectangleSpike());
  }

  /// <inheritdoc />
  public override async Task Execute()
  {
    _folder = Environment.GetEnvironmentVariable(FolderVariable)!;
    Directory.CreateDirectory(_folder);
    File.WriteAllText(Path.Combine(_folder, "report.txt"), "");
    try
    {
      await Prepare();
      if (DemoMode != null) await RunDemo();
      else await RunChecks();
      Report("DONE");
    }
    catch (Exception exception)
    {
      Report("FAILED " + exception);
    }
    // The editor saves the camera on exit; the user finds it where it was.
    if (_camera != null) (_camera.Transform.Position, _camera.Transform.Rotation) = _userCamera;
    await Script.NextFrame();
    ((Game)Game).Exit();
  }

  /// <summary>
  /// Waits for the scene, detaches the user's camera control and inserts the capture before the UI.
  /// </summary>
  private async Task Prepare()
  {
    while (SceneSystem.SceneInstance?.RootScene is null || SceneSystem.GraphicsCompositor.Cameras[0].Camera is null)
      await Script.NextFrame();
    for (int frame = 0; frame < 30; frame++) await Script.NextFrame();
    _camera = SceneSystem.GraphicsCompositor.Cameras[0].Camera.Entity;
    // In the interactive demo the user moves the camera.
    if (DemoMode is not ("show" or "test")) _camera.Remove<BasicCameraController>();
    _userCamera = (_camera.Transform.Position, _camera.Transform.Rotation);
    // Gum wraps the asset's renderer into a collection of its own, so the forward renderer is searched for.
    SceneRendererCollection renderers = FindForwardCollection(SceneSystem.GraphicsCompositor.Game)
      ?? throw new InvalidOperationException("No collection with a forward renderer.");
    renderers.Children.Insert(renderers.Children.FindIndex(child => child is ForwardRenderer) + 1, _capture);
    _rectangles = new SpikeRectangles(GraphicsDevice, Content);
    _materials = new LevelMaterials(GraphicsDevice, Content);
    _meshes = new LevelMeshes(Services);
    FixExposure(Exposure);
  }

  /// <summary>
  /// Finds the collection holding the forward renderer.
  /// </summary>
  /// <param name="renderer">Renderer to search below.</param>
  /// <returns>The collection; null if there is none.</returns>
  private static SceneRendererCollection? FindForwardCollection(ISceneRenderer? renderer) => renderer switch
  {
    SceneCameraRenderer camera => FindForwardCollection(camera.Child),
    SceneRendererCollection list when list.Children.Any(child => child is ForwardRenderer) => list,
    SceneRendererCollection list => list.Children.Select(FindForwardCollection).FirstOrDefault(found => found != null),
    _ => null,
  };

  /// <summary>
  /// Loads a test texture with mipmaps.
  /// </summary>
  /// <param name="name">File name without extension.</param>
  /// <param name="withMipmaps">Whether to make mipmaps.</param>
  /// <returns>Texture.</returns>
  private Texture LoadTest(string name, bool withMipmaps = true) =>
    SpikeTextures.Load(GraphicsDevice, TestPath(name), withMipmaps);

  /// <summary>
  /// Path of a test texture next to the program.
  /// </summary>
  /// <param name="name">File name without extension.</param>
  /// <returns>Full path.</returns>
  private static string TestPath(string name) => Path.Combine(AppContext.BaseDirectory, "SpikeContent", name + ".png");

  /// <summary>
  /// Saves an image as PNG.
  /// </summary>
  /// <param name="name">File name without extension.</param>
  /// <param name="pixels">Pixels, row by row from the top.</param>
  /// <param name="width">Width.</param>
  /// <param name="height">Height.</param>
  private void SavePixels(string name, Color[] pixels, int width, int height) =>
    SpikeCapture.Save(Path.Combine(_folder, name + ".png"), pixels, width, height);

  /// <summary>
  /// Saves several images of one size as one sheet.
  /// </summary>
  /// <param name="name">File name without extension.</param>
  /// <param name="parts">Images.</param>
  /// <param name="width">Width of one image.</param>
  /// <param name="height">Height of one image.</param>
  /// <param name="columns">Images per row.</param>
  /// <param name="reduce">Every how many-th pixel is kept.</param>
  private void SaveSheet(string name, System.Collections.Generic.IReadOnlyList<Color[]> parts, int width, int height, int columns, int reduce)
  {
    int partWidth = width / reduce, partHeight = height / reduce;
    int rows = (parts.Count + columns - 1) / columns;
    var sheet = new Color[partWidth * columns * partHeight * rows];
    for (int part = 0; part < parts.Count; part++)
      for (int y = 0; y < partHeight; y++)
        for (int x = 0; x < partWidth; x++)
          sheet[(part / columns * partHeight + y) * partWidth * columns + part % columns * partWidth + x] = parts[part][y * reduce * width + x * reduce];
    SavePixels(name, sheet, partWidth * columns, partHeight * rows);
  }

  /// <summary>
  /// Places the camera.
  /// </summary>
  /// <param name="position">Position.</param>
  /// <param name="target">Point it looks at.</param>
  /// <param name="up">Up direction; null = +Y.</param>
  private void Look(Vector3 position, Vector3 target, Vector3? up = null)
  {
    Vector3 back = Vector3.Normalize(position - target);
    Vector3 right = Vector3.Normalize(Vector3.Cross(up ?? Vector3.UnitY, back));
    Matrix matrix = Matrix.Identity;
    matrix.Row1 = new Vector4(right, 0.0f);
    matrix.Row2 = new Vector4(Vector3.Cross(back, right), 0.0f);
    matrix.Row3 = new Vector4(back, 0.0f);
    _camera!.Transform.Position = position;
    _camera.Transform.Rotation = Quaternion.RotationMatrix(matrix);
  }

  /// <summary>
  /// Draws some frames, then captures one.
  /// </summary>
  /// <param name="name">Name of the PNG to save; null = pixels only.</param>
  /// <param name="settle">Frames to draw first.</param>
  /// <returns>Pixels, row by row from the top.</returns>
  private async Task<Color[]> Capture(string? name = null, int settle = SettleFrames)
  {
    for (int frame = 0; frame < settle; frame++) await Script.NextFrame();
    _capture.Pixels = null;
    _capture.FilePath = name == null ? null : Path.Combine(_folder, name + ".png");
    _capture.IsRequested = true;
    while (_capture.Pixels == null) await Script.NextFrame();
    return _capture.Pixels;
  }

  /// <summary>
  /// Switches FXAA on or off.
  /// </summary>
  /// <param name="isOn">Whether edges are smoothed.</param>
  private void SetAntialiasing(bool isOn)
  {
    var forward = (ForwardRenderer)FindForwardCollection(SceneSystem.GraphicsCompositor.Game)!.Children.First(child => child is ForwardRenderer);
    var effects = (PostProcessingEffects)forward.PostEffects;
    _antialiasing ??= effects.Antialiasing;
    effects.Antialiasing = isOn ? _antialiasing : null;
  }

  /// <summary>FXAA of the compositor, remembered while it is off.</summary>
  private IScreenSpaceAntiAliasingEffect? _antialiasing;

  /// <summary>
  /// Switches the automatic exposure off, so images of different scenes can be compared.
  /// </summary>
  /// <param name="exposure">Exposure in stops.</param>
  private void FixExposure(float exposure)
  {
    var forward = (ForwardRenderer)FindForwardCollection(SceneSystem.GraphicsCompositor.Game)!.Children.First(child => child is ForwardRenderer);
    // A new transform instead of changed properties: Stride rebuilds the effect only when the list changes.
    ColorTransformCollection transforms = ((PostProcessingEffects)forward.PostEffects).ColorTransforms.Transforms;
    ToneMap old = transforms.OfType<ToneMap>().Single();
    var toneMap = new ToneMap { Operator = old.Operator, AutoExposure = false, AutoKeyValue = false, TemporalAdaptation = false };
    transforms[transforms.IndexOf(old)] = toneMap;
    toneMap.Exposure = exposure;
  }

  /// <summary>
  /// Reads one pixel of a captured image.
  /// </summary>
  /// <param name="pixels">Captured pixels.</param>
  /// <param name="x">Column.</param>
  /// <param name="y">Row from the top.</param>
  /// <returns>Colour.</returns>
  private Color At(Color[] pixels, int x, int y) => pixels[y * _capture.Width + x];

  /// <summary>
  /// Lets the game run for some time.
  /// </summary>
  /// <param name="seconds">Seconds.</param>
  private async Task Wait(float seconds)
  {
    var watch = System.Diagnostics.Stopwatch.StartNew();
    while (watch.Elapsed.TotalSeconds < seconds) await Script.NextFrame();
  }

  /// <summary>
  /// Adds a line to the report.
  /// </summary>
  /// <param name="line">Text.</param>
  private void Report(string line) => File.AppendAllText(Path.Combine(_folder, "report.txt"), line + Environment.NewLine);
}
