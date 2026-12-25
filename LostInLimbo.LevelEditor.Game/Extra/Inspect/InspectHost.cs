using System;
using System.IO;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Library;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using LostInLimbo.LevelEditor.Extra.Screenshot;
using LostInLimbo.LevelEditor.Services.Effects;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.Lighting;
using LostInLimbo.LevelEditor.Services.Maps;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelEditor.Services.Options;
using LostInLimbo.LevelEditor.Services.Window;
using LostInLimbo.LevelEditor.Ui.Main;
using LostInLimbo.LevelGen.Data.Result;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// What the inspection areas need from the editor. Called on the game thread unless noted otherwise.
/// </summary>
/// <remarks>
/// The services are there before the UI, but it sets the saved state on them while it is built: ask for a control first
/// (<see cref="InspectGate.Require{T}"/>).
/// </remarks>
public sealed class InspectHost
{
  /// <summary>Finds the control of level generation; returns null while there is no UI.</summary>
  public required Func<ILevelGenControl?> FindLevelGen { get; init; }

  /// <summary>Finds the control of menu and dialogs; returns null while there is no UI.</summary>
  public required Func<IEditorUiControl?> FindUi { get; init; }

  /// <summary>Finds what takes pictures; returns null while nothing is drawn yet.</summary>
  public required Func<IScreenshotSource?> FindScreenshots { get; init; }

  /// <summary>Gets what draws the level: debug overlay and realizer.</summary>
  public required ILevelRealService LevelReal { get; init; }

  /// <summary>
  /// Puts the main camera somewhere; returns false while there is none. The pose is read with the snapshot
  /// (<see cref="InspectSnapshot.Camera"/>).
  /// </summary>
  public required Func<InspectCamera, bool> MoveCamera { get; init; }

  /// <summary>Tells what the main camera takes in; returns null while there is none. Its aspect ratio may be unusable.</summary>
  public required Func<ViewLens?> ReadLens { get; init; }

  /// <summary>Gets the effects on the finished 3D image.</summary>
  public required IRenderingEffectsService RenderingEffects { get; init; }

  /// <summary>Gets the switch of the scene lighting.</summary>
  public required ISceneLightingService SceneLighting { get; init; }

  /// <summary>Gets the options of the Options panel.</summary>
  public required IOptionsService Options { get; init; }

  /// <summary>Gets the editor window: the sizes to choose from, and restoring it.</summary>
  public required IWindowService Window { get; init; }

  /// <summary>Tells whether the main menu or a dialog is open.</summary>
  public required Func<bool> IsModalOpen { get; init; }

  /// <summary>Gets the machinima animations and which one is selected.</summary>
  public required MchLibrary MachinimaLibrary { get; init; }

  /// <summary>Gets whether a machinima plays, and the way to start and stop one.</summary>
  public required MchPlaybackState MachinimaPlayback { get; init; }

  /// <summary>
  /// Reads a map file (pool thread); throws <see cref="IOException"/>, <see cref="UnauthorizedAccessException"/> or
  /// <see cref="InvalidDataException"/> when it cannot.
  /// </summary>
  public required Func<string, ImportedMap> ReadMap { get; init; }

  /// <summary>
  /// Lists the folder with the given path, or the editor's own map folder for null, which is created when it is missing
  /// (pool thread). Throws <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> when it cannot.
  /// </summary>
  public required Func<string?, MapDirectoryListing> ListMaps { get; init; }

  /// <summary>Describes the application.</summary>
  public required Func<DatInspectApp> ReadApp { get; init; }

  /// <summary>Closes the editor, as Quit in the main menu does.</summary>
  public required Action Quit { get; init; }

  /// <summary>
  /// Writes a map file (pool thread) and returns its size in bytes; the last argument tells whether to replace an existing
  /// file. Throws <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> when it cannot.
  /// </summary>
  public Func<string, LilWorld, bool, long> WriteMap { get; init; } = WorldFileWriter.Write;
}
