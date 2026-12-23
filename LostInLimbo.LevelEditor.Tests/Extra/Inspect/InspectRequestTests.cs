using LostInLimbo.LevelEditor.Extra.Inspect;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectRequest"/>: route normalization and parameter parsing.
/// </summary>
public sealed class InspectRequestTests
{
  /// <summary>
  /// Creates a request with one parameter.
  /// </summary>
  /// <param name="name">Parameter name.</param>
  /// <param name="value">Parameter value.</param>
  /// <returns>Request.</returns>
  private static InspectRequest With(string name, string value) => InspectRequest.Create("x", [new(name, value)]);

  [Theory]
  [InlineData("/Graph/Node/", "graph/node")]
  [InlineData("status", "status")]
  [InlineData("/", "")]
  [InlineData(null, "")]
  public void Create_NormalizesRoute(string? path, string expected)
  {
    // Act + Assert: Slashes trimmed, lower case.
    Assert.Equal(expected, InspectRequest.Create(path).Route);
  }

  [Fact]
  public void Parameters_IgnoreNameCase()
  {
    // Act + Assert: "Limit" is found as "limit".
    Assert.Equal(5, With("Limit", "5").Int("limit", 0));
  }

  [Fact]
  public void Int_ParsesFallsBackAndRejects()
  {
    // Act + Assert: Parsed, fallback for missing or blank, error for text.
    Assert.Equal(-3, With("n", " -3 ").Int("n", 0));
    Assert.Equal(7, With("other", "1").Int("n", 7));
    Assert.Equal(7, With("n", " ").Int("n", 7));
    Assert.Throws<InspectException>(() => With("n", "abc").Int("n", 0));
    Assert.Throws<InspectException>(() => With("other", "1").RequiredInt("n"));
  }

  [Fact]
  public void Float_ParsesFallsBackAndRejects()
  {
    // Act + Assert: A point in every language of Windows; no other text, and nothing that isn't finite.
    Assert.Equal(-0.35f, With("n", " -0.35 ").Float("n", 0));
    Assert.Equal(7, With("other", "1").Float("n", 7));
    Assert.All((string[])["abc", "0,35", "NaN", "Infinity", "1e99"],
               text => Assert.Throws<InspectException>(() => With("n", text).Float("n", 0)));
  }

  [Fact]
  public void Floats_ParsesAndRejects()
  {
    // Act + Assert: Exactly so many finite numbers, or nothing at all.
    float[]? values = With("p", "1.5, -2,0").Floats("p", 3);
    Assert.NotNull(values);
    Assert.Equal([1.5f, -2, 0], values);
    Assert.Null(With("other", "1").Floats("p", 3));
    Assert.All((string[])["1,2", "1,2,3,4", "1,2,x", "1,,3", "1,2,NaN", "1;2;3"],
               text => Assert.Throws<InspectException>(() => With("p", text).Floats("p", 3)));
  }

  [Fact]
  public void RequireValues_RefusesNoneAndEmptyOnes()
  {
    // Act + Assert: Neither may pass as a change that was made.
    With("n", "1").RequireValues();
    Assert.Contains("n", Assert.Throws<InspectException>(() => With("n", " ").RequireValues()).Message);
    Assert.Throws<InspectException>(() => InspectRequest.Create("x").RequireValues());
  }

  [Theory]
  [InlineData("true", true)]
  [InlineData("TRUE", true)]
  [InlineData("1", true)]
  [InlineData("false", false)]
  [InlineData("0", false)]
  public void Bool_AcceptsWordsAndDigits(string text, bool expected)
  {
    // Act + Assert: Value parsed.
    Assert.Equal(expected, With("b", text).Bool("b", !expected));
  }

  [Fact]
  public void Bool_RejectsOtherText()
  {
    // Act + Assert: "yes" is not accepted.
    Assert.Throws<InspectException>(() => With("b", "yes").Bool("b", false));
  }

  [Fact]
  public void RequiredInts_ChecksCountAndValues()
  {
    // Act + Assert: Three values parsed (spaces allowed); wrong count or text rejected.
    Assert.Equal([1, -2, 3], With("p", "1, -2 ,3").RequiredInts("p", 3));
    Assert.Throws<InspectException>(() => With("p", "1,2").RequiredInts("p", 3));
    Assert.Throws<InspectException>(() => With("p", "1,a,3").RequiredInts("p", 3));
    Assert.Throws<InspectException>(() => With("q", "1,2,3").RequiredInts("p", 3));
  }

  [Fact]
  public void RequiredGuid_ParsesOrRejects()
  {
    // Arrange: A GUID.
    Guid id = Guid.NewGuid();

    // Act + Assert: Parsed; text rejected.
    Assert.Equal(id, With("id", id.ToString()).RequiredGuid("id"));
    Assert.Throws<InspectException>(() => With("id", "nope").RequiredGuid("id"));
  }
}
