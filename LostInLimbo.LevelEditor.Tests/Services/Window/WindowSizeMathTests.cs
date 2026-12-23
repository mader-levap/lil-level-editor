using LostInLimbo.LevelEditor.Services.Options.Data;
using LostInLimbo.LevelEditor.Services.Window;

namespace LostInLimbo.LevelEditor.Tests.Services.Window;

/// <summary>
/// Headless tests for <see cref="WindowSizeMath"/> (offered sizes, fitting, monitor lookup).
/// </summary>
public sealed class WindowSizeMathTests
{
  /// <summary>A 4K monitor's desktop.</summary>
  private static readonly WindowSize Desktop4K = new(3840, 2160);

  /// <summary>Usable client area of a 1080p monitor with a 40 px taskbar and a 16×39 frame.</summary>
  private static readonly WindowSize Usable1080 = new(1904, 1001);

  /// <summary>Two monitors as on the test machine: 4K on the left, 1440p on the right.</summary>
  private static readonly ScreenRect[] TwoScreens = [new(0, 0, 3840, 2160), new(3840, 0, 2560, 1440)];

  /// <summary>Duplicates (one per pixel format) are removed and sizes are sorted by pixel count, then width.</summary>
  [Fact]
  public void BuildSizeChoices_DuplicatesAndOrder_DistinctAndSorted()
  {
    // Arrange: Unsorted sizes with duplicates.
    WindowSize[] modes = [new(1920, 1080), new(1280, 720), new(1920, 1080), new(1280, 1024), new(1280, 720)];

    // Act: Build.
    IReadOnlyList<WindowSize> choices = WindowSizeMath.BuildSizeChoices(modes, Desktop4K);

    // Assert: Distinct, smallest first.
    Assert.Equal([new(1280, 720), new(1280, 1024), new(1920, 1080)], choices);
  }

  /// <summary>Sizes bigger than the usable client area and sizes below the minimum are left out.</summary>
  [Fact]
  public void BuildSizeChoices_BiggerAndTiny_Excluded()
  {
    // Arrange: Tiny, fitting, native, too tall and too wide sizes; usable area of a 1080p monitor.
    WindowSize[] modes = [new(320, 240), new(1280, 720), new(1920, 1080), new(1440, 1200), new(2560, 1000)];

    // Act: Build.
    IReadOnlyList<WindowSize> choices = WindowSizeMath.BuildSizeChoices(modes, Usable1080);

    // Assert: Only 1280×720 left.
    Assert.Equal([new WindowSize(1280, 720)], choices);
  }

  /// <summary>A size exactly as big as the usable client area fits.</summary>
  [Fact]
  public void BuildSizeChoices_ExactFit_Included()
  {
    // Arrange: A mode exactly the usable size.
    WindowSize[] modes = [new(1280, 720), new(1600, 900)];

    // Act
    IReadOnlyList<WindowSize> choices = WindowSizeMath.BuildSizeChoices(modes, new WindowSize(1600, 900));

    // Assert: Both kept.
    Assert.Equal(modes, choices);
  }

  /// <summary>
  /// On a 1920×1080 monitor with a 40 px taskbar and a window frame of 16×39, 1680×1050 no longer fits (its frame
  /// would reach under the taskbar), while 1600×900 still does.
  /// </summary>
  [Fact]
  public void BuildSizeChoices_TaskbarAndFrame_DropTallSizes()
  {
    // Arrange
    WindowSize usable = WindowSizeMath.UsableClientSize(new WindowSize(1920, 1040), new WindowSize(16, 39));
    WindowSize[] modes = [new(1280, 720), new(1600, 900), new(1680, 1050)];

    // Act
    IReadOnlyList<WindowSize> choices = WindowSizeMath.BuildSizeChoices(modes, usable);

    // Assert: The tallest size is left out.
    Assert.Equal([new(1280, 720), new(1600, 900)], choices);
  }

  /// <summary>The usable client size is the work area minus the frame.</summary>
  /// <param name="workWidth">Work area width.</param>
  /// <param name="workHeight">Work area height (with or without taskbar).</param>
  /// <param name="expectedWidth">Expected usable width.</param>
  /// <param name="expectedHeight">Expected usable height.</param>
  [Theory]
  [InlineData(1920, 1040, 1904, 1001)]
  [InlineData(1920, 1080, 1904, 1041)]
  public void UsableClientSize_WorkAreaMinusFrame(int workWidth, int workHeight, int expectedWidth, int expectedHeight)
  {
    // Act
    WindowSize usable = WindowSizeMath.UsableClientSize(new WindowSize(workWidth, workHeight), new WindowSize(16, 39));

    // Assert: The frame's 16×39 is taken off.
    Assert.Equal(new WindowSize(expectedWidth, expectedHeight), usable);
  }

  /// <summary>A work area smaller than the minimum window plus frame still gives the minimum window size.</summary>
  [Fact]
  public void UsableClientSize_TinyWorkArea_NotBelowMinimum()
  {
    // Act
    WindowSize usable = WindowSizeMath.UsableClientSize(new WindowSize(800, 600), new WindowSize(16, 39));

    // Assert: Minimum window size.
    Assert.Equal(new WindowSize(DatGraphicsOptions.MinWindowWidth, DatGraphicsOptions.MinWindowHeight), usable);
  }

  /// <summary>Negative frame sizes (bad native data) are treated as no frame.</summary>
  [Fact]
  public void UsableClientSize_NegativeFrame_IgnoredAsZero()
  {
    // Act
    WindowSize usable = WindowSizeMath.UsableClientSize(new WindowSize(1920, 1040), new WindowSize(-5, -5));

    // Assert: The whole work area.
    Assert.Equal(new WindowSize(1920, 1040), usable);
  }

  /// <summary>Old small sizes are dropped; 1024×768 and 1280×720 are the smallest kept.</summary>
  [Fact]
  public void BuildSizeChoices_SmallSizes_DroppedBelow1024x720()
  {
    // Arrange: Small display modes, and the two smallest that are big enough.
    WindowSize[] modes = [new(640, 480), new(720, 480), new(720, 576), new(800, 600), new(1176, 664), new(1024, 768), new(1280, 720)];

    // Act: Build.
    IReadOnlyList<WindowSize> choices = WindowSizeMath.BuildSizeChoices(modes, Desktop4K);

    // Assert: Only 1024×768 and 1280×720 left.
    Assert.Equal([new(1024, 768), new(1280, 720)], choices);
  }

  /// <summary>The minimum window size itself is offered.</summary>
  [Fact]
  public void BuildSizeChoices_MinimumSize_Included()
  {
    // Arrange: Exactly the minimum size.
    WindowSize[] modes = [new(DatGraphicsOptions.MinWindowWidth, DatGraphicsOptions.MinWindowHeight)];

    // Act: Build.
    IReadOnlyList<WindowSize> choices = WindowSizeMath.BuildSizeChoices(modes, Desktop4K);

    // Assert: Included.
    Assert.Single(choices);
  }

  /// <summary>A size already offered leaves the list as it is.</summary>
  [Fact]
  public void IncludeSize_AlreadyListed_SameList()
  {
    // Arrange: List holding the size.
    IReadOnlyList<WindowSize> choices = [new(1280, 720), new(1920, 1080)];

    // Act: Include it.
    IReadOnlyList<WindowSize> result = WindowSizeMath.IncludeSize(choices, new WindowSize(1920, 1080));

    // Assert: Same instance.
    Assert.Same(choices, result);
  }

  /// <summary>A size not offered is inserted in order.</summary>
  [Fact]
  public void IncludeSize_NotListed_InsertedInOrder()
  {
    // Arrange: List without 1600×900.
    IReadOnlyList<WindowSize> choices = [new(1280, 720), new(1920, 1080)];

    // Act: Include it.
    IReadOnlyList<WindowSize> result = WindowSizeMath.IncludeSize(choices, new WindowSize(1600, 900));

    // Assert: In the middle.
    Assert.Equal([new(1280, 720), new(1600, 900), new(1920, 1080)], result);
  }

  /// <summary>A size that fits the usable area is kept.</summary>
  [Fact]
  public void FitToDesktop_Fits_Unchanged()
  {
    // Arrange: 1600×900 on 4K.
    var requested = new WindowSize(1600, 900);

    // Act: Fit.
    WindowSize result = WindowSizeMath.FitToDesktop(requested, Desktop4K, [new(1280, 720)]);

    // Assert: Unchanged.
    Assert.Equal(requested, result);
  }

  /// <summary>A size saved on a bigger monitor becomes the largest offered size.</summary>
  [Fact]
  public void FitToDesktop_TooBig_LargestChoice()
  {
    // Arrange: 2560×1440 on a 1080p monitor.
    IReadOnlyList<WindowSize> choices = [new(1280, 720), new(1600, 900)];

    // Act: Fit.
    WindowSize result = WindowSizeMath.FitToDesktop(new WindowSize(2560, 1440), Usable1080, choices);

    // Assert: 1600×900.
    Assert.Equal(new WindowSize(1600, 900), result);
  }

  /// <summary>A size exactly as big as the usable area fits; one pixel taller does not.</summary>
  [Fact]
  public void FitToDesktop_ExactFit_Kept()
  {
    // Arrange
    IReadOnlyList<WindowSize> choices = [new(1280, 720)];

    // Act
    WindowSize exact = WindowSizeMath.FitToDesktop(Usable1080, Usable1080, choices);
    WindowSize taller = WindowSizeMath.FitToDesktop(Usable1080 with { Height = Usable1080.Height + 1 }, Usable1080, choices);

    // Assert: The exact size is kept; the taller one becomes the largest offered size.
    Assert.Equal(Usable1080, exact);
    Assert.Equal(new WindowSize(1280, 720), taller);
  }

  /// <summary>Without offered sizes, a size that does not fit becomes the minimum size.</summary>
  [Fact]
  public void FitToDesktop_TooBigNoChoices_MinimumSize()
  {
    // Act: Fit with no choices.
    WindowSize result = WindowSizeMath.FitToDesktop(new WindowSize(2560, 1440), Usable1080, []);

    // Assert: Minimum size.
    Assert.Equal(new WindowSize(DatGraphicsOptions.MinWindowWidth, DatGraphicsOptions.MinWindowHeight), result);
  }

  /// <summary>
  /// A size that fits the monitor but not its work area minus the frame becomes the largest offered size, and fitting that
  /// size again keeps it (the window once jumped between the two sizes).
  /// </summary>
  /// <param name="monitorWidth">Monitor and requested width.</param>
  /// <param name="monitorHeight">Monitor and requested height.</param>
  /// <param name="workHeight">Work area height.</param>
  /// <param name="expectedWidth">Expected width.</param>
  /// <param name="expectedHeight">Expected height.</param>
  [Theory]
  [InlineData(3840, 2160, 2160, 2560, 1600)] // a 4K monitor without a taskbar
  [InlineData(1920, 1080, 1040, 1600, 900)] // the default size on a 1080p monitor
  public void FitToMonitor_SizeOfMonitor_FittedAndStable(
    int monitorWidth, int monitorHeight, int workHeight, int expectedWidth, int expectedHeight)
  {
    // Arrange: The monitor's own size is requested.
    var monitor = new WindowSize(monitorWidth, monitorHeight);
    WindowSize workArea = monitor with { Height = workHeight };
    var frame = new WindowSize(22, 56);
    WindowSize[] modes = [new(1280, 720), new(1600, 900), new(1920, 1080), new(2560, 1600), new(3840, 2160)];

    // Act: Fit, then fit the result again.
    WindowSize fitted = WindowSizeMath.FitToMonitor(monitor, workArea, frame, () => modes);
    WindowSize again = WindowSizeMath.FitToMonitor(fitted, workArea, frame, () => modes);

    // Assert: The largest size that fits, both times.
    Assert.Equal(new WindowSize(expectedWidth, expectedHeight), fitted);
    Assert.Equal(fitted, again);
  }

  /// <summary>A size that fits is kept without reading the display modes, which is slow.</summary>
  [Fact]
  public void FitToMonitor_Fits_ModesNotRead()
  {
    // Arrange
    var requested = new WindowSize(1600, 900);
    bool wasRead = false;

    // Act
    WindowSize fitted = WindowSizeMath.FitToMonitor(requested, new WindowSize(1920, 1040), new WindowSize(16, 39), () =>
    {
      wasRead = true;
      return [];
    });

    // Assert: The requested size, and no modes read.
    Assert.Equal(requested, fitted);
    Assert.False(wasRead);
  }

  /// <summary>A framed window whose old position is still on a monitor returns exactly there.</summary>
  [Fact]
  public void PlaceFramedWindow_StillOnScreen_OldPosition()
  {
    // Arrange: On the second monitor.
    var remembered = new ScreenRect(4000, 100, 1280, 720);

    // Act: The work area is that of the first monitor.
    (int x, int y) = WindowSizeMath.PlaceFramedWindow(remembered, TwoScreens, new ScreenRect(0, 0, 3840, 2100), new WindowSize(22, 56));

    // Assert: Same position.
    Assert.Equal((4000, 100), (x, y));
  }

  /// <summary>
  /// A framed window whose old position is on no monitor now is centered in the work area, title bar included.
  /// </summary>
  [Fact]
  public void PlaceFramedWindow_OffScreen_Centred()
  {
    // Arrange: Only a 1080p monitor is left, with a taskbar of 40 px on top.
    var remembered = new ScreenRect(5000, 1200, 1280, 720);
    ScreenRect[] screens = [new(0, 0, 1920, 1080)];

    // Act
    (int x, int y) = WindowSizeMath.PlaceFramedWindow(remembered, screens, new ScreenRect(0, 40, 1920, 1040), new WindowSize(16, 40));

    // Assert: 320 px left and right; 140 px above the title bar and below the window.
    Assert.Equal((320, 40 + 140 + 40), (x, y));
  }

  /// <summary>A window bigger than the work area starts at its corner, so the title bar can be reached.</summary>
  [Fact]
  public void PlaceFramedWindow_OffScreenTooBig_TitleBarVisible()
  {
    // Arrange
    var remembered = new ScreenRect(5000, 1200, 1280, 720);
    ScreenRect[] screens = [new(0, 0, 1024, 600)];

    // Act
    (int x, int y) = WindowSizeMath.PlaceFramedWindow(remembered, screens, new ScreenRect(0, 0, 1024, 600), new WindowSize(16, 40));

    // Assert: Client area directly below the title bar.
    Assert.Equal((0, 40), (x, y));
  }

  /// <summary>Points find their monitor; points below the second monitor and left of the first find none.</summary>
  [Theory]
  [InlineData(100, 100, 0)]
  [InlineData(3839, 2159, 0)]
  [InlineData(3840, 0, 1)]
  [InlineData(5000, 1000, 1)]
  [InlineData(5000, 1500, -1)]
  [InlineData(-10, 100, -1)]
  public void FindScreenIndex_Points_ExpectedMonitor(int pointX, int pointY, int expected)
  {
    // Act: Look up.
    int index = WindowSizeMath.FindScreenIndex(TwoScreens, pointX, pointY);

    // Assert: Expected monitor.
    Assert.Equal(expected, index);
  }

  /// <summary>A window mostly on the second monitor (center there) counts as on the second monitor.</summary>
  [Fact]
  public void FindWindowScreenIndex_CentreOnSecond_Second()
  {
    // Arrange: 1920×1080 window starting at x 3000 (center x 3960).
    var size = new WindowSize(1920, 1080);

    // Act: Look up.
    int index = WindowSizeMath.FindWindowScreenIndex(TwoScreens, 3000, 100, size);

    // Assert: Second monitor.
    Assert.Equal(1, index);
  }

  /// <summary>A window saved on an unplugged monitor is on no monitor.</summary>
  [Fact]
  public void FindWindowScreenIndex_OffScreen_None()
  {
    // Arrange: Position far left of every monitor.
    var size = new WindowSize(1280, 720);

    // Act: Look up.
    int index = WindowSizeMath.FindWindowScreenIndex(TwoScreens, -3000, 100, size);

    // Assert: None.
    Assert.Equal(-1, index);
  }
}
