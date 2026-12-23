using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Services.Options.Data;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectOptions"/> with the real options service and a fake window.
/// </summary>
public sealed class InspectOptionsTests
{
  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Handler under test.</summary>
  private readonly InspectActions _actions;

  /// <summary>Number of times options were applied.</summary>
  private int _applied;

  /// <summary>
  /// Creates the handler.
  /// </summary>
  public InspectOptionsTests()
  {
    _actions = new InspectActions(new InspectOptions(_editor.Gate, _editor.Host));
    _editor.Options.Changed += (_, _) => _applied++;
  }

  /// <summary>Options in effect.</summary>
  private DatOptions Current => _editor.Options.Current;

  /// <summary>
  /// Applies graphics options, as a start for a test.
  /// </summary>
  /// <param name="graphics">Graphics options.</param>
  private void Given(DatGraphicsOptions graphics)
  {
    _editor.Options.Apply(new DatOptions { Graphics = graphics });
    _applied = 0;
  }

  /// <summary>
  /// The options are told together with their possible values; reading applies nothing.
  /// </summary>
  [Fact]
  public async Task Options_DescribesValuesAndChoices()
  {
    // Act
    InspectResponse answer = await _editor.Send(_actions, "options");

    // Assert: The size in effect is offered besides those that fit the monitor, as in the panel.
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    Assert.Equal("""{"mouseSensitivityX":1,"mouseSensitivityY":1,"windowMode":"Windowed","resolution":"1920x1080","fpsCap":60""" +
                 ""","limitOnDefocus":true,"vSync":true,"uiScale":0,"choices":{"mouseSensitivity":{"min":0.25,"max":3,"step":0.05}""" +
                 ""","windowMode":["Windowed","Borderless"],"resolution":["1280x720","1600x900","1920x1080"]""" +
                 ""","fpsCap":[0,30,60,75,90,120,144,165,240],"uiScale":[0,100,125,150,175]}""" +
                 ""","monitorResolution":"1920x1080","displayScale":1.5}""", answer.Json);
    Assert.Equal(0, _applied);
  }

  /// <summary>Each parameter with the options after the change.</summary>
  public static TheoryData<string, string, DatOptions> SingleChanges => new()
  {
    { "mouseSensitivityX", "0.3", new DatOptions { Controls = new DatControlsOptions { MouseSensitivityX = 0.3f } } },
    { "mouseSensitivityY", "3", new DatOptions { Controls = new DatControlsOptions { MouseSensitivityY = 3 } } },
    { "windowMode", "borderless", new DatOptions { Graphics = new DatGraphicsOptions { WindowMode = EnWindowMode.Borderless } } },
    { "resolution", "1280X720", new DatOptions { Graphics = new DatGraphicsOptions { WindowedWidth = 1280, WindowedHeight = 720 } } },
    { "fpsCap", "0", new DatOptions { Graphics = new DatGraphicsOptions { FpsCap = 0 } } },
    { "limitOnDefocus", "false", new DatOptions { Graphics = new DatGraphicsOptions { LimitOnDefocus = false } } },
    { "vSync", "false", new DatOptions { Graphics = new DatGraphicsOptions { VSync = false } } },
    { "uiScale", "150", new DatOptions { Graphics = new DatGraphicsOptions { UiScalePercent = 150 } } },
  };

  /// <summary>
  /// A change of one option leaves the others alone.
  /// </summary>
  [Theory]
  [MemberData(nameof(SingleChanges))]
  public async Task SetOptions_OneValue_ChangesOnlyThat(string name, string value, DatOptions expected)
  {
    // Act
    InspectResponse answer = await _editor.Send(_actions, "set-options", (name, value));

    // Assert: Applied once, told to the user, and the answer is the new state.
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    Assert.Equal(expected, Current);
    Assert.Equal(1, _applied);
    Assert.Equal([$"{name} = {value}"], _editor.LevelGen.OptionChanges);
    Assert.Equal(answer.Json, (await _editor.Send(_actions, "options")).Json);
  }

  /// <summary>
  /// Options that aren't given keep their values, also when these are not the defaults.
  /// </summary>
  [Fact]
  public async Task SetOptions_KeepsOtherValues()
  {
    // Arrange: Nothing at its default.
    var before = new DatGraphicsOptions
    {
      WindowMode = EnWindowMode.Borderless, WindowedWidth = 1600, WindowedHeight = 900, FpsCap = 144, LimitOnDefocus = false,
      VSync = false, UiScalePercent = 125,
    };
    var controls = new DatControlsOptions { MouseSensitivityX = 0.5f, MouseSensitivityY = 2 };
    _editor.Options.Apply(new DatOptions { Controls = controls, Graphics = before });

    // Act
    await _editor.Send(_actions, "set-options", ("fpsCap", "30"));

    // Assert: Only the frame rate limit differs.
    Assert.Equal(new DatOptions { Controls = controls, Graphics = before with { FpsCap = 30 } }, Current);
  }

  /// <summary>
  /// A value the panel doesn't offer is refused, and nothing of the request is applied.
  /// </summary>
  [Theory]
  [InlineData("mouseSensitivityX", "0.2")]
  [InlineData("mouseSensitivityX", "3.05")]
  [InlineData("mouseSensitivityY", "1.02")]
  [InlineData("windowMode", "1")]
  [InlineData("windowMode", "Fullscreen")]
  [InlineData("resolution", "1280x721")]
  [InlineData("resolution", "big")]
  [InlineData("fpsCap", "61")]
  [InlineData("fpsCap", "-1")]
  [InlineData("limitOnDefocus", "maybe")]
  [InlineData("vSync", "")]
  [InlineData("uiScale", "200")]
  public async Task SetOptions_NotOffered_NothingChanged(string name, string value)
  {
    // Arrange: A good value for another option than the refused one.
    (string Name, string Value) good = name == "fpsCap" ? ("limitOnDefocus", "false") : ("fpsCap", "30");

    // Act: Both together.
    InspectResponse answer = await _editor.Send(_actions, "set-options", good, (name, value));

    // Assert: Refused as a whole, naming the parameter.
    Assert.Equal(InspectResponse.BadRequest, answer.StatusCode);
    Assert.Contains(name, JsonDocument.Parse(answer.Json).RootElement.GetProperty("error").GetString());
    Assert.Equal(DatOptions.Default, Current);
    Assert.Empty(_editor.LevelGen.OptionChanges);
  }

  /// <summary>
  /// A resolution can be set only for a framed window.
  /// </summary>
  [Fact]
  public async Task Resolution_OnlyForAWindow()
  {
    // Arrange
    Given(new DatGraphicsOptions { WindowMode = EnWindowMode.Borderless });

    // Act + Assert: As in the panel, a borderless window has no size to choose.
    Assert.Equal(InspectResponse.Conflict, (await _editor.Send(_actions, "set-options", ("resolution", "1280x720"))).StatusCode);
    Assert.Equal(1920, Current.Graphics.WindowedWidth);

    // Act + Assert: Both at once work.
    InspectResponse answer = await _editor.Send(_actions, "set-options", ("resolution", "1280x720"), ("windowMode", "Windowed"));
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    Assert.Equal(1280, Current.Graphics.WindowedWidth);
  }

  /// <summary>
  /// Setting the value an option has already is accepted and does nothing.
  /// </summary>
  [Fact]
  public async Task SetOptions_SameValue_DoesNothing()
  {
    // Act
    InspectResponse answer = await _editor.Send(_actions, "set-options", ("vSync", "true"));

    // Assert: Accepted, but no window is set up again and the user is not told of a change.
    Assert.Equal(InspectResponse.Ok, answer.StatusCode);
    Assert.Equal(0, _applied);
    Assert.Empty(_editor.LevelGen.OptionChanges);
  }

  /// <summary>
  /// A request must give at least one option.
  /// </summary>
  [Fact]
  public async Task SetOptions_NoValue_IsBadRequest()
  {
    // Act + Assert: Refused, or the caller would believe that something was changed.
    Assert.Equal(InspectResponse.BadRequest, (await _editor.Send(_actions, "set-options")).StatusCode);
  }
}
