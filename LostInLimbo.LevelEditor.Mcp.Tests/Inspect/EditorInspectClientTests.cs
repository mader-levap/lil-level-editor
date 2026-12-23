using System.Net;
using LostInLimbo.LevelEditor.Mcp.Inspect;
using ModelContextProtocol;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Headless tests for <see cref="EditorInspectClient"/>: address resolution, request building and how editor answers
/// and connection failures reach the MCP caller.
/// </summary>
public sealed class EditorInspectClientTests
{
  /// <summary>Base address of the fake editor.</summary>
  private static readonly Uri BaseAddress = new("http://localhost:47811/");

  /// <summary>
  /// Parameters as name, value pairs.
  /// </summary>
  /// <param name="pairs">Pairs.</param>
  /// <returns>Parameters.</returns>
  private static IEnumerable<KeyValuePair<string, string?>> Params(params (string Name, string? Value)[] pairs) =>
    pairs.Select(pair => new KeyValuePair<string, string?>(pair.Name, pair.Value));

  #region ResolveBaseAddress

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void ResolveBaseAddress_Unset_IsDefault(string? configured)
  {
    // Act + Assert: Nothing configured gives the default address.
    Assert.Equal(new Uri(EditorInspectClient.DefaultBaseAddress), EditorInspectClient.ResolveBaseAddress(configured));
  }

  [Fact]
  public void ResolveBaseAddress_Override_GetsTrailingSlash()
  {
    // Act: Override without a trailing slash.
    Uri address = EditorInspectClient.ResolveBaseAddress(" http://127.0.0.1:5000 ");

    // Assert: Trimmed, slash added (relative routes then resolve under it).
    Assert.Equal("http://127.0.0.1:5000/", address.ToString());
  }

  [Theory]
  [InlineData("localhost:47811")]
  [InlineData("ftp://localhost/")]
  [InlineData("/relative/")]
  public void ResolveBaseAddress_NotAbsoluteHttp_Throws(string configured)
  {
    // Act + Assert: The error names the environment variable.
    var exception = Assert.Throws<ArgumentException>(() => EditorInspectClient.ResolveBaseAddress(configured));
    Assert.Contains(EditorInspectClient.BaseAddressVariable, exception.Message);
  }

  #endregion

  #region BuildRequestUri

  [Fact]
  public void BuildRequestUri_WithoutParameters_IsRoute()
  {
    // Act + Assert: No question mark.
    Assert.Equal("status", EditorInspectClient.BuildRequestUri("status", Params()));
  }

  [Fact]
  public void BuildRequestUri_DropsOnlyMissingValuesAndEscapes()
  {
    // Act: A null, an empty and two real values, one needing escapes.
    string uri = EditorInspectClient.BuildRequestUri("export",
      Params(("a", null), ("b", ""), ("path", @"C:\x y\w.lilworld"), ("box", "1,2,3")));

    // Assert: Escaped, in order. The empty one is sent, so that the editor can refuse it.
    Assert.Equal("export?b=&path=C%3A%5Cx%20y%5Cw.lilworld&box=1%2C2%2C3", uri);
  }

  #endregion

  #region GetAsync

  [Fact]
  public async Task GetAsync_Success_ReturnsBody()
  {
    // Arrange: Editor answers 200.
    var handler = new FakeHttpHandler { Body = "{\"result\":\"None\"}" };
    using var client = new EditorInspectClient(BaseAddress, handler);

    // Act: Ask with one parameter.
    string body = await client.GetAsync("issues", Params(("limit", "3")), CancellationToken.None);

    // Assert: Body passed through; the request went under the base address.
    Assert.Equal("{\"result\":\"None\"}", body);
    Assert.Equal(new Uri("http://localhost:47811/issues?limit=3"), handler.Requests.Single());
  }

  [Fact]
  public async Task GetAsync_ErrorStatus_ThrowsWithEditorMessage()
  {
    // Arrange: Editor answers 409 with its error JSON.
    var handler = new FakeHttpHandler { StatusCode = HttpStatusCode.Conflict, Body = "{\"error\":\"No generated world.\"}" };
    using var client = new EditorInspectClient(BaseAddress, handler);

    // Act: Ask.
    var exception = await Assert.ThrowsAsync<McpException>(() => client.GetAsync("summary", Params(), CancellationToken.None));

    // Assert: The MCP error carries the status, the request and the editor's message.
    Assert.Contains("409", exception.Message);
    Assert.Contains("summary", exception.Message);
    Assert.Contains("No generated world.", exception.Message);
  }

  [Fact]
  public async Task PostAsync_ErrorStatus_ThrowsWithEditorMessage()
  {
    // Arrange: Editor refuses.
    var handler = new FakeHttpHandler { StatusCode = HttpStatusCode.Forbidden, Body = "{\"error\":\"Refused.\"}" };
    using var client = new EditorInspectClient(BaseAddress, handler);

    // Act: Send.
    var exception = await Assert.ThrowsAsync<McpException>(() => client.PostAsync("export", Params(("path", "x")), CancellationToken.None));

    // Assert: Same error as for a GET, for the same address.
    Assert.Contains("403", exception.Message);
    Assert.Contains("export?path=x", exception.Message);
    Assert.Contains("Refused.", exception.Message);
  }

  [Fact]
  public async Task GetAsync_EditorNotRunning_ThrowsWithHint()
  {
    // Arrange: Connection refused.
    var handler = new FakeHttpHandler { RefuseConnection = true };
    using var client = new EditorInspectClient(BaseAddress, handler);

    // Act: Ask.
    var exception = await Assert.ThrowsAsync<McpException>(() => client.GetAsync("status", Params(), CancellationToken.None));

    // Assert: Says the editor is not reachable, where, and how to start it.
    Assert.Contains("not reachable", exception.Message);
    Assert.Contains(BaseAddress.ToString(), exception.Message);
    Assert.Contains("Debug build", exception.Message);
    Assert.IsType<HttpRequestException>(exception.InnerException);
  }

  [Fact]
  public async Task PostAsync_NoAnswerInTime_IsNotReportedAsUnreachable()
  {
    // Arrange: The editor runs, but is slow; HttpClient then cancels by itself.
    using var client = new EditorInspectClient(BaseAddress, new FakeHttpHandler { TimeOut = true });

    // Act
    var exception = await Assert.ThrowsAsync<McpException>(() => client.PostAsync("export", Params(), CancellationToken.None));

    // Assert: No advice to start it; the command may still be carried out.
    Assert.DoesNotContain("not reachable", exception.Message);
    Assert.Contains("did not answer", exception.Message);
    Assert.Contains("status", exception.Message);
  }

  [Fact]
  public async Task GetAsync_CallerCancels_IsNotReportedAsUnreachable()
  {
    // Arrange: Already cancelled token.
    using var client = new EditorInspectClient(BaseAddress, new FakeHttpHandler());
    using var cancellation = new CancellationTokenSource();
    await cancellation.CancelAsync();

    // Act + Assert: Plain cancellation, not the "editor not reachable" error.
    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetAsync("status", Params(), cancellation.Token));
  }

  #endregion
}
