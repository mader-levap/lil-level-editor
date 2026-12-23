using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Services.Maps;
using LostInLimbo.LevelGen.Data.Result;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Writes the world to a map file, by the rules of the Maps panel: <c>.lilmap</c> extension, an existing file is replaced
/// only on request, and the status log tells the user.
/// </summary>
public sealed class InspectExport : IInspectArea
{
  /// <summary>Route that writes the world to a file.</summary>
  public const string ExportRoute = "export";

  /// <summary>Gets the routes of this area. The export changes nothing in the editor, so nothing blocks it.</summary>
  public static IReadOnlyList<InspectRoute> AllRoutes { get; } =
  [
    InspectRoute.Change(ExportRoute,
      $"Writes the world as a map file. '{MapFileName.Extension}' is added to a name without it; the answer holds the final path. " +
      "An existing file is replaced only with 'overwrite'. 'path' must be absolute.", EnInspectBlock.None, "path", "overwrite"),
  ];

  /// <summary>How often to try to tell the user about the file, each time as long as the gate waits.</summary>
  private const int ReportAttempts = 3;

  /// <summary>Way to the game thread.</summary>
  private readonly InspectGate _gate;

  /// <summary>Takes a snapshot of the generation state (game thread).</summary>
  private readonly Func<InspectSnapshot> _takeSnapshot;

  /// <summary>Editor parts.</summary>
  private readonly InspectHost _host;

  /// <summary>
  /// Creates the area.
  /// </summary>
  /// <param name="gate">Way to the game thread.</param>
  /// <param name="takeSnapshot">Takes a snapshot of the generation state (called on the game thread).</param>
  /// <param name="host">Editor parts.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public InspectExport(InspectGate gate, Func<InspectSnapshot> takeSnapshot, InspectHost host)
  {
    _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    _takeSnapshot = takeSnapshot ?? throw new ArgumentNullException(nameof(takeSnapshot));
    _host = host ?? throw new ArgumentNullException(nameof(host));
  }

  /// <inheritdoc />
  public IReadOnlyList<InspectRoute> Routes => AllRoutes;

  /// <inheritdoc />
  public async Task<object> HandleAsync(InspectRoute route, InspectRequest request, CancellationToken stopping)
  {
    ArgumentNullException.ThrowIfNull(route);
    ArgumentNullException.ThrowIfNull(request);
    string path = ReadTarget(request);
    bool overwrite = request.Bool("overwrite", false);

    LilWorld world = await _gate.RunAsync(route.BlockedBy, () =>
    {
      InspectGate.Require(_host.FindLevelGen());
      return WorldInspector.RequireWorld(_takeSnapshot());
    }).ConfigureAwait(false);

    long bytes = Write(path, world, overwrite);
    await ReportAsync(path).ConfigureAwait(false);
    return new DatInspectExport(path, bytes);
  }

  /// <summary>
  /// Tells the user about the written file. The file is there, so an editor that does not react is no failure of the export.
  /// </summary>
  /// <param name="path">File.</param>
  /// <returns>Task that ends when the user was told, or could not be.</returns>
  private async Task ReportAsync(string path)
  {
    for (int attempt = 0; attempt < ReportAttempts; attempt++)
    {
      try
      {
        await _gate.RunAsync(EnInspectBlock.None, () =>
        {
          _host.FindLevelGen()?.ReportToolExport(path);
          return true;
        }).ConfigureAwait(false);
        return;
      }
      catch (TimeoutException)
      {
        // Work given up is never done later, so another try cannot report twice.
      }
    }
  }

  /// <summary>
  /// Reads the file to write.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Absolute path of a map file.</returns>
  /// <exception cref="InspectException">Missing or relative path, or not a usable file name.</exception>
  private static string ReadTarget(InspectRequest request)
  {
    string path = request.AbsolutePath("path");
    if (!MapFileName.TryCreate(Path.GetFileName(path), out string? fileName, out string? problem))
      throw new InspectException($"Parameter 'path' does not name a map file: {problem}");
    return Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, fileName);
  }

  /// <summary>
  /// Writes the file. Pool thread; the world is only read.
  /// </summary>
  /// <param name="path">File.</param>
  /// <param name="world">World.</param>
  /// <param name="overwrite">Whether to replace an existing file.</param>
  /// <returns>Size of the file, in bytes.</returns>
  /// <exception cref="InspectException">The file exists already or could not be written.</exception>
  private long Write(string path, LilWorld world, bool overwrite)
  {
    if (!overwrite && File.Exists(path))
      throw new InspectException($"'{path}' already exists. Give 'overwrite=true' to replace it.", InspectResponse.Conflict);

    try
    {
      return _host.WriteMap(path, world, overwrite);
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      // A bad target is the caller's problem; tell it why.
      throw new InspectException($"Could not write '{path}': {exception.Message}");
    }
  }
}
