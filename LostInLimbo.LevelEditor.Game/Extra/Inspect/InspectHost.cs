using System;
using System.IO;
using LostInLimbo.LevelEditor.Extra.Screenshot;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.Maps;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelEditor.Ui.Main;
using LostInLimbo.LevelGen.Data.Result;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// What the inspection areas need from the editor. Called on the game thread unless noted otherwise.
/// </summary>
public sealed class InspectHost
{
  /// <summary>Finds the control of level generation; returns null while there is no UI.</summary>
  public required Func<ILevelGenControl?> FindLevelGen { get; init; }

  /// <summary>Finds the control of menu and dialogs; returns null while there is no UI.</summary>
  public required Func<IEditorUiControl?> FindUi { get; init; }

  /// <summary>Finds what takes pictures; returns null while nothing is drawn yet.</summary>
  public required Func<IScreenshotSource?> FindScreenshots { get; init; }

  /// <summary>Tells whether the main menu or a dialog is open.</summary>
  public required Func<bool> IsModalOpen { get; init; }

  /// <summary>Tells whether a machinima plays.</summary>
  public required Func<bool> IsMachinimaPlaying { get; init; }

  /// <summary>
  /// Reads a map file (pool thread); throws <see cref="IOException"/>, <see cref="UnauthorizedAccessException"/> or
  /// <see cref="InvalidDataException"/> when it cannot.
  /// </summary>
  public required Func<string, ImportedMap> ReadMap { get; init; }

  /// <summary>
  /// Writes a map file (pool thread) and returns its size in bytes; the last argument tells whether to replace an existing
  /// file. Throws <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> when it cannot.
  /// </summary>
  public Func<string, LilWorld, bool, long> WriteMap { get; init; } = WorldFileWriter.Write;
}
