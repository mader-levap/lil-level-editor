using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Services;
using LostInLimbo.LevelEditor.Services.LevelGen;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Local HTTP endpoint for inspecting the generated world and operating the editor from outside (tools, scripts, the
/// <c>LostInLimbo.LevelEditor.Mcp</c> server). Thin shell: <see cref="WorldInspector"/> answers questions about the world,
/// <see cref="InspectActions"/> does everything else.
/// </summary>
/// <remarks>
/// <para>
/// Listens on <c>http://localhost:{port}/</c> (local clients only, no foreign web pages; see
/// <see cref="InspectRequestGuard"/>); try <c>/help</c>. Created by the editor in Debug builds only. <see cref="Update"/>
/// must be called every frame on the game thread: it takes the snapshots that requests are answered from and gives the
/// commands. Everything else runs on pool threads and only reads the snapshot.
/// </para>
/// <para>Failing to listen (port in use) is logged and leaves the editor running without the endpoint.</para>
/// </remarks>
public sealed class WorldInspectServer : GameServiceBase, IDisposable
{
  /// <summary>Default port; the MCP server uses the same one.</summary>
  public const int DefaultPort = 47811;

  /// <summary>Longest wait for the game thread to begin with the work of a request.</summary>
  private static readonly TimeSpan GameThreadTimeout = TimeSpan.FromSeconds(5);

  /// <summary>
  /// Time the client has to read an answer after which the endpoint closes. Closing resets the connections, and Windows then
  /// drops what the client has received but not read yet; nothing tells the server when it did.
  /// </summary>
  private static readonly TimeSpan LastAnswerGrace = TimeSpan.FromMilliseconds(500);

  /// <summary>Level generation service the snapshots are taken from.</summary>
  private readonly ILevelGenService _levelGenService;

  /// <summary>Reads the main camera pose on the game thread; returns null when there is no camera.</summary>
  private readonly Func<InspectCamera?> _readCamera;

  /// <summary>Editor parts.</summary>
  private readonly InspectHost _host;

  /// <summary>Answers the requests.</summary>
  private readonly WorldInspector _inspector = new();

  /// <summary>Carries out the requests that operate the editor.</summary>
  private readonly InspectActions _actions;

  /// <summary>Work the request handlers have for the game thread.</summary>
  private readonly GameThreadQueue _gameThread = new();

  /// <summary>
  /// Cancelled on <see cref="Dispose"/>. Not disposed itself: handlers still running may read its token, and a source
  /// without timers holds nothing that needs releasing.
  /// </summary>
  private readonly CancellationTokenSource _stopping = new();

  /// <summary>HTTP listener; null until <see cref="Start"/> succeeded.</summary>
  private HttpListener? _listener;

  /// <summary>
  /// Creates the server; it listens once <see cref="Start"/> is called.
  /// </summary>
  /// <param name="levelGenService">Level generation service.</param>
  /// <param name="readCamera">Reads the main camera pose (called on the game thread); returns null when there is none.</param>
  /// <param name="host">What requests that operate the editor need from it.</param>
  /// <param name="port">Port to listen on.</param>
  /// <exception cref="ArgumentNullException">A delegate or service is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="port"/> is not a valid port.</exception>
  public WorldInspectServer(ILevelGenService levelGenService, Func<InspectCamera?> readCamera, InspectHost host,
                            int port = DefaultPort)
  {
    _levelGenService = levelGenService ?? throw new ArgumentNullException(nameof(levelGenService));
    _readCamera = readCamera ?? throw new ArgumentNullException(nameof(readCamera));
    ArgumentOutOfRangeException.ThrowIfLessThan(port, IPEndPoint.MinPort + 1);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(port, IPEndPoint.MaxPort);
    Port = port;
    _host = host ?? throw new ArgumentNullException(nameof(host));
    _actions = InspectActions.Create(new InspectGate(_gameThread, host, GameThreadTimeout), TakeSnapshot, host);
  }

  /// <summary>Port the server listens (or would listen) on.</summary>
  public int Port { get; }

  /// <summary>Whether the server listens.</summary>
  public bool IsListening => _listener?.IsListening ?? false;

  /// <summary>
  /// Starts listening. Does nothing when already listening or disposed; logs and gives up when the port is taken.
  /// </summary>
  public void Start()
  {
    if (_listener != null || _stopping.IsCancellationRequested) return;

    var listener = new HttpListener();
    // "localhost" needs no URL reservation (no admin rights); "+" or "*" would.
    listener.Prefixes.Add($"http://localhost:{Port}/");
    try
    {
      listener.Start();
    }
    catch (HttpListenerException exception)
    {
      Log.Warning($"World inspection: could not listen on port {Port} - {exception.Message}");
      listener.Close();
      return;
    }

    _listener = listener;
    // Runs until Dispose closes the listener; failures are logged inside.
    _ = AcceptLoopAsync(listener, _stopping.Token);
    Log.Debug($"World inspection: listening on http://localhost:{Port}/ (try /help).");
  }

  /// <summary>
  /// Takes snapshots and gives commands for waiting requests. Call every frame on the game thread; nothing happens when
  /// none waits.
  /// </summary>
  public void Update() => _gameThread.Pump();

  /// <summary>
  /// Takes a snapshot of the generation state. Game thread.
  /// </summary>
  /// <returns>Snapshot.</returns>
  private InspectSnapshot TakeSnapshot() => InspectSnapshot.Take(_levelGenService, _readCamera(), _host.FindLevelGen()?.State);

  /// <summary>
  /// Stops listening and fails the requests still waiting for the game thread.
  /// </summary>
  public void Dispose()
  {
    if (_stopping.IsCancellationRequested) return;
    _stopping.Cancel();
    _gameThread.Close();
    _listener?.Close();
    _listener = null;
  }

  #region Requests

  /// <summary>
  /// Accepts requests until the listener closes; each one is handled on its own.
  /// </summary>
  /// <param name="listener">Listener.</param>
  /// <param name="stopping">Cancelled on shutdown.</param>
  /// <returns>Task that ends when the listener closes.</returns>
  private async Task AcceptLoopAsync(HttpListener listener, CancellationToken stopping)
  {
    while (!stopping.IsCancellationRequested)
    {
      HttpListenerContext context;
      try
      {
        context = await listener.GetContextAsync().ConfigureAwait(false);
      }
      catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException or InvalidOperationException)
      {
        // Closing the listener ends the wait with one of these; anything else while running is worth a line.
        if (!stopping.IsCancellationRequested) Log.Warning($"World inspection: stopped accepting requests - {exception.Message}");
        return;
      }

      // Not awaited: requests are independent. HandleAsync never throws.
      _ = HandleAsync(context, stopping);
    }
  }

  /// <summary>
  /// Answers one request.
  /// </summary>
  /// <param name="context">Request context.</param>
  /// <param name="stopping">Cancelled on shutdown.</param>
  /// <returns>Task that ends when the answer was sent (or could not be).</returns>
  private async Task HandleAsync(HttpListenerContext context, CancellationToken stopping)
  {
    InspectResponse response;
    try
    {
      HttpListenerRequest httpRequest = context.Request;
      if (!httpRequest.IsLocal)
      {
        response = InspectResponse.Error(InspectRequestGuard.Forbidden, "Only local clients may inspect the world.");
      }
      else
      {
        InspectRequest request = InspectRequest.Create(httpRequest.Url?.AbsolutePath, QueryOf(httpRequest.QueryString));
        InspectResponse? refusal = InspectRequestGuard.Check(
          httpRequest.HttpMethod, request.Route, Port, httpRequest.Headers["Origin"], httpRequest.Headers["Sec-Fetch-Site"],
          httpRequest.Headers[InspectRequestGuard.HeaderName]);
        if (refusal != null)
        {
          Log.Debug($"World inspection: refused {httpRequest.HttpMethod} {request.Route} ({refusal.StatusCode}).");
          if (refusal.StatusCode == InspectRequestGuard.MethodNotAllowed)
            context.Response.Headers["Allow"] = WorldInspector.MethodOf(request.Route);
          response = refusal;
        }
        else if (_actions.Handles(request.Route))
        {
          response = await _actions.HandleAsync(request, stopping).ConfigureAwait(false);
        }
        else
        {
          InspectSnapshot snapshot = await _gameThread.Run(TakeSnapshot, GameThreadTimeout).ConfigureAwait(false);
          response = _inspector.Handle(request, snapshot);
        }
      }
    }
    catch (TimeoutException)
    {
      response = InspectResponse.Error(InspectResponse.Unavailable,
        $"The editor did not answer in time (frame loop stalled or paused in a debugger?).");
    }
    catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException)
    {
      response = InspectResponse.Error(InspectResponse.Unavailable, "The editor is shutting down.");
    }
    catch (Exception exception)
    {
      // Unexpected: a bug in the inspector or broken world data. Logged and reported to the client in full.
      Log.Error($"World inspection: request {context.Request.Url} failed - {exception}");
      response = InspectResponse.Error(InspectResponse.InternalError, exception.ToString());
    }

    await WriteAsync(context, response).ConfigureAwait(false);
    if (response.AfterSent != null) await RunAfterSentAsync(response.AfterSent).ConfigureAwait(false);
  }

  /// <summary>
  /// Does what had to wait until the client has its answer.
  /// </summary>
  /// <param name="work">Work.</param>
  /// <returns>Task that ends with the work.</returns>
  private async Task RunAfterSentAsync(Func<Task> work)
  {
    try
    {
      await Task.Delay(LastAnswerGrace, _stopping.Token).ConfigureAwait(false);
      await work().ConfigureAwait(false);
    }
    catch (Exception exception)
    {
      // The client has its answer already, so the log is the only place left. Closing meanwhile is expected.
      if (exception is ObjectDisposedException or OperationCanceledException) return;
      Log.Error($"World inspection: work after an answer failed - {exception}");
    }
  }

  /// <summary>
  /// Sends an answer.
  /// </summary>
  /// <param name="context">Request context.</param>
  /// <param name="response">Answer.</param>
  /// <returns>Task that ends when the answer was sent (or could not be).</returns>
  private async Task WriteAsync(HttpListenerContext context, InspectResponse response)
  {
    try
    {
      byte[] body = response.Png ?? Encoding.UTF8.GetBytes(response.Json);
      context.Response.StatusCode = response.StatusCode;
      context.Response.ContentType = response.Png != null ? "image/png" : "application/json; charset=utf-8";
      context.Response.ContentLength64 = body.Length;
      await context.Response.OutputStream.WriteAsync(body).ConfigureAwait(false);
      context.Response.Close();
    }
    catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException or InvalidOperationException)
    {
      // The client went away or the editor is closing; nobody is left to tell.
      Log.Verbose($"World inspection: could not send the answer - {exception.Message}");
    }
  }

  /// <summary>
  /// Converts the query string collection (already URL-decoded) into pairs; parameters without a name are skipped.
  /// </summary>
  /// <param name="query">Query string collection.</param>
  /// <returns>Parameters.</returns>
  private static IEnumerable<KeyValuePair<string, string>> QueryOf(NameValueCollection query)
  {
    foreach (string? key in query.AllKeys)
    {
      if (key == null) continue;
      yield return new KeyValuePair<string, string>(key, query[key] ?? string.Empty);
    }
  }

  #endregion
}
