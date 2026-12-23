using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Evaluation;
using LostInLimbo.LevelEditor.Extra.Machinima.Storage;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Extra.Machinima;

/// <summary>
/// Headless tests for <see cref="MchAnimationSerializer"/> (machinima JSON files).
/// </summary>
public sealed class MchAnimationSerializerTests
{
  /// <summary>Builds a file with one camera track holding the given waypoint JSON objects.</summary>
  /// <param name="waypoints">Waypoint JSON objects, comma-separated.</param>
  /// <returns>File JSON.</returns>
  private static string FileWith(string waypoints) =>
    $$"""{ "formatVersion": 1, "name": "Test", "tracks": [ { "waypoints": [ {{waypoints}} ] } ] }""";

  /// <summary>
  /// Rotations that rounded angles can express are written as angles, and an aim is written without a key rotation.
  /// Regression: rounding made many rotations count as different from themselves, so a quaternion was written as well.
  /// </summary>
  [Fact]
  public void Serialize_NeverWritesNeedlessRotation()
  {
    for (int yaw = 0; yaw < 360; yaw++)
    {
      // Arrange: A plain waypoint, and one aiming at a point from the same direction.
      MchWaypoint plain = MchWaypoint.FromYawPitchRoll(0f, Vector3.Zero, yaw, 20f, 5f);
      float radians = MathUtil.DegreesToRadians(yaw);
      MchWaypoint aiming = MchWaypoint.FromLookAt(1f, Vector3.Zero, new Vector3(MathF.Sin(radians), 0.5f, MathF.Cos(radians)));

      // Act: Write each on its own.
      string plainJson = MchAnimationSerializer.Serialize(new MchAnimation("Plain", [new MchTrack("t", MchTarget.MainCamera, [plain])]));
      string aimingJson = MchAnimationSerializer.Serialize(new MchAnimation("Aiming", [new MchTrack("t", MchTarget.MainCamera, [aiming])]));

      // Assert: Angles only, and the point only.
      Assert.Contains("\"yawPitchRoll\"", plainJson);
      Assert.DoesNotContain("\"rotation\"", plainJson);
      Assert.DoesNotContain("\"rotation\"", aimingJson);
      Assert.DoesNotContain("\"yawPitchRoll\"", aimingJson);
    }
  }

  /// <summary>An animation with every kind of waypoint survives writing and reading: same settings, same sampled poses.</summary>
  [Fact]
  public void RoundTrip_KeepsAnimation()
  {
    // Arrange: Two tracks mixing look-at, plain, custom-key and eased waypoints; the second animates a named entity.
    var camera = new MchTrack("Camera", MchTarget.MainCamera,
    [
      MchWaypoint.FromLookAt(0f, new Vector3(10f, 2f, -3f), new Vector3(0f, 1f, 0f), EnMchEasing.EaseOut),
      MchWaypoint.FromYawPitchRoll(1.5f, new Vector3(4f, 3f, 2f), 30f, -10f, 5f),
      new MchWaypoint(3f, new Vector3(1f, 1f, 1f), Quaternion.RotationYawPitchRoll(0.3f, 0.1f, 0f), EnMchEasing.Linear, new Vector3(0f, 0f, -5f)),
    ], EnMchInterpolation.Smooth);
    var prop = new MchTrack("Prop", MchTarget.Entity("Lamp"),
    [
      MchWaypoint.FromYawPitchRoll(0f, Vector3.Zero, 0f, 0f, 0f),
      MchWaypoint.FromYawPitchRoll(2f, Vector3.UnitY, 90f, 0f, 0f),
    ], EnMchInterpolation.Linear);
    var original = new MchAnimation("Mixed ó", [camera, prop], 0.5f, 2f);

    // Act: Write, then read.
    string json = MchAnimationSerializer.Serialize(original);
    MchAnimation loaded = MchAnimationSerializer.Deserialize(json);

    // Assert: Settings and targets kept; poses match at many times.
    Assert.Equal(original.Name, loaded.Name);
    Assert.Equal(original.PreRollSeconds, loaded.PreRollSeconds);
    Assert.Equal(original.PostRollSeconds, loaded.PostRollSeconds);
    Assert.Equal(original.Loop, loaded.Loop);
    Assert.Equal(MchTarget.Entity("Lamp"), loaded.Tracks[1].Target);
    for (int t = 0; t < original.Tracks.Count; t++)
    {
      Assert.Equal(original.Tracks[t].Interpolation, loaded.Tracks[t].Interpolation);
      for (float time = 0f; time <= original.Tracks[t].EndSeconds; time += 0.1f)
      {
        MchPose expected = MchTrackSampler.Sample(original.Tracks[t], time);
        MchPose actual = MchTrackSampler.Sample(loaded.Tracks[t], time);
        MchTestHelpers.AssertNear(expected.Position, actual.Position);
        MchTestHelpers.AssertSameRotation(expected.Rotation, actual.Rotation);
      }
    }
  }

  /// <summary>
  /// Written files are readable: camelCase, enum names, letters unescaped, one waypoint per line, and only the needed
  /// rotation members (look-at alone when the key rotation is the aim; angles for plain waypoints).
  /// </summary>
  [Fact]
  public void Serialize_IsCompactAndReadable()
  {
    // Arrange: A look-at waypoint and a plain one.
    var animation = new MchAnimation("Pokój",
    [
      new MchTrack("Camera", MchTarget.MainCamera,
      [
        MchWaypoint.FromLookAt(0f, new Vector3(5f, 1f, 0f), Vector3.Zero),
        MchWaypoint.FromYawPitchRoll(2f, new Vector3(0f, 1f, 5f), 45f, -35f, 0f, EnMchEasing.EaseInOut),
      ]),
    ]);

    // Act: Write.
    string json = MchAnimationSerializer.Serialize(animation);

    // Assert: Expected lines.
    Assert.Contains("\"name\": \"Pokój\"", json);
    Assert.Contains("\"target\": {\"kind\":\"MainCamera\"}", json);
    Assert.Contains("\"interpolation\": \"Smooth\"", json);
    Assert.Contains("{\"time\":0,\"position\":[5,1,0],\"lookAt\":[0,0,0]}", json);
    Assert.Contains("{\"time\":2,\"position\":[0,1,5],\"yawPitchRoll\":[45,-35,0],\"easing\":\"EaseInOut\"}", json);
    Assert.DoesNotContain("\"rotation\"", json);
  }

  /// <summary>A hand-written file with each rotation form is read; missing optional members take their defaults.</summary>
  [Fact]
  public void Deserialize_HandWrittenRotationForms_AreRead()
  {
    // Arrange: Look-at, yaw/pitch/roll and quaternion waypoints; no target, interpolation, rolls or loop given.
    string json = FileWith("""
      { "time": 0, "position": [0, 1, 5], "lookAt": [0, 1, 0] },
      { "time": 1, "position": [0, 1, 5], "yawPitchRoll": [90, 0, 0] },
      { "time": 2, "position": [0, 1, 5], "rotation": [0, 0, 0, 1], "easing": "EaseIn" }
      """);

    // Act: Read.
    MchAnimation animation = MchAnimationSerializer.Deserialize(json);
    MchTrack track = Assert.Single(animation.Tracks);

    // Assert: Defaults and the three rotations.
    Assert.Equal(MchAnimation.DefaultPreRollSeconds, animation.PreRollSeconds);
    Assert.False(animation.Loop);
    Assert.Equal(MchTarget.MainCamera, track.Target);
    Assert.Equal(EnMchInterpolation.Smooth, track.Interpolation);
    Assert.Equal("Track 1", track.Name);
    Assert.Equal(new Vector3(0f, 1f, 0f), track.Waypoints[0].LookAtPoint);
    MchTestHelpers.AssertSameRotation(MchTestHelpers.Yaw(0f), track.Waypoints[0].Rotation); // looking along −Z
    MchTestHelpers.AssertSameRotation(MchTestHelpers.Yaw(90f), track.Waypoints[1].Rotation);
    MchTestHelpers.AssertSameRotation(Quaternion.Identity, track.Waypoints[2].Rotation);
    Assert.Equal(EnMchEasing.EaseIn, track.Waypoints[2].Easing);
  }

  /// <summary>
  /// Waypoint names: written first when set and left out when not; read back trimmed; a missing, empty or blank name
  /// reads as no name.
  /// </summary>
  [Fact]
  public void WaypointName_OptionalLabel()
  {
    // Arrange: One named and one unnamed waypoint.
    var animation = new MchAnimation("Named",
    [
      new MchTrack("Camera", MchTarget.MainCamera,
      [
        MchWaypoint.FromLookAt(0f, new Vector3(5f, 1f, 0f), Vector3.Zero) with { Name = "door" },
        MchWaypoint.FromYawPitchRoll(2f, new Vector3(0f, 1f, 5f), 0f, 0f, 0f),
      ]),
    ]);

    // Act: Write and read back; read a hand-written file with blank and padded names.
    string json = MchAnimationSerializer.Serialize(animation);
    MchTrack loaded = MchAnimationSerializer.Deserialize(json).Tracks[0];
    MchTrack handWritten = MchAnimationSerializer.Deserialize(FileWith("""
      { "name": "  ", "time": 0, "position": [0, 0, 0], "rotation": [0, 0, 0, 1] },
      { "name": " lamp ", "time": 1, "position": [0, 0, 0], "rotation": [0, 0, 0, 1] }
      """)).Tracks[0];

    // Assert: Name first on its line, absent for the unnamed one; names restored.
    Assert.Contains("{\"name\":\"door\",\"time\":0,", json);
    Assert.Contains("{\"time\":2,", json);
    Assert.Equal("door", loaded.Waypoints[0].Name);
    Assert.Null(loaded.Waypoints[1].Name);
    Assert.Null(handWritten.Waypoints[0].Name);
    Assert.Equal("lamp", handWritten.Waypoints[1].Name);
  }

  /// <summary>
  /// The description: written right after the name with line breaks as <c>\n</c>, left out when empty, read back
  /// as written; missing, null or blank reads as empty; <c>\r\n</c> becomes <c>\n</c> and the ends are trimmed.
  /// </summary>
  [Fact]
  public void Description_OptionalMultiLine()
  {
    // Arrange: A described and an undescribed animation.
    MchAnimation plain = MchAnimationSerializer.Deserialize(FileWith("""{ "time": 0, "position": [0, 0, 0], "rotation": [0, 0, 0, 1] }"""));
    MchAnimation described = plain with { Description = "First line\nSecond \"line\"" };

    // Act: Write both and read the described one back; read hand-written variants.
    string describedJson = MchAnimationSerializer.Serialize(described);
    string plainJson = MchAnimationSerializer.Serialize(plain);
    MchAnimation loaded = MchAnimationSerializer.Deserialize(describedJson);
    string Read(string descriptionMember) => MchAnimationSerializer.Deserialize(
      FileWith("""{ "time": 0, "position": [0, 0, 0], "rotation": [0, 0, 0, 1] }""").Replace("\"name\": \"Test\",", "\"name\": \"Test\", " + descriptionMember)).Description;

    // Assert: Written after the name, escaped; absent when empty; restored; normalized when read.
    Assert.Contains("\"description\": \"First line\\nSecond \\\"line\\\"\",", describedJson);
    Assert.True(describedJson.IndexOf("\"name\"", StringComparison.Ordinal) < describedJson.IndexOf("\"description\"", StringComparison.Ordinal));
    Assert.True(describedJson.IndexOf("\"description\"", StringComparison.Ordinal) < describedJson.IndexOf("\"preRollSeconds\"", StringComparison.Ordinal));
    Assert.DoesNotContain("description", plainJson);
    Assert.Equal("First line\nSecond \"line\"", loaded.Description);
    Assert.Equal(string.Empty, plain.Description);
    Assert.Equal(string.Empty, Read("\"description\": null,"));
    Assert.Equal(string.Empty, Read("\"description\": \"  \\n \","));
    Assert.Equal("a\nb\nc", Read("\"description\": \"  a\\r\\nb\\rc \\n\","));
  }

  /// <summary>A null description is stored as empty.</summary>
  [Fact]
  public void Description_Null_IsEmpty()
  {
    // Arrange: An animation from a file.
    MchAnimation animation = MchAnimationSerializer.Deserialize(FileWith("""{ "time": 0, "position": [0, 0, 0], "rotation": [0, 0, 0, 1] }"""));

    // Act: Set a null description.
    MchAnimation changed = animation with { Description = null! }; // null! on purpose: tests the null guard.

    // Assert: Empty, not null.
    Assert.Equal(string.Empty, changed.Description);
  }

  /// <summary>An error in a named waypoint names it in the message.</summary>
  [Fact]
  public void Deserialize_InvalidNamedWaypoint_MessageHasName()
  {
    // Arrange: A named waypoint without rotation.
    string json = FileWith("""{ "name": "door", "time": 0, "position": [0, 0, 0] }""");

    // Act: Read.
    var exception = Assert.Throws<ArgumentException>(() => MchAnimationSerializer.Deserialize(json));

    // Assert: Index and name in the message.
    Assert.Contains("Track 1, waypoint 1 ('door')", exception.Message);
  }

  /// <summary>A look-at waypoint with angles keeps the angles as its key rotation.</summary>
  [Fact]
  public void Deserialize_LookAtWithAngles_KeepsKeyRotation()
  {
    // Arrange: Aims at the origin from +X, but carries a key rotation of yaw 10°.
    string json = FileWith("""{ "time": 0, "position": [5, 0, 0], "lookAt": [0, 0, 0], "yawPitchRoll": [10, 0, 0] }""");

    // Act: Read.
    MchWaypoint waypoint = MchAnimationSerializer.Deserialize(json).Tracks[0].Waypoints[0];

    // Assert: Look-at point and the given key rotation.
    Assert.Equal(Vector3.Zero, waypoint.LookAtPoint);
    MchTestHelpers.AssertSameRotation(MchTestHelpers.Yaw(10f), waypoint.Rotation);
  }

  /// <summary>A file without a name takes the fallback name; without one either, it is rejected.</summary>
  [Fact]
  public void Deserialize_NoName_UsesFallbackOrFails()
  {
    // Arrange: A file without a name.
    const string json = """{ "tracks": [ { "waypoints": [ { "time": 0, "position": [0, 0, 0], "rotation": [0, 0, 0, 1] } ] } ] }""";

    // Act + Assert: Fallback used; no fallback is an error.
    Assert.Equal("my-file", MchAnimationSerializer.Deserialize(json, "my-file").Name);
    Assert.Throws<ArgumentException>(() => MchAnimationSerializer.Deserialize(json));
  }

  /// <summary>Unknown members are ignored, so files may carry notes or newer fields.</summary>
  [Fact]
  public void Deserialize_UnknownMembers_Ignored()
  {
    // Arrange: Unknown members at file and waypoint level.
    string json = FileWith("""{ "time": 0, "position": [0, 0, 0], "rotation": [0, 0, 0, 1], "note": "start" }""")
      .Replace("\"name\": \"Test\"", "\"name\": \"Test\", \"author\": \"me\"");

    // Act + Assert: Read without error.
    Assert.Equal("Test", MchAnimationSerializer.Deserialize(json).Name);
  }

  /// <summary>Invalid waypoints are rejected with a message naming the track and waypoint.</summary>
  /// <param name="waypoint">Second waypoint of the track.</param>
  /// <param name="expectedText">Text the message must contain.</param>
  [Theory]
  [InlineData("""{ "time": 1, "position": [0, 0, 0] }""", "rotation is missing")]
  [InlineData("""{ "time": 1, "position": [0, 0, 0], "yawPitchRoll": [0, 0, 0], "rotation": [0, 0, 0, 1] }""", "not both")]
  [InlineData("""{ "time": 1, "position": [0, 0], "yawPitchRoll": [0, 0, 0] }""", "position needs 3")]
  [InlineData("""{ "time": 1, "position": [0, 0, 0], "rotation": [0, 0, 1] }""", "rotation needs 4")]
  [InlineData("""{ "time": 1, "yawPitchRoll": [0, 0, 0] }""", "position is missing")]
  [InlineData("""{ "time": 1, "position": [0, 0, 0], "lookAt": [0, 0, 0] }""", "must differ")]
  [InlineData("""null""", "is null")]
  public void Deserialize_InvalidWaypoint_NamesTrackAndWaypoint(string waypoint, string expectedText)
  {
    // Arrange: A valid first waypoint and the invalid second one.
    string json = FileWith("""{ "time": 0, "position": [0, 0, 0], "rotation": [0, 0, 0, 1] }, """ + waypoint);

    // Act: Read.
    var exception = Assert.Throws<ArgumentException>(() => MchAnimationSerializer.Deserialize(json));

    // Assert: Location and reason in the message.
    Assert.Contains("Track 1, waypoint 2", exception.Message);
    Assert.Contains(expectedText, exception.Message);
  }

  /// <summary>Whole-file problems are rejected.</summary>
  /// <param name="json">File JSON.</param>
  [Theory]
  [InlineData("")]
  [InlineData("{ not json")]
  [InlineData("""{ "formatVersion": 2, "name": "X", "tracks": [] }""")]
  [InlineData("""{ "name": "X" }""")]
  [InlineData("""{ "name": "X", "tracks": [ { "waypoints": [] } ] }""")]
  [InlineData("""{ "name": "X", "tracks": [ { "target": { "kind": "EntityByName" }, "waypoints": [ { "time": 0, "position": [0,0,0], "rotation": [0,0,0,1] } ] } ] }""")]
  [InlineData("""{ "name": "X", "tracks": [ { "waypoints": [ { "time": 1, "position": [0,0,0], "rotation": [0,0,0,1] }, { "time": 0, "position": [0,0,0], "rotation": [0,0,0,1] } ] } ] }""")]
  public void Deserialize_InvalidFile_Throws(string json)
  {
    // Act + Assert: Rejected.
    Assert.Throws<ArgumentException>(() => MchAnimationSerializer.Deserialize(json));
  }
}
