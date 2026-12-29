using System;
using System.Runtime.CompilerServices;
using Stride.Core.Diagnostics;
using Stride.Graphics;
using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Services.Lighting.Lamps;

/// <summary>
/// The light profiles of all lamps, with the texture from which the shaders read them. One for all of a compositor's <see cref="LampLightRenderer"/>s.
/// </summary>
/// <remarks>
/// Stride's lights have no place for a profile, so <see cref="Attach"/> keeps it next to them. See section 3 of <c>Docs/Stride/STRIDE-RENDERING.md</c>.
/// Game thread only, except for <see cref="Attach"/> and <see cref="Of"/>.
/// </remarks>
public sealed class LampProfiles : IDisposable
{
  /// <summary>Log of this class.</summary>
  private static readonly Logger Log = GlobalLogger.GetLogger(nameof(LampProfiles));

  /// <summary>Profile of each light that has one. It forgets a light that nobody uses any more.</summary>
  private static readonly ConditionalWeakTable<ILight, Entry> Attached = [];

  /// <summary>Profiles in the texture.</summary>
  private readonly LampProfileRows _rows = new();

  /// <summary>Whether <see cref="Texture"/> lacks a profile.</summary>
  private bool _isTextureOld;

  /// <summary>Whether it was reported that there are too many profiles.</summary>
  private bool _isFullReported;

  /// <summary>Whether lamps shine as their profiles say. Otherwise all do as without one.</summary>
  public bool IsOn { get; set; } = true;

  /// <summary>One row for each profile; null before the first frame.</summary>
  public Texture? Texture { get; private set; }

  /// <summary>
  /// Gives a light a profile. Its axis is the direction in which the light's entity looks, also for a point light.
  /// </summary>
  /// <param name="light">The light.</param>
  /// <param name="profile">The profile.</param>
  /// <param name="whileOff">
  /// Profile while profiles are switched off; null for none. A cone that is too wide for a spot light needs one then too.
  /// </param>
  /// <exception cref="ArgumentNullException"><paramref name="light"/> or <paramref name="profile"/> is null.</exception>
  public static void Attach(ILight light, LampProfile profile, LampProfile? whileOff = null)
  {
    ArgumentNullException.ThrowIfNull(light);
    ArgumentNullException.ThrowIfNull(profile);
    Attached.AddOrUpdate(light, new Entry(profile, whileOff));
  }

  /// <summary>
  /// Finds the profile of a light.
  /// </summary>
  /// <param name="light">The light.</param>
  /// <param name="isOn">Whether profiles are switched on.</param>
  /// <returns>Its profile; null when it has none.</returns>
  public static LampProfile? Of(ILight light, bool isOn = true) => !Attached.TryGetValue(light, out Entry? entry) ? null : isOn ? entry.Profile : entry.WhileOff;

  /// <summary>
  /// Finds the row of a light's profile in the texture, and makes one if needed.
  /// </summary>
  /// <param name="light">The light.</param>
  /// <param name="profile">Its profile; null when it shines as without one.</param>
  /// <returns>The row; <see cref="LampProfileRows.Even"/> without a profile.</returns>
  public int RowOf(ILight light, out LampProfile? profile)
  {
    profile = Of(light, IsOn);
    if (profile == null) return LampProfileRows.Even;

    int row = _rows.Find(profile, out bool isNew);
    _isTextureOld |= isNew;
    if (row != LampProfileRows.Even) return row;

    if (!_isFullReported) Log.Warning($"There are more than {LampProfileRows.Capacity - 1} different light profiles. Lamps with further ones shine as without a profile.");
    _isFullReported = true;
    profile = null;
    return row;
  }

  /// <summary>
  /// Makes the texture, if there is none or profiles were added.
  /// </summary>
  /// <param name="device">Graphics device.</param>
  public void UpdateTexture(GraphicsDevice device)
  {
    if (Texture != null && !_isTextureOld) return;
    Texture?.Dispose();
    Half[] values = Array.ConvertAll(_rows.Values, value => (Half)value);
    Texture = Texture.New2D(device, LampProfile.AngleCount, LampProfileRows.Capacity, PixelFormat.R16_Float, values);
    _isTextureOld = false;
  }

  /// <inheritdoc />
  public void Dispose()
  {
    Texture?.Dispose();
    Texture = null;
  }

  /// <summary>
  /// The profiles of a light.
  /// </summary>
  /// <param name="Profile">The usual one.</param>
  /// <param name="WhileOff">The one while profiles are switched off; null for none.</param>
  private sealed record Entry(LampProfile Profile, LampProfile? WhileOff);
}
