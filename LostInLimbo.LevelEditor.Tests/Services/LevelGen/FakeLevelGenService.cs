using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelGen;

/// <summary>
/// Scriptable <see cref="ILevelGenService"/> for headless tests: queries return what the test set, commands return
/// the configured results, are recorded, and bump <see cref="CommandVersion"/> when they succeed. Like the real
/// service, a successful Start or Step reports <see cref="EnGenResult.Running"/> at once.
/// </summary>
internal sealed class FakeLevelGenService : ILevelGenService
{
  /// <summary>Catalogs to choose from.</summary>
  public FakeCatalogLibrary Catalogs { get; } = new();

  /// <inheritdoc />
  ICatalogLibrary ILevelGenService.Catalogs => Catalogs;

  /// <inheritdoc />
  public ThmCatalog? Catalog => Catalogs.Get(Catalogs.Selected.Id).Catalog;

  /// <inheritdoc />
  public IReadOnlyList<string> CatalogProblems => Catalogs.Get(Catalogs.Selected.Id).Problems;

  /// <summary>
  /// Makes the picked catalog unusable. The commands' results stay as set.
  /// </summary>
  /// <param name="problems">Why it can't be used.</param>
  public void LoseCatalog(params string[] problems) => Catalogs.Break(Catalogs.Selected.Id, problems);

  /// <summary>Status returned by <see cref="Status"/>.</summary>
  public GenerationStatus CurrentStatus { get; set; } = GenerationStatus.Default;

  /// <summary>World returned by <see cref="World"/>.</summary>
  public LilWorld? CurrentWorld { get; set; }

  /// <summary>Run inputs returned by <see cref="RunInputs"/>.</summary>
  public LevelGenRunInputs? CurrentRunInputs { get; set; }

  /// <summary>Imported map returned by <see cref="Imported"/>; set by a successful <see cref="Import"/>.</summary>
  public ImportedMap? CurrentImport { get; set; }

  /// <summary>Result of <see cref="Import"/>.</summary>
  public bool ImportResult { get; set; } = true;

  /// <summary>Generation result a successful <see cref="Import"/> reports.</summary>
  public EnGenResult ImportedStatus { get; set; } = EnGenResult.Finished;

  /// <summary>Result of <see cref="Start"/>.</summary>
  public bool StartResult { get; set; } = true;

  /// <summary>Result of <see cref="Step"/>.</summary>
  public bool StepResult { get; set; } = true;

  /// <inheritdoc />
  public string? StartProblem { get; set; }

  /// <summary>Result of <see cref="Pause"/>.</summary>
  public bool PauseResult { get; set; } = true;

  /// <summary>Result of <see cref="Cancel"/>.</summary>
  public bool CancelResult { get; set; } = true;

  /// <summary>Result of <see cref="Clear"/>.</summary>
  public bool ClearResult { get; set; } = true;

  /// <summary>Names of the commands called, in order.</summary>
  public List<string> Calls { get; } = [];

  /// <summary>Properties given to the last <see cref="Start"/> or <see cref="Step"/>.</summary>
  public PropMain? LastProps { get; private set; }

  /// <summary>Overrides given to the last <see cref="Start"/> or <see cref="Step"/>.</summary>
  public LevelGenConfigOverrides? LastOverrides { get; private set; }

  /// <inheritdoc />
  public long CommandVersion { get; set; }

  /// <inheritdoc />
  public bool Start(PropMain props, LevelGenConfigOverrides? overrides = null)
  {
    Calls.Add(nameof(Start));
    LastProps = props;
    LastOverrides = overrides;
    return Running(Counted(StartResult));
  }

  /// <inheritdoc />
  public bool Step(PropMain props, LevelGenConfigOverrides? overrides = null)
  {
    Calls.Add(nameof(Step));
    LastProps = props;
    LastOverrides = overrides;
    return Running(Counted(StepResult));
  }

  /// <inheritdoc />
  public bool Pause()
  {
    Calls.Add(nameof(Pause));
    return PauseResult;
  }

  /// <inheritdoc />
  public bool Cancel()
  {
    Calls.Add(nameof(Cancel));
    return CancelResult;
  }

  /// <inheritdoc />
  public bool Clear()
  {
    Calls.Add(nameof(Clear));
    return Counted(ClearResult);
  }

  /// <inheritdoc />
  public bool Import(ImportedMap map)
  {
    Calls.Add(nameof(Import));
    if (!Counted(ImportResult)) return false;
    CurrentImport = map;
    CurrentWorld = map.World;
    CurrentRunInputs = map.World.Meta.Config is { } config ? new LevelGenRunInputs(map.World.Meta.Props, config) : null;
    SetResult(ImportedStatus);
    return true;
  }

  /// <inheritdoc />
  public ImportedMap? Imported() => CurrentImport;

  /// <inheritdoc />
  public GenerationStatus Status() => CurrentStatus;

  /// <inheritdoc />
  public LilWorld? World() => CurrentWorld;

  /// <inheritdoc />
  public LevelGenRunInputs? RunInputs() => CurrentRunInputs;

  /// <summary>
  /// Sets the status to one with the given result.
  /// </summary>
  /// <param name="result">Result.</param>
  public void SetResult(EnGenResult result) => CurrentStatus = CurrentStatus with { Result = result };

  /// <summary>
  /// Bumps <see cref="CommandVersion"/> when a command succeeded, as the real service does.
  /// </summary>
  /// <param name="succeeded">Whether the command succeeded.</param>
  /// <returns><paramref name="succeeded"/>.</returns>
  private bool Counted(bool succeeded)
  {
    if (succeeded) CommandVersion++;
    return succeeded;
  }

  /// <summary>
  /// Reports a run in progress when a run command succeeded.
  /// </summary>
  /// <param name="started">Whether the command started (or resumed) a run.</param>
  /// <returns><paramref name="started"/>.</returns>
  private bool Running(bool started)
  {
    if (started) SetResult(EnGenResult.Running);
    return started;
  }
}
