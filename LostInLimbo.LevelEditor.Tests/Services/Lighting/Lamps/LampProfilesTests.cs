using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting.Lamps;

/// <summary>
/// Tests for <see cref="LampProfiles"/> and <see cref="LampProfileRows"/>, without a texture.
/// </summary>
public sealed class LampProfilesTests
{
  /// <summary>
  /// Lamps without a profile use the even row 0. Equal profiles share a row, which holds their values.
  /// </summary>
  [Fact]
  public void Find_EqualProfiles_ShareARow()
  {
    // Arrange
    var rows = new LampProfileRows();
    LampProfile first = LampProfile.ForPoint([1, 0]), second = LampProfile.ForPoint([0, 1]);

    // Act + Assert: Rows are given out in order, each one once.
    Assert.Equal((LampProfileRows.Even, false), (rows.Find(null, out bool isNew), isNew));
    Assert.Equal((1, true), (rows.Find(first, out isNew), isNew));
    Assert.Equal((2, true), (rows.Find(second, out isNew), isNew));
    Assert.Equal((1, false), (rows.Find(LampProfile.ForPoint([1, 0]), out isNew), isNew));

    // Assert: Values of the rows.
    float[][] table = [.. rows.Values.Chunk(LampProfile.AngleCount)];
    Assert.Equal(LampProfileRows.Capacity, table.Length);
    Assert.All(table[LampProfileRows.Even], value => Assert.Equal(1.0f, value));
    Assert.Equal(first.Values, table[1]);
    Assert.Equal(second.Values, table[2]);
  }

  /// <summary>
  /// When the table is full, further profiles are even; those in it stay.
  /// </summary>
  [Fact]
  public void Find_Full_IsEvenForNewProfiles()
  {
    // Arrange: All rows but the even one.
    var rows = new LampProfileRows();
    for (int i = 1; i < LampProfileRows.Capacity; i++) Assert.Equal(i, rows.Find(LampProfile.ForPoint([1, i * 0.01f]), out _));

    // Act + Assert
    Assert.True(rows.IsFull, "It isn't full.");
    Assert.Equal((LampProfileRows.Even, false), (rows.Find(LampProfile.ForPoint([0, 1]), out bool isNew), isNew));
    Assert.Equal(5, rows.Find(LampProfile.ForPoint([1, 5 * 0.01f]), out _));
  }

  /// <summary>
  /// A light keeps the profile it was given, and shines without one while profiles are switched off.
  /// </summary>
  [Fact]
  public void RowOf_AttachedProfile_OnlyWhileOn()
  {
    // Arrange
    var profiles = new LampProfiles();
    var light = new LightPoint();
    LampProfile profile = LampProfile.ForPoint([1, 0]);
    LampProfiles.Attach(light, profile);

    // Act + Assert: On.
    Assert.Same(profile, LampProfiles.Of(light));
    Assert.Equal(1, profiles.RowOf(light, out LampProfile? found));
    Assert.Same(profile, found);

    // Act + Assert: Off.
    profiles.IsOn = false;
    Assert.Equal(LampProfileRows.Even, profiles.RowOf(light, out found));
    Assert.Null(found);

    // Act + Assert: Another light, also one with the same settings, has none.
    profiles.IsOn = true;
    Assert.Equal(LampProfileRows.Even, profiles.RowOf(new LightPoint(), out found));
    Assert.Null(found);
  }

  /// <summary>
  /// A light can have another profile while profiles are switched off.
  /// </summary>
  [Fact]
  public void RowOf_ProfileWhileOff_IsUsedThen()
  {
    // Arrange
    var profiles = new LampProfiles();
    var light = new LightPoint();
    LampProfile usual = LampProfile.ForPoint([1, 0]), whileOff = LampProfile.ForPoint([0, 1]);
    LampProfiles.Attach(light, usual, whileOff);

    // Act + Assert
    Assert.Equal(1, profiles.RowOf(light, out LampProfile? found));
    Assert.Same(usual, found);
    profiles.IsOn = false;
    Assert.Equal(2, profiles.RowOf(light, out found));
    Assert.Same(whileOff, found);
  }

  /// <summary>
  /// A light can get another profile, but not null.
  /// </summary>
  [Fact]
  public void Attach_Again_Replaces()
  {
    // Arrange
    var light = new LightSpot();
    LampProfiles.Attach(light, LampProfile.ForPoint([1, 0]));
    LampProfile other = LampProfile.ForPoint([0, 1]);

    // Act
    LampProfiles.Attach(light, other);

    // Assert
    Assert.Same(other, LampProfiles.Of(light));
    Assert.Throws<ArgumentNullException>(() => LampProfiles.Attach(light, null!));
    Assert.Throws<ArgumentNullException>(() => LampProfiles.Attach(null!, other));
  }
}
