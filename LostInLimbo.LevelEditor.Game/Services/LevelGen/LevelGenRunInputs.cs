using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;

namespace LostInLimbo.LevelEditor.Services.LevelGen;

/// <summary>
/// What a generation run was started from: the properties and the configuration generated from
/// them. Kept together so they always belong to the same run. An imported map brings its own.
/// </summary>
/// <remarks>
/// Both are immutable records (init-only properties; the lists in the style are read-only copies), so holding
/// references is safe. The numeric seed actually used is in <c>GenerationStatus.Seed</c>.
/// </remarks>
/// <param name="Props">Properties the run was started with; null when an imported map holds none.</param>
/// <param name="Config">Configuration generated from <paramref name="Props"/> (with the user's overrides applied) and passed to the library.</param>
public sealed record LevelGenRunInputs(PropMain? Props, CnfLevelGeneration Config);
