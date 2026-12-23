using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.Services.LevelGen.Data;

/// <summary>
/// What goes on in level generation and what can be done now.
/// </summary>
/// <param name="IsLooping">Whether a generation loop runs.</param>
/// <param name="IsSettled">Whether nothing is going on (see <see cref="ILevelGenControl.IsSettled"/>).</param>
/// <param name="PossibleCommands">Commands that would be accepted, in the order of <see cref="EnLevelGenCommand"/>.</param>
public sealed record LevelGenControlState(bool IsLooping, bool IsSettled, IReadOnlyList<EnLevelGenCommand> PossibleCommands);
