using System.Buffers.Binary;
using System.Text.Json;
using LostInLimbo.LevelEditor.AssetGen.Blender;
using LostInLimbo.LevelEditor.AssetGen.Commands;
using LostInLimbo.LevelEditor.AssetGen.Repo;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Commands;

/// <summary>
/// Tests of <see cref="LightCommand"/> and of the check of its pictures, with a made-up Blender.
/// </summary>
public sealed class LightCommandTests : IDisposable
{
  /// <summary>The lamp's model.</summary>
  private static readonly AssetLocation Lamp = new(TestCatalogs.Theme, EnAssetGroup.Models, TestCatalogs.LampModel);

  /// <summary>Repository with the lamp, exported.</summary>
  private readonly TestRepo _repo = new(TestCatalogs.LampData());

  /// <summary>What Blender does.</summary>
  private readonly PictureBlender _blender = new();

  /// <summary>Output of the last command.</summary>
  private string _output = "";

  /// <summary>
  /// Exports the lamp.
  /// </summary>
  public LightCommandTests()
  {
    // Its second look has a shared material, which has to be there.
    TestRepo.Write(_repo.Paths.SharedMaterial(new AssetLocation(TestCatalogs.Theme, EnAssetGroup.Materials, "cloth/flowers")).Color.File, [0]);
    Export(1f);
    Assert.Equal(AssetGenApp.Success, Run("material", "cloth/flowers"));
    Assert.Equal(AssetGenApp.Success, Run("assets"));
  }

  /// <summary>Writes an exported lamp.</summary>
  /// <param name="height">Height, up to that of its box.</param>
  private void Export(float height) =>
    TestRepo.Write(_repo.Paths.GlbFile(Lamp), TestGlb.Box(new(-0.25f, -0.25f, 0f), new(0.25f, 0.25f, height), "shade", "wire", "bulb", "holder").ToBytes());

  /// <summary>
  /// Runs a command.
  /// </summary>
  /// <param name="words">Command.</param>
  /// <returns>Exit code.</returns>
  private int Run(params string[] words)
  {
    using var output = new StringWriter();
    int code = new AssetGenApp(_blender, output, _repo.Paths.Assets, () => false).Run(words);
    _output = output.ToString();
    return code;
  }

  /// <summary>
  /// The command makes a picture for each look with its Stride asset, but not again without a change. A change of the model or of an image
  /// is noticed by the check, and the command then makes them again.
  /// </summary>
  /// <param name="which">Argument that means the lamp.</param>
  [Theory]
  [InlineData(TestCatalogs.LampModel)]
  [InlineData("--all")]
  public void Light_MakesWhatIsMissingOrOld(string which)
  {
    // Arrange
    ImagePlace first = _repo.Paths.LightPicture(Lamp, 0), second = _repo.Paths.LightPicture(Lamp, 1);
    Assert.Equal(AssetGenApp.Failure, Run("check"));
    Assert.Contains($"The command \"light {TestCatalogs.LampModel}\" makes it", _output);

    // Act + Assert: Both are made.
    Assert.Equal(AssetGenApp.Success, Run("light", which));
    Assert.Equal(2, _blender.Jobs.Count);
    Assert.All(new[] { first, second }, picture => Assert.True(File.Exists(picture.File) && File.Exists(picture.TextureFile), picture.File));
    Assert.EndsWith("lamp_light_1.png", second.File);
    Assert.Equal(AssetGenApp.Success, Run("check"));

    // Act + Assert: The same again.
    IReadOnlyDictionary<string, string> made = _repo.Snapshot();
    Assert.Equal(AssetGenApp.Success, Run("light", which));
    Assert.Equal(2, _blender.Jobs.Count);
    Assert.Equal(made, _repo.Snapshot());

    // Act + Assert: Another image only matters for the look that has it.
    TestRepo.Write(_repo.Paths.SharedMaterial(new AssetLocation(TestCatalogs.Theme, EnAssetGroup.Materials, "cloth/flowers")).Color.File, [1]);
    Assert.Equal(AssetGenApp.Failure, Run("check"));
    Assert.Contains("have changed since", _output);
    Assert.Equal(AssetGenApp.Success, Run("light", which));
    Assert.Equal(3, _blender.Jobs.Count);

    // Act + Assert: Another model matters for both.
    Export(0.99f);
    Assert.Equal(AssetGenApp.Success, Run("light", which));
    Assert.Equal(5, _blender.Jobs.Count);
    Assert.Equal(AssetGenApp.Success, Run("check"));
  }

  /// <summary>
  /// The script gets the light, and color, image, share and blur of each part. The color of a shared material tints its image.
  /// </summary>
  [Fact]
  public void Light_TellsTheScriptAllItNeeds()
  {
    // Act
    Assert.Equal(AssetGenApp.Success, Run("light", TestCatalogs.LampModel));

    // Assert
    JsonElement job = _blender.Jobs[1];
    Assert.Equal((LightPictureJob.Width, LightPictureJob.Height), (job.GetProperty("width").GetInt32(), job.GetProperty("height").GetInt32()));
    Assert.Equal([0f, 0f, 0.5f], job.GetProperty("light").EnumerateArray().Select(number => number.GetSingle()));
    JsonElement[] slots = [.. job.GetProperty("slots").EnumerateArray()];
    Assert.Equal(["shade", "holder"], slots.Select(slot => slot.GetProperty("name").GetString()));
    Assert.Equal((0.25f, 2f), (slots[0].GetProperty("through").GetSingle(), slots[0].GetProperty("blur").GetSingle()));
    Assert.Equal("#E39A55", slots[0].GetProperty("color").GetString());
    Assert.EndsWith("flowers_color.png", slots[0].GetProperty("image").GetString());
    Assert.Equal(JsonValueKind.Null, slots[1].GetProperty("image").ValueKind);
  }

  /// <summary>
  /// The export makes the pictures along with the model.
  /// </summary>
  [Fact]
  public void Export_MakesPictures()
  {
    // Arrange
    byte[] model = File.ReadAllBytes(_repo.Paths.GlbFile(Lamp));
    TestRepo.Write(_repo.Paths.BlendFile(Lamp), [0]);
    _blender.Model = model;

    // Act + Assert
    Assert.Equal(AssetGenApp.Success, Run("export", TestCatalogs.LampModel));
    Assert.Equal(2, _blender.Jobs.Count);
    Assert.Equal(AssetGenApp.Success, Run("check"));
  }

  /// <summary>
  /// A picture that no look needs is reported, and so are wrong settings of the texture.
  /// </summary>
  [Fact]
  public void Check_FindsUnneededPicturesAndWrongTextures()
  {
    // Arrange
    Assert.Equal(AssetGenApp.Success, Run("light", TestCatalogs.LampModel));
    ImagePlace picture = _repo.Paths.LightPicture(Lamp, 0);

    // Act + Assert
    File.Copy(picture.File, _repo.Paths.LightPicture(Lamp, 2).File);
    Assert.Equal(AssetGenApp.Success, Run("check"));
    Assert.Contains("No look of the lamp needs", _output);

    // Act + Assert
    TestRepo.Replace(picture.TextureFile, "IsCompressed: false", "IsCompressed: true");
    Assert.Equal(AssetGenApp.Failure, Run("check"));
    Assert.Contains("not compressed", _output);
  }

  /// <summary>
  /// Something that isn't a lamp with a shade is refused, and so is a wrong call.
  /// </summary>
  [Fact]
  public void Light_WithoutShade_IsRefused()
  {
    // Arrange
    _repo.SetCatalog(TestCatalogs.Data(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))));

    // Act + Assert
    Assert.Equal(AssetGenApp.Failure, Run("light", TestCatalogs.ChairModel));
    Assert.Contains("needs no picture", _output);
    Assert.Equal(AssetGenApp.WrongUsage, Run("light"));
    Assert.Equal(AssetGenApp.WrongUsage, Run("light", TestCatalogs.ChairModel, "--all"));
    Assert.Empty(_blender.Jobs);
  }

  /// <inheritdoc/>
  public void Dispose() => _repo.Dispose();

  /// <summary>
  /// Blender that writes a picture with nothing but its size and the stamp, or a model.
  /// </summary>
  private sealed class PictureBlender : IBlender
  {
    /// <summary>Jobs of the pictures so far.</summary>
    public List<JsonElement> Jobs { get; } = [];

    /// <summary>What an export writes.</summary>
    public byte[]? Model { get; set; }

    /// <inheritdoc/>
    public IReadOnlyList<string> Run(string? blendFile, string script, params IReadOnlyList<string> arguments)
    {
      if (blendFile != null)
      {
        File.WriteAllBytes(arguments[0], Model!);
        return [];
      }
      Assert.EndsWith("light.py", script);
      JsonElement job = JsonDocument.Parse(File.ReadAllText(arguments[1])).RootElement;
      Jobs.Add(job);
      // The first block of a PNG has 13 bytes and a checksum of 4; the helper stops after width and height.
      byte[] text = [.. "lil-light\0"u8, .. System.Text.Encoding.ASCII.GetBytes(job.GetProperty("stamp").GetString()!)];
      var length = new byte[4];
      BinaryPrimitives.WriteInt32BigEndian(length, text.Length);
      File.WriteAllBytes(arguments[2],
        [.. TestRepo.Png(job.GetProperty("width").GetInt32(), job.GetProperty("height").GetInt32()), 8, 2, 0, 0, 0, 0, 0, 0, 0, .. length, .. "tEXt"u8, .. text, 0, 0, 0, 0]);
      return [];
    }
  }
}
