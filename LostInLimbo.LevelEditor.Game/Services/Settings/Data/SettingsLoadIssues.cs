using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.Services.Settings.Data;

/// <summary>
/// What went wrong while the settings file was loaded, for telling the user.
/// </summary>
/// <param name="FilePath">Full path of the settings file.</param>
/// <param name="BackupPath">Full path the file is copied to before the next save replaces it.</param>
/// <param name="AllReset">Whether the last load could read nothing, so every setting has its default.</param>
/// <param name="Problems">One short text per problem, without repetitions.</param>
public sealed record SettingsLoadIssues(string FilePath, string BackupPath, bool AllReset, IReadOnlyList<string> Problems);
