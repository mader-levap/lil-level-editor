using LostInLimbo.LevelEditor.Extra.Inspect;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectRequestGuard"/>: which requests may reach the inspector.
/// </summary>
public sealed class InspectRequestGuardTests
{
  /// <summary>Port of the endpoint in these tests.</summary>
  private const int Port = 47811;

  /// <summary>HTTP status code of a refused sender.</summary>
  private const int Forbidden = 403;

  /// <summary>HTTP status code of a wrong method.</summary>
  private const int MethodNotAllowed = 405;

  /// <summary>
  /// Checks a request; by default the way tools such as curl send it.
  /// </summary>
  /// <param name="method">HTTP method.</param>
  /// <param name="route">Route.</param>
  /// <param name="origin">Origin header.</param>
  /// <param name="fetchSite">Sec-Fetch-Site header.</param>
  /// <param name="headerValue">Value of the inspection header.</param>
  /// <returns>Status code of the refusal; null when the request is let through.</returns>
  private static int? Refusal(string method, string route, string? origin = null, string? fetchSite = null, string? headerValue = null) =>
    InspectRequestGuard.Check(method, route, Port, origin, fetchSite, headerValue)?.StatusCode;

  /// <summary>
  /// Tools without special headers may read, also a route that doesn't exist.
  /// </summary>
  [Theory]
  [InlineData("GET", "status")]
  [InlineData("get", "map/cells")]
  [InlineData("GET", "")]
  [InlineData("GET", "no-such-route")] // the inspector answers 404
  public void ReadingRoute_PlainGet_LetThrough(string method, string route)
  {
    // Act + Assert: No refusal.
    Assert.Null(Refusal(method, route));
  }

  /// <summary>
  /// A POST with the header, as the MCP server sends it, may write.
  /// </summary>
  [Fact]
  public void Export_PostWithHeader_LetThrough()
  {
    // Act + Assert: No refusal.
    Assert.Null(Refusal("POST", "export", headerValue: InspectRequestGuard.HeaderValue));
  }

  /// <summary>
  /// Without the right header, writing is forbidden: a web form cannot send one.
  /// </summary>
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("0")]
  public void Export_PostWithoutHeader_Forbidden(string? headerValue)
  {
    // Act: Post without the right header.
    InspectResponse? refusal = InspectRequestGuard.Check("POST", "export", Port, null, null, headerValue);

    // Assert: Refused, and the answer names the header.
    Assert.Equal(Forbidden, refusal?.StatusCode);
    Assert.Contains(InspectRequestGuard.HeaderName, refusal?.Json);
  }

  /// <summary>
  /// Every route takes only its own method.
  /// </summary>
  [Theory]
  [InlineData("GET", "export")]
  [InlineData("POST", "status")]
  [InlineData("POST", "no-such-route")]
  [InlineData("OPTIONS", "export")]
  [InlineData("OPTIONS", "status")]
  [InlineData("HEAD", "status")]
  public void WrongMethod_NotAllowed(string method, string route)
  {
    // Act + Assert: Refused even with the header.
    Assert.Equal(MethodNotAllowed, Refusal(method, route, headerValue: InspectRequestGuard.HeaderValue));
  }

  /// <summary>
  /// Requests of foreign web pages are refused, whatever they ask for.
  /// </summary>
  [Theory]
  [InlineData("https://evil.example", null)]
  [InlineData("null", null)] // sandboxed page or local file
  [InlineData("http://localhost:3000", null)] // another local server
  [InlineData("http://127.0.0.1:47811", null)]
  [InlineData("https://localhost:47811", null)]
  [InlineData(null, "cross-site")]
  [InlineData(null, "same-site")] // a page of another local server
  [InlineData("http://localhost:47811", "cross-site")]
  public void ForeignPage_ForbiddenEverywhere(string? origin, string? fetchSite)
  {
    // Act + Assert: Reading and writing refused, even with the right method and header.
    Assert.Equal(Forbidden, Refusal("GET", "status", origin, fetchSite));
    Assert.Equal(Forbidden, Refusal("POST", "export", origin, fetchSite, InspectRequestGuard.HeaderValue));
  }

  /// <summary>
  /// The endpoint's own answers, opened in a browser, may read more of it.
  /// </summary>
  [Theory]
  [InlineData("http://localhost:47811", null)]
  [InlineData("http://localhost:47811", "same-origin")]
  [InlineData(null, "same-origin")]
  [InlineData(null, "none")] // address typed into the browser
  public void OwnPageOrTypedAddress_LetThrough(string? origin, string? fetchSite)
  {
    // Act + Assert: No refusal.
    Assert.Null(Refusal("GET", "help", origin, fetchSite));
  }
}
