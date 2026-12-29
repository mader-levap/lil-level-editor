using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using Stride.Core.Mathematics;
using Stride.Graphics;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting.Lamps;

/// <summary>
/// Tests for <see cref="ShadowRoom"/>.
/// </summary>
public sealed class ShadowRoomTests
{
  /// <summary>Ceiling lamp at full size.</summary>
  private static readonly ShadowRequest Lamp = new(512, 6);

  /// <summary>Halogen at full size.</summary>
  private static readonly ShadowRequest Halogen = new(512, 1);

  /// <summary>Room for one shadow map at full size, pixels.</summary>
  private const long Field = 512 * 512;

  /// <summary>Limit that is never reached.</summary>
  private const int NoLimit = int.MaxValue;

  /// <summary>
  /// While everything fits, also exactly, everyone gets what it wants. No lamps are no error.
  /// </summary>
  /// <param name="lamps">Number of ceiling lamps.</param>
  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  [InlineData(8)]
  public void Share_Fits_AllGetFullSize(int lamps)
  {
    // Arrange + Act
    int[] halvings = ShadowRoom.Share(Many(Lamp, lamps), 48 * Field, NoLimit);

    // Assert
    Assert.Equal(new int[lamps], halvings);
  }

  /// <summary>
  /// If it doesn't fit, only as many of the farthest are halved as needed.
  /// </summary>
  [Fact]
  public void Share_OneTooMany_HalvesFarthestOnly()
  {
    // Arrange: 9 lamps need 54 fields. Halving two of them frees 9.
    // Act
    int[] halvings = ShadowRoom.Share(Many(Lamp, 9), 48 * Field, NoLimit);

    // Assert
    Assert.Equal([0, 0, 0, 0, 0, 0, 0, 1, 1], halvings);
  }

  /// <summary>
  /// With many lamps the nearest keep half of the room at full size, the others are halved evenly before any is halved twice.
  /// </summary>
  [Fact]
  public void Share_Many_SparesNearest()
  {
    // Arrange + Act: 30 lamps in 48 fields. Four at full size take 24; 26 halved need 39, so some are halved again.
    int[] halvings = ShadowRoom.Share(Many(Lamp, 30), 48 * Field, NoLimit);

    // Assert
    Assert.All(halvings[..4], halving => Assert.Equal(0, halving));
    Assert.All(halvings[4..], halving => Assert.InRange(halving, 1, 2));
    Assert.Equal(halvings.Order(), halvings);
    Assert.Contains(1, halvings);
  }

  /// <summary>
  /// What doesn't fit at the smallest size either gets nothing, the farthest first.
  /// </summary>
  [Fact]
  public void Share_FarTooMany_FarthestGetNone()
  {
    // Arrange + Act: One field holds 16 maps of the smallest size, so two lamps.
    int[] halvings = ShadowRoom.Share(Many(Lamp, 4), Field, NoLimit);

    // Assert
    Assert.Equal([2, 2, ShadowRoom.None, ShadowRoom.None], halvings);
  }

  /// <summary>
  /// Not more maps are drawn than allowed, although there is room. A halogen still gets the one that is left.
  /// </summary>
  [Fact]
  public void Share_LimitOfMaps_NearestFirst()
  {
    // Arrange: Limit of 13: two lamps and one map more.
    ShadowRequest[] requests = [Lamp, Lamp, Lamp, Halogen, Halogen];

    // Act
    int[] halvings = ShadowRoom.Share(requests, 48 * Field, 13);

    // Assert
    Assert.Equal([0, 0, ShadowRoom.None, 0, ShadowRoom.None], halvings);
  }

  /// <summary>
  /// Shadow maps that are small already aren't made smaller than the smallest size.
  /// </summary>
  [Fact]
  public void Share_SmallAlready_NotHalvedFurther()
  {
    // Arrange: The far lamp covers little of the screen. The other two need 12 of 6 fields.
    ShadowRequest[] requests = [Lamp, Lamp, new(ShadowRoom.SmallestSize, 6)];

    // Act
    int[] halvings = ShadowRoom.Share(requests, 6 * Field, NoLimit);

    // Assert
    Assert.Equal(0, halvings[2]);
    Assert.Equal([1, 1], halvings[..2]);
  }

  /// <summary>
  /// Whatever is shared out really fits into Stride's texture without gaps, with the sun in it and the largest first.
  /// </summary>
  /// <param name="lamps">Number of ceiling lamps.</param>
  /// <param name="halogens">Number of halogens, in turn with the lamps.</param>
  /// <param name="withSun">Whether the sun takes a quarter of the texture.</param>
  [Theory]
  [InlineData(10, 20, true)]
  [InlineData(10, 20, false)]
  [InlineData(40, 0, true)]
  [InlineData(40, 60, true)]
  [InlineData(200, 200, false)]
  public void Share_Result_FitsIntoStridesTexture(int lamps, int halogens, bool withSun)
  {
    // Arrange: Lamps and halogens mixed; every fourth covers less of the screen.
    var requests = new List<ShadowRequest>();
    for (int i = 0; i < Math.Max(lamps, halogens); i++)
    {
      int size = i % 4 == 3 ? 256 : 512;
      if (i < lamps) requests.Add(new ShadowRequest(size, 6));
      if (i < halogens) requests.Add(new ShadowRequest(size, 1));
    }
    const int textureSize = 4096, sunSize = 1024, sunMaps = 4;
    var packer = new GuillotinePacker();
    packer.Clear(textureSize, textureSize);
    if (withSun) Assert.True(packer.TryInsert(sunSize, sunSize, sunMaps, (int _, ref Rectangle _) => { }), "The sun doesn't fit.");
    long room = (long)textureSize * textureSize - (withSun ? (long)sunSize * sunSize * sunMaps : 0);

    // Act
    int[] halvings = ShadowRoom.Share(requests, room, NoLimit);

    // Assert
    var placed = requests.Zip(halvings).Where(pair => pair.Second != ShadowRoom.None)
      .Select(pair => pair.First with { Size = pair.First.Size >> pair.Second }).OrderByDescending(request => request.Size).ToArray();
    Assert.NotEmpty(placed);
    foreach (ShadowRequest request in placed)
      Assert.True(packer.TryInsert(request.Size, request.Size, request.Maps, (int _, ref Rectangle _) => { }), $"{request} doesn't fit.");
  }

  /// <summary>
  /// Repeats a request.
  /// </summary>
  /// <param name="request">The request.</param>
  /// <param name="count">How often.</param>
  /// <returns>Requests.</returns>
  private static ShadowRequest[] Many(ShadowRequest request, int count) => [.. Enumerable.Repeat(request, count)];
}
