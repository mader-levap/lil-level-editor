using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="WorldInspectServer"/> over real HTTP on a free local port: above all, who may make the editor write a
/// file, take a command or quit. Needs no engine; a pool task stands in for the game thread.
/// </summary>
public sealed class WorldInspectServerTests : IAsyncLifetime
{
  /// <summary>Content of the file an export would overwrite.</summary>
  private const string OldContent = "my text";

  /// <summary>Seed of the served world, to recognize it when read back.</summary>
  private const string Seed = "mordor";

  /// <summary>Attempts to find a free port (another program may take it in between).</summary>
  private const int PortAttempts = 5;

  /// <summary>Temporary folder of this test instance.</summary>
  private readonly string _folder = Path.Combine(Path.GetTempPath(), "lil-inspect-tests-" + Guid.NewGuid().ToString("N"));

  /// <summary>Stops the stand-in for the game thread.</summary>
  private readonly CancellationTokenSource _stopping = new();

  /// <summary>Fake editor; records the commands given.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>HTTP client.</summary>
  private readonly HttpClient _http = new();

  /// <summary>Server under test.</summary>
  private WorldInspectServer _server = null!; // set in InitializeAsync

  /// <summary>Stand-in for the game thread.</summary>
  private Task _frames = Task.CompletedTask;

  /// <summary>File an export would overwrite.</summary>
  private string Target => Path.Combine(_folder, "target.lilmap");

  /// <summary>Address of an export to <see cref="Target"/>.</summary>
  private string ExportAddress => $"http://localhost:{_server.Port}/export?path={Uri.EscapeDataString(Target)}&overwrite=true";

  /// <summary>Address of a start with a seed.</summary>
  private string StartAddress => $"http://localhost:{_server.Port}/generation/start?seed=a%20b";

  /// <inheritdoc />
  public Task InitializeAsync()
  {
    Directory.CreateDirectory(_folder);
    File.WriteAllText(Target, OldContent);

    var levelGen = new FakeLevelGenService { CurrentWorld = new LilWorld { Meta = { Props = PropMain.Default with { TextSeed = Seed } } } };
    for (int attempt = 0; attempt < PortAttempts; attempt++)
    {
      var host = _editor.Host;
      _server = new WorldInspectServer(levelGen, () => null, host, FreePort());
      _server.Start();
      if (_server.IsListening) break;
    }
    Assert.True(_server.IsListening, "No free port found.");

    _frames = Task.Run(async () =>
    {
      while (!_stopping.IsCancellationRequested)
      {
        _server.Update();
        await Task.Delay(1);
      }
    });
    return Task.CompletedTask;
  }

  /// <inheritdoc />
  public async Task DisposeAsync()
  {
    await _stopping.CancelAsync();
    await _frames;
    _server.Dispose();
    _http.Dispose();
    _stopping.Dispose();
    Directory.Delete(_folder, recursive: true);
  }

  /// <summary>
  /// Finds a port nobody listens on.
  /// </summary>
  /// <returns>Port.</returns>
  private static int FreePort()
  {
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    return ((IPEndPoint)listener.LocalEndpoint).Port;
  }

  /// <summary>
  /// Sends a request.
  /// </summary>
  /// <param name="method">HTTP method.</param>
  /// <param name="address">Address.</param>
  /// <param name="headers">Headers as name, value pairs.</param>
  /// <returns>Answer.</returns>
  private async Task<HttpResponseMessage> Send(HttpMethod method, string address, params (string Name, string Value)[] headers)
  {
    using var request = new HttpRequestMessage(method, address);
    foreach ((string name, string value) in headers) request.Headers.TryAddWithoutValidation(name, value);
    return await _http.SendAsync(request);
  }

  /// <summary>
  /// A foreign web page cannot make the browser export with the address of an image.
  /// </summary>
  [Fact]
  public async Task Export_ImageOnForeignPage_ForbiddenAndFileKept()
  {
    // Act: What a browser sends for an image address on a foreign page.
    using HttpResponseMessage answer = await Send(HttpMethod.Get, ExportAddress,
      ("Origin", "https://evil.example"), ("Sec-Fetch-Site", "cross-site"), ("Sec-Fetch-Mode", "no-cors"), ("Sec-Fetch-Dest", "image"));

    // Assert: Refused, nothing written.
    Assert.Equal(HttpStatusCode.Forbidden, answer.StatusCode);
    Assert.Equal(OldContent, File.ReadAllText(Target));
  }

  /// <summary>
  /// An export needs a POST: an address opened in the browser writes nothing.
  /// </summary>
  [Fact]
  public async Task Export_Get_NotAllowedAndFileKept()
  {
    // Act: A plain GET.
    using HttpResponseMessage answer = await Send(HttpMethod.Get, ExportAddress);

    // Assert: Refused, the answer names the method, nothing written.
    Assert.Equal(HttpStatusCode.MethodNotAllowed, answer.StatusCode);
    Assert.Equal(["POST"], answer.Content.Headers.Allow);
    Assert.Equal(OldContent, File.ReadAllText(Target));
  }

  /// <summary>
  /// An export needs the header, which a web form cannot send.
  /// </summary>
  [Fact]
  public async Task Export_PostWithoutHeader_ForbiddenAndFileKept()
  {
    // Act: A POST any web form could send.
    using HttpResponseMessage answer = await Send(HttpMethod.Post, ExportAddress);

    // Assert: Refused, nothing written.
    Assert.Equal(HttpStatusCode.Forbidden, answer.StatusCode);
    Assert.Equal(OldContent, File.ReadAllText(Target));
  }

  /// <summary>
  /// With method and header, the world is exported.
  /// </summary>
  [Fact]
  public async Task Export_PostWithHeader_WritesWorld()
  {
    // Act: What the MCP server sends.
    using HttpResponseMessage answer = await Send(HttpMethod.Post, ExportAddress, (InspectRequestGuard.HeaderName, InspectRequestGuard.HeaderValue));

    // Assert: The file is the served world.
    Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
    using FileStream stream = File.OpenRead(Target);
    Assert.Equal(Seed, LevelGenWorldSerializer.Read(stream).Meta.Props?.TextSeed);
  }

  /// <summary>
  /// A browser asks the endpoint before it lets a foreign page send the header, and never gets the permission.
  /// </summary>
  [Fact]
  public async Task Export_BrowserAsksForPermission_NotGiven()
  {
    // Act: What a browser asks before a foreign page may send the header.
    using HttpResponseMessage answer = await Send(HttpMethod.Options, ExportAddress,
      ("Origin", "https://evil.example"), ("Access-Control-Request-Method", "POST"),
      ("Access-Control-Request-Headers", InspectRequestGuard.HeaderName));

    // Assert: Refused, without any permission header.
    Assert.False(answer.IsSuccessStatusCode);
    Assert.DoesNotContain(answer.Headers, header => header.Key.StartsWith("Access-Control", StringComparison.OrdinalIgnoreCase));
  }

  /// <summary>
  /// A foreign host name that points to this computer doesn't get in: the browser would take the endpoint for the page's
  /// own server.
  /// </summary>
  [Fact]
  public async Task ForeignHostName_Refused()
  {
    // Act: A web site whose name points to this computer; for the browser that is not a foreign page.
    // Windows refuses such a request itself (the server listens for "localhost" only). On some computers this refusal
    // never arrives (see "Without MCP" in LostInLimbo.LevelEditor.Mcp/README.md), so don't wait long.
    _http.Timeout = TimeSpan.FromSeconds(1);
    HttpStatusCode? status = null;
    try
    {
      using HttpResponseMessage answer = await Send(HttpMethod.Post, ExportAddress,
        ("Host", $"evil.example:{_server.Port}"), ("Sec-Fetch-Site", "same-origin"),
        (InspectRequestGuard.HeaderName, InspectRequestGuard.HeaderValue));
      status = answer.StatusCode;
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
    {
      // Refused without an answer.
    }

    // Assert: Not accepted, nothing written.
    Assert.NotEqual(HttpStatusCode.OK, status);
    Assert.Equal(OldContent, File.ReadAllText(Target));
  }

  /// <summary>
  /// A command sent by a tool is carried out by the game thread.
  /// </summary>
  [Fact]
  public async Task Command_PostWithHeader_GivenOnGameThread()
  {
    // Act: What the MCP server sends.
    using HttpResponseMessage answer = await Send(HttpMethod.Post, StartAddress,
      (InspectRequestGuard.HeaderName, InspectRequestGuard.HeaderValue));

    // Assert: Given once, with its parameter.
    Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
    Assert.Equal([EnLevelGenCommand.Start], _editor.LevelGen.Commands);
    Assert.Equal("a b", _editor.LevelGen.LastInputs?.Seed);
  }

  /// <summary>
  /// A command that doesn't come from a tool is not given.
  /// </summary>
  [Theory]
  [InlineData("GET", null, HttpStatusCode.MethodNotAllowed)]
  [InlineData("POST", null, HttpStatusCode.Forbidden)]
  [InlineData("POST", "https://evil.example", HttpStatusCode.Forbidden)]
  public async Task Command_NotFromATool_RefusedAndNotGiven(string method, string? origin, HttpStatusCode expected)
  {
    // Act: A plain GET, a web form, and a foreign page that somehow got the header through.
    (string, string)[] headers = origin == null
      ? []
      : [("Origin", origin), (InspectRequestGuard.HeaderName, InspectRequestGuard.HeaderValue)];
    using HttpResponseMessage answer = await Send(new HttpMethod(method), StartAddress, headers);

    // Assert: Refused with the matching status code, nothing done.
    Assert.Equal(expected, answer.StatusCode);
    Assert.Empty(_editor.LevelGen.Commands);
  }

  /// <summary>
  /// The answer to a request to quit arrives completely before the editor closes.
  /// </summary>
  [Fact]
  public async Task Quit_AnswerArrivesFirst()
  {
    // Arrange: Closing the editor closes the server, and with it every connection.
    var closed = new TaskCompletionSource();
    _editor.OnQuit = () =>
    {
      _server.Dispose();
      closed.TrySetResult();
    };

    // Act
    using HttpResponseMessage answer = await Send(HttpMethod.Post, $"http://localhost:{_server.Port}/editor/quit",
      (InspectRequestGuard.HeaderName, InspectRequestGuard.HeaderValue));

    // Assert: The whole answer, then the end.
    Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
    Assert.Contains("quitting", await answer.Content.ReadAsStringAsync());
    await closed.Task.WaitAsync(TimeSpan.FromSeconds(30));
    Assert.Equal(1, _editor.Quits);
  }

  /// <summary>
  /// A web page cannot close the editor.
  /// </summary>
  [Theory]
  [InlineData("GET", true)]
  [InlineData("POST", false)]
  public async Task Quit_NotFromATool_Refused(string method, bool withHeader)
  {
    // Act: A plain GET, as a link of a web page makes it, and a web form.
    (string, string)[] headers = withHeader ? [(InspectRequestGuard.HeaderName, InspectRequestGuard.HeaderValue)] : [];
    using HttpResponseMessage answer = await Send(new HttpMethod(method), $"http://localhost:{_server.Port}/editor/quit", headers);

    // Assert: Refused, and the editor runs on.
    Assert.False(answer.IsSuccessStatusCode);
    Assert.Equal(0, _editor.Quits);
  }

  /// <summary>
  /// A screenshot is sent as a PNG file, not as JSON.
  /// </summary>
  [Fact]
  public async Task Screenshot_IsAPictureFile()
  {
    // Act
    using HttpResponseMessage answer = await Send(HttpMethod.Get, $"http://localhost:{_server.Port}/screenshot?maxWidth=100");

    // Assert: PNG content, told by its type and its first bytes.
    Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
    Assert.Equal("image/png", answer.Content.Headers.ContentType?.MediaType);
    Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], (await answer.Content.ReadAsByteArrayAsync())[..4]);
  }

  /// <summary>
  /// A query that can be read in two ways is refused, not guessed.
  /// </summary>
  [Theory]
  [InlineData("limit=1&limit=2", "limit")]
  [InlineData("limit=1&LIMIT=1", "limit")]
  [InlineData("limit", "limit")]
  [InlineData("=5", "without a name")]
  public async Task AmbiguousQuery_IsBadRequest(string query, string message)
  {
    // Act: A repeated parameter, one without a value, one without a name.
    using HttpResponseMessage answer = await Send(HttpMethod.Get, $"http://localhost:{_server.Port}/status-log?{query}");

    // Assert: Refused with a reason that names it as given.
    string body = await answer.Content.ReadAsStringAsync();
    Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
    Assert.Contains(message, body);
    Assert.DoesNotContain("1,2", body);
  }

  /// <summary>
  /// Reading needs no special header.
  /// </summary>
  [Fact]
  public async Task Status_PlainGet_Answered()
  {
    // Act: What curl sends.
    using HttpResponseMessage answer = await Send(HttpMethod.Get, $"http://localhost:{_server.Port}/status");

    // Assert: Answered.
    Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
  }
}
