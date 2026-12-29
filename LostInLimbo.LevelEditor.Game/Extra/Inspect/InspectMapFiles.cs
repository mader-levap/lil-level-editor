using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Services.Maps.Data;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Lists folders and map files as the Maps panel does, to find a file to import or a place to export to.
/// </summary>
public sealed class InspectMapFiles : IInspectArea
{
  /// <summary>Route that lists a folder.</summary>
  public const string ListRoute = "map-files";

  /// <summary>Gets the routes of this area.</summary>
  public static IReadOnlyList<InspectRoute> AllRoutes { get; } =
  [
    InspectRoute.Read(ListRoute, "Subfolders and map files of a folder, folders first; the editor's own map folder by default. " +
                                 "Other files are left out. Also the map imported last, which is loaded at the next start.", "folder", "offset", "limit"),
  ];

  /// <summary>Way to the game thread.</summary>
  private readonly InspectGate _gate;

  /// <summary>Editor parts.</summary>
  private readonly InspectHost _host;

  /// <summary>
  /// Creates the area.
  /// </summary>
  /// <param name="gate">Way to the game thread.</param>
  /// <param name="host">Editor parts.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public InspectMapFiles(InspectGate gate, InspectHost host)
  {
    _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    _host = host ?? throw new ArgumentNullException(nameof(host));
  }

  /// <inheritdoc />
  public IReadOnlyList<InspectRoute> Routes => AllRoutes;

  /// <inheritdoc />
  public async Task<object> HandleAsync(InspectRoute route, InspectRequest request, CancellationToken stopping)
  {
    ArgumentNullException.ThrowIfNull(route);
    ArgumentNullException.ThrowIfNull(request);
    string? folder = request.Query.ContainsKey("folder") ? request.AbsolutePath("folder") : null;
    string? lastImported = await _gate.RunAsync(route.BlockedBy, () => InspectGate.Require(_host.FindUi()).LastImportedMap).ConfigureAwait(false);

    // Not on the game thread: a computer that does not answer would freeze the editor.
    MapDirectoryListing listing = List(folder);
    var entries = listing.Directories.Select(name => Describe(listing, name, isFolder: true))
      .Concat(listing.Files.Select(name => Describe(listing, name, isFolder: false))).ToArray();
    return new DatInspectMapFiles(listing.Directory, listing.Parent, WorldInspector.Page(request, entries, entry => entry), lastImported);
  }

  /// <summary>
  /// Lists a folder. Pool thread.
  /// </summary>
  /// <param name="folder">Absolute path; null for the editor's own map folder.</param>
  /// <returns>Listing.</returns>
  /// <exception cref="InspectException">The folder is missing or cannot be read.</exception>
  private MapDirectoryListing List(string? folder)
  {
    try
    {
      return _host.ListMaps(folder);
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      // Unlike the panel, no other folder instead: the caller would take it for the one it asked for.
      throw new InspectException($"Could not list '{folder ?? "the map folder"}': {exception.Message}");
    }
  }

  /// <summary>
  /// Describes an entry.
  /// </summary>
  /// <param name="listing">Listing it is from.</param>
  /// <param name="name">Name.</param>
  /// <param name="isFolder">Whether it is a folder; otherwise a map file.</param>
  /// <returns>Description.</returns>
  private static DatInspectMapEntry Describe(MapDirectoryListing listing, string name, bool isFolder) =>
    new(name, isFolder, Path.Combine(listing.Directory, name));
}
