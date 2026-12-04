using System;
using System.Collections.Generic;
using System.Linq;
using Gum.Forms.Controls;
using Gum.Wireframe;
using Gum;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Core.Serialization;
using Stride.Engine;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Colors;
using Stride.Rendering.Lights;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;
using Stride.Rendering.Compositing;
using Stride.Rendering.ProceduralModels;
using Stride.Rendering.UI;
using Stride.UI;
using Stride.UI.Controls;
using Buffer = Stride.Graphics.Buffer;

namespace LostInLimbo.LevelEditor.Spike;

/// <summary>
/// TEMPORARY research spike for UNDERTAKING_03 phase E0 (see <c>Docs/STRIDE-RENDERING.md</c>).
/// Spawns, under one root entity, everything the room realization will need, so each technique
/// can be checked in the running app:
/// a sized cube with a lit colour material, an emissive cube, a translucent glass pane,
/// a backdrop wall with a point light and a spot light in front of it, an optional ambient light, a 1-pixel line wireframe,
/// a thick wireframe made of thin boxes, and a floating text label (Gum, projected from 3D).
/// </summary>
/// <remarks>
/// Hook it up on any entity of <c>MapScene</c> in Game Studio. Removing the entity (or closing the
/// app) runs <see cref="Cancel"/>, which removes everything this script created.
/// Delete this script, or fold it into the E1 code, once E0 is accepted.
/// </remarks>
public sealed class RenderingSpike : SyncScript
{
  #region Constants

  /// <summary>Edge length of the emissive test cube, in metres.</summary>
  private const float EmissiveCubeEdge = 0.4f;

  /// <summary>Size of the glass pane (width, height, thickness), in metres.</summary>
  private static readonly Vector3 GlassPaneSize = new(1.0f, 1.0f, 0.02f);

  /// <summary>Size of the box drawn as a 1-pixel line wireframe, in metres (encloses the spike).</summary>
  private static readonly Vector3 LineWireBoxSize = new(6.0f, 3.0f, 5.0f);

  /// <summary>Size of the box drawn as a thick wireframe (thin boxes), in metres.</summary>
  private static readonly Vector3 ThickWireBoxSize = new(1.5f, 1.0f, 1.0f);

  /// <summary>Hue change per second of the recoloured cube, in degrees.</summary>
  private const float HueDegreesPerSecond = 60.0f;

  /// <summary>Full hue circle, in degrees.</summary>
  private const float FullHueDegrees = 360.0f;

  /// <summary>Number of edges of a box.</summary>
  private const int BoxEdgeCount = 12;

  /// <summary>Size of the backdrop wall (width along X, height, thickness), in metres.</summary>
  private static readonly Vector3 WallSize = new(6.0f, 3.0f, 0.1f);

  /// <summary>Distance of both lights from the wall's face, in metres.</summary>
  private const float LightDistanceFromWall = 0.5f;

  /// <summary>Height of the point light above the floor level, in metres.</summary>
  private const float PointLightHeight = 1.5f;

  /// <summary>Height of the spot light above the floor level, in metres.</summary>
  private const float SpotLightHeight = 2.8f;

  /// <summary>Horizontal offset (along X) of the lights from the wall's centre, in metres.</summary>
  private const float LightSideOffset = 1.5f;

  /// <summary>Downward tilt of the spot light from horizontal, towards the wall, in radians (45°).</summary>
  private const float SpotTilt = MathUtil.PiOverFour;

  /// <summary>
  /// Script priority: higher than the camera controller's default 0, so this script's <c>Update</c>
  /// runs after the camera moved this frame (lower priority values run first).
  /// </summary>
  private const int RunAfterCameraPriority = 100;

  /// <summary>Edge length of the two colour-check cubes, in metres.</summary>
  private const float ColorCheckCubeEdge = 0.5f;

  /// <summary>Centre-to-centre distance of the two colour-check cubes, in metres (a small gap between them).</summary>
  private const float ColorCheckSpacing = 0.6f;

  /// <summary>Z position of the colour-check cubes, relative to the origin (in front of the sized cube).</summary>
  private const float ColorCheckZ = 1.0f;

  /// <summary>Content URL of Stride's built-in default font (assets of other packages use rooted URLs).</summary>
  private const string DefaultFontUrl = "/Stride.Engine/StrideDefaultFont";

  /// <summary>
  /// Render group of UI that must not be post-processed. The graphics compositor routes it to the
  /// UiStage, which a SingleStageRenderer draws after the ForwardRenderer (and its post effects).
  /// </summary>
  private const RenderGroup NoPostProcessRenderGroup = RenderGroup.Group31;

  /// <summary>Text size of the 3D label in UI virtual pixels (sets glyph sharpness, not world size).</summary>
  private const float Label3DTextSizePixels = 48.0f;

  /// <summary>Padding around the 3D label text, in UI virtual pixels.</summary>
  private const float Label3DPaddingPixels = 8.0f;

  /// <summary>Depth of the 3D label's UI resolution, in virtual pixels (Stride's default).</summary>
  private const float Label3DResolutionDepth = 1000.0f;

  /// <summary>Depth of the 3D label's world size, in metres (flat text; only must be non-zero).</summary>
  private const float Label3DWorldDepth = 1.0f;

  /// <summary>Backing colour behind the 3D label text (semi-transparent dark, for readability).</summary>
  private static readonly Color Label3DBackingColor = new(0, 0, 0, 160);

  #endregion

  #region Inspector properties

  /// <summary>World position all spike objects are placed around.</summary>
  [Display("Origin", "Placement")]
  public Vector3 Origin { get; set; } = Vector3.Zero;

  /// <summary>Size of the main test cube (a unit cube scaled through its transform).</summary>
  [Display("Cube size", "Materials")]
  public Vector3 CubeSize { get; set; } = new(2.0f, 0.2f, 1.0f);

  /// <summary>Diffuse colour of the main test cube.</summary>
  [Display("Cube colour", "Materials")]
  public Color CubeColor { get; set; } = new(200, 120, 60);

  /// <summary>Whether the main cube's colour cycles at runtime (tests changing a material parameter).</summary>
  [Display("Cycle cube colour", "Materials")]
  public bool CycleCubeColor { get; set; } = true;

  /// <summary>Emissive colour of the emissive test cube.</summary>
  [Display("Emissive colour", "Materials")]
  public Color EmissiveColor { get; set; } = new(255, 210, 120);

  /// <summary>Emissive intensity of the emissive test cube.</summary>
  [Display("Emissive intensity", "Materials")]
  public float EmissiveIntensity { get; set; } = 2.0f;

  /// <summary>Tint of the glass pane.</summary>
  [Display("Glass tint", "Materials")]
  public Color GlassTint { get; set; } = new(150, 200, 255);

  /// <summary>Opacity of the glass pane (0 = invisible, 1 = opaque).</summary>
  [Display("Glass alpha", "Materials")]
  public float GlassAlpha { get; set; } = 0.3f;

  /// <summary>
  /// Optional lit material asset to clone instead of building one in code (tests the asset route).
  /// Its diffuse value is overridden with <see cref="CubeColor"/>.
  /// </summary>
  [Display("Standard template (optional)", "Material assets")]
  public Material? StandardTemplate { get; set; }

  /// <summary>Optional emissive material asset to clone; its emissive colour and intensity are overridden.</summary>
  [Display("Emissive template (optional)", "Material assets")]
  public Material? EmissiveTemplate { get; set; }

  /// <summary>Optional glass material asset to clone; its diffuse value is overridden with the tint.</summary>
  [Display("Glass template (optional)", "Material assets")]
  public Material? GlassTemplate { get; set; }

  /// <summary>
  /// Signed Z position of the backdrop wall, relative to <see cref="Origin"/>; the lights stand in front
  /// of it, on the origin's side. Flip the sign if the wall hides the objects from the camera.
  /// </summary>
  [Display("Wall Z", "Wall")]
  public float WallZ { get; set; } = 2.5f;

  /// <summary>Colour of the backdrop wall.</summary>
  [Display("Wall colour", "Wall")]
  public Color WallColor { get; set; } = new(180, 180, 180);

  /// <summary>Point light radius, in metres.</summary>
  [Display("Point light radius", "Lights")]
  public float PointLightRadius { get; set; } = 4.0f;

  /// <summary>Point light intensity.</summary>
  [Display("Point light intensity", "Lights")]
  public float PointLightIntensity { get; set; } = 3.0f;

  /// <summary>Spot light range, in metres.</summary>
  [Display("Spot light range", "Lights")]
  public float SpotLightRange { get; set; } = 5.0f;

  /// <summary>Spot light inner cone angle, in degrees.</summary>
  [Display("Spot light inner angle", "Lights")]
  public float SpotLightAngleInner { get; set; } = 20.0f;

  /// <summary>Spot light outer cone angle, in degrees.</summary>
  [Display("Spot light outer angle", "Lights")]
  public float SpotLightAngleOuter { get; set; } = 35.0f;

  /// <summary>Spot light intensity.</summary>
  [Display("Spot light intensity", "Lights")]
  public float SpotLightIntensity { get; set; } = 6.0f;

  /// <summary>Whether to add an ambient light (E4 needs a dark one).</summary>
  [Display("Add ambient light", "Lights")]
  public bool AddAmbientLight { get; set; } = false;

  /// <summary>Ambient light intensity.</summary>
  [Display("Ambient intensity", "Lights")]
  public float AmbientIntensity { get; set; } = 0.1f;

  /// <summary>Colour of both wireframes.</summary>
  [Display("Wire colour", "Wireframes")]
  public Color WireColor { get; set; } = new(80, 255, 120);

  /// <summary>Thickness of the thick wireframe's bars, in metres.</summary>
  [Display("Thick wire thickness", "Wireframes")]
  public float ThickWireThickness { get; set; } = 0.03f;

  /// <summary>Text of the floating label.</summary>
  [Display("Label text", "Text")]
  public string LabelText { get; set; } = "outside.rest";

  /// <summary>World-space anchor of the floating label, relative to <see cref="Origin"/>.</summary>
  [Display("Label offset", "Text")]
  public Vector3 LabelOffset { get; set; } = new(0.0f, 2.0f, 0.0f);

  /// <summary>Text of the real 3D label (Stride UI in world space, hidden by geometry in front of it).</summary>
  [Display("3D label text", "Text")]
  public string Label3DText { get; set; } = "inside (3D)";

  /// <summary>Centre of the real 3D label, relative to <see cref="Origin"/>.</summary>
  [Display("3D label offset", "Text")]
  public Vector3 Label3DOffset { get; set; } = new(-2.0f, 1.4f, 0.0f);

  /// <summary>Height of the real 3D label in the world, in metres (the width follows the aspect).</summary>
  [Display("3D label height", "Text")]
  public float Label3DHeight { get; set; } = 0.3f;

  /// <summary>Whether the real 3D label always turns to face the camera.</summary>
  [Display("3D label billboard", "Text")]
  public bool Label3DBillboard { get; set; } = true;

  /// <summary>
  /// Optional font for the 3D label (a SpriteFont asset; a signed-distance-field font stays sharp at
  /// any distance). Empty: Stride's built-in default font.
  /// </summary>
  [Display("3D label font (optional)", "Text")]
  public SpriteFont? Label3DFont { get; set; }

  #endregion

  #region State

  /// <summary>Root entity of everything spawned; null when nothing is spawned.</summary>
  private Entity? _root;

  /// <summary>Shared unit cube model (1 × 1 × 1, centred); every box is this model, scaled.</summary>
  private Model? _unitCube;

  /// <summary>Material of the main cube; recoloured at runtime when <see cref="CycleCubeColor"/> is on.</summary>
  private Material? _cubeMaterial;

  /// <summary>GPU buffers created by this script, disposed in <see cref="Cancel"/>.</summary>
  private readonly List<Buffer> _ownedBuffers = [];

  /// <summary>Floating label; null until Gum is initialized.</summary>
  private Label? _label;

  /// <summary>Current hue of the recoloured cube, in degrees.</summary>
  private float _hueDegrees;

  /// <summary>Built-in font loaded by this script (unloaded in <see cref="Cancel"/>); null when a font asset is set.</summary>
  private SpriteFont? _loadedDefaultFont;

  #endregion

  /// <summary>
  /// Creates the spike; it runs after the camera controller (see <see cref="RunAfterCameraPriority"/>),
  /// so the projected label follows the camera without a frame of lag.
  /// </summary>
  public RenderingSpike()
  {
    Priority = RunAfterCameraPriority;
  }

  /// <inheritdoc />
  public override void Start()
  {
    SpawnAll();
  }

  /// <inheritdoc />
  public override void Update()
  {
    float deltaSeconds = (float)Game.UpdateTime.Elapsed.TotalSeconds;
    if (CycleCubeColor) CycleCubeMaterialColor(deltaSeconds);
    UpdateLabel();
  }

  /// <inheritdoc />
  public override void Cancel()
  {
    // Removing the root entity from the scene removes all its children with it.
    if (_root != null) _root.Scene = null;
    _root = null;

    _label?.RemoveFromRoot();
    _label = null;

    if (_loadedDefaultFont != null) Content.Unload(_loadedDefaultFont);
    _loadedDefaultFont = null;

    foreach (Buffer buffer in _ownedBuffers) buffer.Dispose();
    _ownedBuffers.Clear();
    _unitCube = null;
    _cubeMaterial = null;
  }

  #region Spawning

  /// <summary>
  /// Spawns every test object under one root entity added to the root scene.
  /// </summary>
  private void SpawnAll()
  {
    _root = new Entity("RenderingSpike");
    _root.Transform.Position = Origin;
    SceneSystem.SceneInstance.RootScene.Entities.Add(_root);

    _unitCube = CreateUnitCubeModel();

    // 1. Sized cube: one unit cube, sized by the transform scale, standing on y = 0.
    _cubeMaterial = StandardTemplate != null
      ? CloneWithColor(StandardTemplate, MaterialKeys.DiffuseValue, CubeColor)
      : CreateStandardMaterial(CubeColor);
    SpawnBox("Sized cube", new Vector3(0.0f, CubeSize.Y / 2.0f, 0.0f), CubeSize, _cubeMaterial);

    // 1b. Colour-space check: two static cubes that must look identical. Left: colour built into the
    // descriptor. Right: built black, then the same colour set as a parameter (the runtime recolour path).
    Material parameterMaterial = CreateStandardMaterial(Color.Black);
    SetColor(parameterMaterial, MaterialKeys.DiffuseValue, CubeColor);
    var checkSize = new Vector3(ColorCheckCubeEdge);
    SpawnBox("Colour check: descriptor", new Vector3(-ColorCheckSpacing / 2.0f, ColorCheckCubeEdge / 2.0f, ColorCheckZ), checkSize, CreateStandardMaterial(CubeColor));
    SpawnBox("Colour check: parameter", new Vector3(ColorCheckSpacing / 2.0f, ColorCheckCubeEdge / 2.0f, ColorCheckZ), checkSize, parameterMaterial);

    // 2. Emissive cube.
    Material emissiveMaterial = EmissiveTemplate != null
      ? CloneEmissive(EmissiveTemplate, EmissiveColor, EmissiveIntensity)
      : CreateEmissiveMaterial(EmissiveColor, EmissiveIntensity);
    SpawnBox("Emissive cube", new Vector3(2.0f, EmissiveCubeEdge / 2.0f, 0.0f), new Vector3(EmissiveCubeEdge), emissiveMaterial);

    // 3. Glass pane (no shadow: a shadow-casting pane would darken what is behind it).
    Material glassMaterial = GlassTemplate != null
      ? CloneWithColor(GlassTemplate, MaterialKeys.DiffuseValue, GlassTint)
      : CreateGlassMaterial(GlassTint, GlassAlpha);
    Entity glass = SpawnBox("Glass pane", new Vector3(-2.0f, GlassPaneSize.Y / 2.0f, 0.0f), GlassPaneSize, glassMaterial);
    glass.Get<ModelComponent>().IsShadowCaster = false;

    // 4. Backdrop wall, so the lights have a surface to show on.
    SpawnBox("Wall", new Vector3(0.0f, WallSize.Y / 2.0f, WallZ), WallSize, CreateStandardMaterial(WallColor));

    // 5.-7. Lights, in front of the wall.
    SpawnLights();

    // 7. Line wireframe (1 px) around the whole spike, centred above the origin.
    Material wireMaterial = CreateUnlitMaterial(WireColor);
    var lineWire = new Entity("Line wireframe") { new ModelComponent(CreateLineBoxModel(wireMaterial)) { IsShadowCaster = false } };
    lineWire.Transform.Position = new Vector3(0.0f, LineWireBoxSize.Y / 2.0f, 0.0f);
    lineWire.Transform.Scale = LineWireBoxSize;
    _root.AddChild(lineWire);

    // 8. Thick wireframe from 12 thin boxes.
    SpawnThickWireBox(new Vector3(0.0f, ThickWireBoxSize.Y / 2.0f, -2.0f), ThickWireBoxSize, ThickWireThickness, wireMaterial);

    // 9. Real 3D label (world-space Stride UI).
    SpawnLabel3D();
  }

  /// <summary>
  /// Spawns the point light and the spot light in front of the wall (the spot tilted down onto it)
  /// and, optionally, an ambient light.
  /// </summary>
  private void SpawnLights()
  {
    if (_root == null) return;

    // +1 when the wall is on the +Z side of the origin, -1 otherwise; the lights stand on the origin's side.
    float wallSide = WallZ >= 0.0f ? 1.0f : -1.0f;
    float wallFaceZ = WallZ - wallSide * WallSize.Z / 2.0f;
    float lightZ = wallFaceZ - wallSide * LightDistanceFromWall;

    var point = new Entity("Point light")
    {
      new LightComponent
      {
        Type = new LightPoint { Radius = PointLightRadius, Color = new ColorRgbProvider(EmissiveColor) },
        Intensity = PointLightIntensity,
      },
    };
    point.Transform.Position = new Vector3(LightSideOffset, PointLightHeight, lightZ);
    _root.AddChild(point);

    // A spot light shines along its local -Z. Yaw it to face the wall (identity faces -Z, a half turn
    // faces +Z), then pitch it down by the tilt, so the cone lands on the wall as an oval.
    float yawToWall = wallSide > 0.0f ? MathUtil.Pi : 0.0f;
    var spot = new Entity("Spot light")
    {
      new LightComponent
      {
        Type = new LightSpot
        {
          Range = SpotLightRange,
          AngleInner = SpotLightAngleInner,
          AngleOuter = SpotLightAngleOuter,
          Color = new ColorRgbProvider(Color.White),
        },
        Intensity = SpotLightIntensity,
      },
    };
    spot.Transform.Position = new Vector3(-LightSideOffset, SpotLightHeight, lightZ);
    spot.Transform.Rotation = Quaternion.RotationYawPitchRoll(yawToWall, -SpotTilt, 0.0f);
    _root.AddChild(spot);

    if (AddAmbientLight)
    {
      var ambient = new Entity("Ambient light")
      {
        new LightComponent { Type = new LightAmbient { Color = new ColorRgbProvider(Color.White) }, Intensity = AmbientIntensity },
      };
      _root.AddChild(ambient);
    }
  }

  /// <summary>
  /// Spawns a box from the shared unit cube with a per-entity material override.
  /// </summary>
  /// <param name="name">Entity name.</param>
  /// <param name="localPosition">Centre of the box, relative to the root.</param>
  /// <param name="size">Size of the box (the transform scale).</param>
  /// <param name="material">Material for this entity only.</param>
  /// <returns>The spawned entity.</returns>
  private Entity SpawnBox(string name, Vector3 localPosition, Vector3 size, Material material)
  {
    if (_root == null || _unitCube == null) throw new InvalidOperationException("SpawnAll must create the root and the unit cube first.");

    var model = new ModelComponent(_unitCube);
    // Material slot 0 overridden for this component only; the shared model stays untouched.
    model.Materials[0] = material;

    var entity = new Entity(name) { model };
    entity.Transform.Position = localPosition;
    entity.Transform.Scale = size;
    _root.AddChild(entity);
    return entity;
  }

  /// <summary>
  /// Spawns a wireframe box made of 12 thin boxes (bars), so the line thickness is free.
  /// </summary>
  /// <param name="center">Centre of the box, relative to the root.</param>
  /// <param name="size">Outer size of the box.</param>
  /// <param name="thickness">Bar thickness.</param>
  /// <param name="material">Bar material.</param>
  private void SpawnThickWireBox(Vector3 center, Vector3 size, float thickness, Material material)
  {
    Vector3 half = size / 2.0f;
    float[] signs = [-1.0f, 1.0f];
    foreach (float a in signs)
    {
      foreach (float b in signs)
      {
        // Bars along X, Y and Z; each bar is lengthened by its thickness so the corners close.
        SetNoShadow(SpawnBox("Bar X", center + new Vector3(0.0f, a * half.Y, b * half.Z), new Vector3(size.X + thickness, thickness, thickness), material));
        SetNoShadow(SpawnBox("Bar Y", center + new Vector3(a * half.X, 0.0f, b * half.Z), new Vector3(thickness, size.Y + thickness, thickness), material));
        SetNoShadow(SpawnBox("Bar Z", center + new Vector3(a * half.X, b * half.Y, 0.0f), new Vector3(thickness, thickness, size.Z + thickness), material));
      }
    }
  }

  /// <summary>
  /// Spawns a real 3D label: a world-space <see cref="UIComponent"/> with a text block on a dark
  /// backing. It is depth-tested, so geometry in front of it hides it (unlike the Gum label).
  /// </summary>
  private void SpawnLabel3D()
  {
    if (_root == null) return;
    if (!HasUiRenderFeature()) return;

    SpriteFont? font = Label3DFont;
    if (font == null)
    {
      // Stride's built-in font (runtime-rasterized system font), always included in the build.
      font = Content.Load<SpriteFont>(DefaultFontUrl);
      _loadedDefaultFont = font;
    }

    var text = new TextBlock
    {
      Text = Label3DText,
      Font = font,
      TextSize = Label3DTextSizePixels,
      TextColor = Color.White,
      HorizontalAlignment = HorizontalAlignment.Center,
      VerticalAlignment = VerticalAlignment.Center,
    };
    var backing = new Border
    {
      Content = text,
      BackgroundColor = Label3DBackingColor,
      Padding = new Thickness(Label3DPaddingPixels, Label3DPaddingPixels, Label3DPaddingPixels, Label3DPaddingPixels),
    };

    // UI resolution (virtual pixels) fits the text plus padding; the world size keeps that aspect
    // at the requested height, so the text is neither stretched nor clipped.
    Vector2 textPixels = font.MeasureString(Label3DText, Label3DTextSizePixels);
    var resolution = new Vector3(textPixels.X + 2.0f * Label3DPaddingPixels, textPixels.Y + 2.0f * Label3DPaddingPixels, Label3DResolutionDepth);
    float metresPerPixel = Label3DHeight / resolution.Y;

    var label = new Entity("3D label")
    {
      new UIComponent
      {
        Page = new UIPage { RootElement = backing },
        IsFullScreen = false,
        IsBillboard = Label3DBillboard,
        Resolution = resolution,
        Size = new Vector3(resolution.X * metresPerPixel, Label3DHeight, Label3DWorldDepth),
        // Drawn by the compositor's UiStage pass after post effects: crisp, not tone-mapped, still depth-tested.
        RenderGroup = NoPostProcessRenderGroup,
      },
    };
    label.Transform.Position = Label3DOffset;
    _root.AddChild(label);
  }

  /// <summary>
  /// Checks that the graphics compositor can render world-space UI (it must contain a
  /// <see cref="UIRenderFeature"/>; ours routes <see cref="NoPostProcessRenderGroup"/> to the UiStage pass).
  /// </summary>
  /// <returns>True if UI can render; otherwise false (a warning is logged).</returns>
  private bool HasUiRenderFeature()
  {
    GraphicsCompositor? compositor = SceneSystem.GraphicsCompositor;
    if (compositor != null && compositor.RenderFeatures.OfType<UIRenderFeature>().Any()) return true;

    Log.Warning("RenderingSpike: the graphics compositor has no UI render feature; the 3D label is not shown.");
    return false;
  }

  /// <summary>
  /// Turns off shadow casting of an entity's model.
  /// </summary>
  /// <param name="entity">Entity with a model component.</param>
  private static void SetNoShadow(Entity entity)
  {
    entity.Get<ModelComponent>().IsShadowCaster = false;
  }

  #endregion

  #region Meshes

  /// <summary>
  /// Generates the shared unit cube (1 × 1 × 1, centred on its origin) from Stride's procedural primitive.
  /// </summary>
  /// <returns>Unit cube model.</returns>
  private Model CreateUnitCubeModel()
  {
    Model model = new CubeProceduralModel { Size = Vector3.One }.Generate(Services);
    foreach (Mesh mesh in model.Meshes)
    {
      foreach (VertexBufferBinding binding in mesh.Draw.VertexBuffers) _ownedBuffers.Add(binding.Buffer);
      if (mesh.Draw.IndexBuffer != null) _ownedBuffers.Add(mesh.Draw.IndexBuffer.Buffer);
    }
    return model;
  }

  /// <summary>
  /// Builds a unit box (1 × 1 × 1, centred) as a line list: 12 edges, 24 vertices. Lines are always 1 pixel wide.
  /// </summary>
  /// <param name="material">Line material.</param>
  /// <returns>Line box model.</returns>
  private Model CreateLineBoxModel(Material material)
  {
    // The 8 corners of the unit box; edges connect corners that differ in exactly one coordinate.
    var corners = new Vector3[8];
    for (int index = 0; index < corners.Length; index++)
    {
      corners[index] = new Vector3((index & 1) == 0 ? -0.5f : 0.5f, (index & 2) == 0 ? -0.5f : 0.5f, (index & 4) == 0 ? -0.5f : 0.5f);
    }

    var vertices = new List<VertexPositionNormalTexture>(BoxEdgeCount * 2);
    for (int from = 0; from < corners.Length; from++)
    {
      foreach (int bit in (int[])[1, 2, 4])
      {
        int to = from | bit;
        if (to == from) continue; // each edge once: from the corner with the bit cleared
        // Lines have no meaningful normal; up is used (the material is unlit anyway).
        vertices.Add(new VertexPositionNormalTexture(corners[from], Vector3.UnitY, Vector2.Zero));
        vertices.Add(new VertexPositionNormalTexture(corners[to], Vector3.UnitY, Vector2.Zero));
      }
    }

    VertexPositionNormalTexture[] vertexArray = vertices.ToArray();
    Buffer vertexBuffer = Buffer.Vertex.New(GraphicsDevice, vertexArray, GraphicsResourceUsage.Immutable);
    _ownedBuffers.Add(vertexBuffer);

    var mesh = new Mesh
    {
      Draw = new MeshDraw
      {
        PrimitiveType = PrimitiveType.LineList,
        DrawCount = vertexArray.Length,
        VertexBuffers = [new VertexBufferBinding(vertexBuffer, VertexPositionNormalTexture.Layout, vertexArray.Length)],
      },
      // Needed for frustum culling; a mesh without bounds is culled away.
      BoundingBox = new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f)),
      MaterialIndex = 0,
    };

    var model = new Model();
    model.Meshes.Add(mesh);
    model.Materials.Add(new MaterialInstance(material));
    return model;
  }

  #endregion

  #region Materials

  /// <summary>
  /// Builds a lit, non-metallic colour material in code (same features as the scene's existing materials).
  /// </summary>
  /// <param name="color">Diffuse colour (sRGB).</param>
  /// <returns>Material.</returns>
  private Material CreateStandardMaterial(Color color)
  {
    var descriptor = new MaterialDescriptor
    {
      Attributes = new MaterialAttributes
      {
        Diffuse = new MaterialDiffuseMapFeature(new ComputeColor(color)),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
        MicroSurface = new MaterialGlossinessMapFeature(new ComputeFloat(0.3f)),
        Specular = new MaterialMetalnessMapFeature(new ComputeFloat(0.0f)),
        SpecularModel = new MaterialSpecularMicrofacetModelFeature(),
      },
    };
    return Material.New(GraphicsDevice, descriptor, Content);
  }

  /// <summary>
  /// Builds a lit material that also emits light-independent colour.
  /// </summary>
  /// <param name="color">Emissive colour (sRGB); also used as diffuse.</param>
  /// <param name="intensity">Emissive intensity.</param>
  /// <returns>Material.</returns>
  private Material CreateEmissiveMaterial(Color color, float intensity)
  {
    var descriptor = new MaterialDescriptor
    {
      Attributes = new MaterialAttributes
      {
        Diffuse = new MaterialDiffuseMapFeature(new ComputeColor(color)),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
        Emissive = new MaterialEmissiveMapFeature(new ComputeColor(color)) { Intensity = new ComputeFloat(intensity) },
      },
    };
    return Material.New(GraphicsDevice, descriptor, Content);
  }

  /// <summary>
  /// Builds an "unlit" material for overlay lines: black diffuse (lights add nothing visible) plus emissive colour.
  /// </summary>
  /// <param name="color">Line colour (sRGB).</param>
  /// <returns>Material.</returns>
  private Material CreateUnlitMaterial(Color color)
  {
    var descriptor = new MaterialDescriptor
    {
      Attributes = new MaterialAttributes
      {
        Diffuse = new MaterialDiffuseMapFeature(new ComputeColor(Color.Black)),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
        Emissive = new MaterialEmissiveMapFeature(new ComputeColor(color)) { Intensity = new ComputeFloat(1.0f) },
      },
    };
    return Material.New(GraphicsDevice, descriptor, Content);
  }

  /// <summary>
  /// Builds a translucent glass material (blend transparency; rendered in the Transparent stage).
  /// </summary>
  /// <param name="tint">Glass colour (sRGB).</param>
  /// <param name="alpha">Opacity, 0..1.</param>
  /// <returns>Material.</returns>
  private Material CreateGlassMaterial(Color tint, float alpha)
  {
    var descriptor = new MaterialDescriptor
    {
      Attributes = new MaterialAttributes
      {
        Diffuse = new MaterialDiffuseMapFeature(new ComputeColor(tint)),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
        MicroSurface = new MaterialGlossinessMapFeature(new ComputeFloat(0.9f)),
        Specular = new MaterialMetalnessMapFeature(new ComputeFloat(0.0f)),
        SpecularModel = new MaterialSpecularMicrofacetModelFeature(),
        Transparency = new MaterialTransparencyBlendFeature { Alpha = new ComputeFloat(alpha), Tint = new ComputeColor(Color.White) },
      },
    };
    return Material.New(GraphicsDevice, descriptor, Content);
  }

  /// <summary>
  /// Clones a material asset and overrides one colour parameter in every pass.
  /// </summary>
  /// <param name="template">Loaded material asset.</param>
  /// <param name="key">Colour key, e.g. <see cref="MaterialKeys.DiffuseValue"/>.</param>
  /// <param name="color">New colour (sRGB; converted to the device colour space).</param>
  /// <returns>Independent copy of the material.</returns>
  private Material CloneWithColor(Material template, ValueParameterKey<Color4> key, Color color)
  {
    // Clone: parameters live on the material, so changing a shared one would recolour every user.
    Material clone = SerializerExtensions.Clone(template);
    SetColor(clone, key, color);
    return clone;
  }

  /// <summary>
  /// Clones an emissive material asset and overrides its emissive colour and intensity.
  /// </summary>
  /// <param name="template">Loaded emissive material asset.</param>
  /// <param name="color">Emissive colour (sRGB).</param>
  /// <param name="intensity">Emissive intensity.</param>
  /// <returns>Independent copy of the material.</returns>
  private Material CloneEmissive(Material template, Color color, float intensity)
  {
    Material clone = SerializerExtensions.Clone(template);
    SetColor(clone, MaterialKeys.EmissiveValue, color);
    foreach (MaterialPass pass in clone.Passes) pass.Parameters.Set(MaterialKeys.EmissiveIntensity, intensity);
    return clone;
  }

  /// <summary>
  /// Sets a colour parameter in every pass of a material. Parameters are raw shader values, so the
  /// sRGB colour is converted to the device colour space (linear in this project) first.
  /// </summary>
  /// <param name="material">Material to change.</param>
  /// <param name="key">Colour key.</param>
  /// <param name="color">New colour (sRGB).</param>
  private void SetColor(Material material, ValueParameterKey<Color4> key, Color color)
  {
    Color4 deviceColor = ((Color4)color).ToColorSpace(GraphicsDevice.ColorSpace);
    foreach (MaterialPass pass in material.Passes) pass.Parameters.Set(key, deviceColor);
  }

  /// <summary>
  /// Cycles the main cube's diffuse colour: proves a compiled material can be recoloured at runtime.
  /// </summary>
  /// <param name="deltaSeconds">Frame time, in seconds.</param>
  private void CycleCubeMaterialColor(float deltaSeconds)
  {
    if (_cubeMaterial == null) return;
    _hueDegrees = (_hueDegrees + HueDegreesPerSecond * deltaSeconds) % FullHueDegrees;
    var color = (Color)new ColorHSV(_hueDegrees, 1.0f, 1.0f, 1.0f).ToColor();
    SetColor(_cubeMaterial, MaterialKeys.DiffuseValue, color);
  }

  #endregion

  #region Label

  /// <summary>
  /// Creates the label once Gum is ready, then keeps it over the projected 3D anchor
  /// (hidden while the anchor is behind the camera).
  /// </summary>
  private void UpdateLabel()
  {
    if (_root == null) return;
    if (_label == null)
    {
      if (!GumService.Default.IsInitialized) return; // Gum not ready yet; retry next frame
      _label = GumUiFactory.CreateLabel(LabelText, EditorTheme.Palette.TextPrimary);
      _label.AddToRoot();
    }

    CameraComponent? camera = SceneSystem.GraphicsCompositor?.Cameras.Count > 0 ? SceneSystem.GraphicsCompositor.Cameras[0].Camera : null;
    if (camera == null)
    {
      _label.IsVisible = false;
      return;
    }

    // camera.ViewProjectionMatrix is only recomputed at render time, so during Update it still holds
    // the previous frame's camera (the label would lag one frame). Build the view from the camera's
    // current transform instead; the projection only changes on resize, so last frame's is fine.
    TransformComponent cameraTransform = camera.Entity.Transform;
    cameraTransform.UpdateWorldMatrix();
    Matrix viewProjection = Matrix.Invert(cameraTransform.WorldMatrix) * camera.ProjectionMatrix;

    // Clip space: W <= 0 means the point is behind the camera.
    Vector3 anchor = Origin + LabelOffset;
    Vector4 clip = Vector3.Transform(anchor, viewProjection);
    if (clip.W <= 0.0f)
    {
      _label.IsVisible = false;
      return;
    }

    // Normalized device coordinates (-1..1, Y up) to Gum canvas pixels (Y down), centred on the anchor.
    float ndcX = clip.X / clip.W;
    float ndcY = clip.Y / clip.W;
    float screenX = (ndcX * 0.5f + 0.5f) * GraphicalUiElement.CanvasWidth;
    float screenY = (0.5f - ndcY * 0.5f) * GraphicalUiElement.CanvasHeight;
    _label.X = screenX - _label.Width / 2.0f;
    _label.Y = screenY - _label.Height / 2.0f;
    _label.IsVisible = true;
  }

  #endregion
}
