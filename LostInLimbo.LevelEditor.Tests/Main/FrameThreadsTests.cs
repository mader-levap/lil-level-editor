using System;
using LostInLimbo.LevelEditor.Main;

namespace LostInLimbo.LevelEditor.Tests.Main;

/// <summary>
/// Tests of <see cref="FrameThreads"/>: how many threads share the work on a frame.
/// </summary>
public sealed class FrameThreadsTests
{
  /// <summary>Half of the processors stay free, and there are never more threads than were measured to be useful.</summary>
  /// <param name="processors">Logical processors.</param>
  /// <param name="expected">Threads.</param>
  [Theory]
  [InlineData(1, 1)]
  [InlineData(2, 1)]
  [InlineData(3, 1)]
  [InlineData(8, 4)]
  [InlineData(12, 6)]
  [InlineData(16, 8)]
  [InlineData(64, 8)]
  public void SharedCount_LeavesHalfOfTheProcessorsFree(int processors, int expected)
  {
    // Act
    int count = FrameThreads.SharedCount(processors);

    // Assert: The count fits the computer.
    Assert.Equal(expected, count);
  }

  /// <summary>A computer without processors is a mistake of the caller.</summary>
  [Fact]
  public void SharedCount_NoProcessors_Throws()
  {
    // Act + Assert
    Assert.Throws<ArgumentOutOfRangeException>(() => FrameThreads.SharedCount(0));
  }
}
