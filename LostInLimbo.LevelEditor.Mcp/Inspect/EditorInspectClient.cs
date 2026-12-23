using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// Calls the world inspection endpoint of a running editor, commands included, and returns its answers: JSON or a picture.
/// </summary>
public sealed class EditorInspectClient : IDisposable
{
  /// <summary>Environment variable that overrides the endpoint address.</summary>
  public const string BaseAddressVariable = "LIL_INSPECT_URL";

  /// <summary>Default endpoint address; the port matches <c>WorldInspectServer.DefaultPort</c> in the editor.</summary>
  public const string DefaultBaseAddress = "http://localhost:47811/";

  /// <summary>
  /// Header the editor requires for routes that write or change something, so that web pages cannot use them; the same as
  /// <c>InspectRequestGuard.HeaderName</c> in the editor.
  /// </summary>
  public const string WriteHeaderName = "X-Lil-Inspect";

  /// <summary>Value of <see cref="WriteHeaderName"/>.</summary>
  public const string WriteHeaderValue = "1";

  /// <summary>
  /// Longest wait for one answer. A command takes up to 15 s in the editor: 5 s until its follow-up
  /// (<c>InspectCommands.MaxFollowUpDelayMs</c>) and 10 s until the run has ended (<c>InspectCommandTiming</c>). An editor that is
  /// slow to react adds up to 5 s at each of four points.
  /// </summary>
  private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(45);

  /// <summary>HTTP client bound to the endpoint.</summary>
  private readonly HttpClient _http;

  /// <summary>
  /// Creates the client.
  /// </summary>
  /// <param name="baseAddress">Endpoint address, ending with a slash.</param>
  /// <exception cref="ArgumentNullException"><paramref name="baseAddress"/> is null.</exception>
  public EditorInspectClient(Uri baseAddress) : this(baseAddress, new HttpClientHandler())
  {
  }

  /// <summary>
  /// Creates the client over a given message handler (tests use a fake one).
  /// </summary>
  /// <param name="baseAddress">Endpoint address, ending with a slash.</param>
  /// <param name="handler">Message handler; disposed with the client.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public EditorInspectClient(Uri baseAddress, HttpMessageHandler handler)
  {
    ArgumentNullException.ThrowIfNull(baseAddress);
    ArgumentNullException.ThrowIfNull(handler);
    _http = new HttpClient(handler, disposeHandler: true) { BaseAddress = baseAddress, Timeout = RequestTimeout };
  }

  /// <summary>
  /// Resolves the endpoint address from the environment variable value.
  /// </summary>
  /// <param name="configured">Value of <see cref="BaseAddressVariable"/>; null or blank for the default.</param>
  /// <returns>Absolute address ending with a slash.</returns>
  /// <exception cref="ArgumentException">The value is not an absolute address with http or https.</exception>
  public static Uri ResolveBaseAddress(string? configured)
  {
    string text = string.IsNullOrWhiteSpace(configured) ? DefaultBaseAddress : configured.Trim();
    if (!text.EndsWith('/')) text += "/";
    if (!Uri.TryCreate(text, UriKind.Absolute, out Uri? address) || (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps))
      throw new ArgumentException($"{BaseAddressVariable} must be an absolute http address, got '{configured}'.", nameof(configured));
    return address;
  }

  /// <summary>
  /// Builds the relative request address of a route and its parameters; those that are null are left out. An empty one is sent,
  /// so that the editor refuses it instead of taking it for one that isn't given.
  /// </summary>
  /// <param name="route">Route, for example <c>graph/node</c>.</param>
  /// <param name="parameters">Parameters by name.</param>
  /// <returns>Relative address.</returns>
  public static string BuildRequestUri(string route, IEnumerable<KeyValuePair<string, string?>> parameters)
  {
    string query = string.Join("&", parameters
      .Where(parameter => parameter.Value != null)
      .Select(parameter => $"{Uri.EscapeDataString(parameter.Key)}={Uri.EscapeDataString(parameter.Value!)}"));
    return query.Length == 0 ? route : $"{route}?{query}";
  }

  /// <summary>
  /// Asks the editor something (routes that only read).
  /// </summary>
  /// <param name="route">Route, for example <c>graph/node</c>.</param>
  /// <param name="parameters">Query parameters by name; null values are left out.</param>
  /// <param name="cancellationToken">Cancels the request.</param>
  /// <returns>JSON answer.</returns>
  /// <exception cref="McpException">The editor is not reachable, did not answer in time, or answered with an error (its message is included).</exception>
  public Task<string> GetAsync(string route, IEnumerable<KeyValuePair<string, string?>> parameters,
                               CancellationToken cancellationToken) =>
    SendAsync(HttpMethod.Get, route, parameters, ReadText, cancellationToken);

  /// <summary>
  /// Asks the editor for a picture.
  /// </summary>
  /// <param name="route">Route, for example <c>screenshot</c>.</param>
  /// <param name="parameters">Query parameters by name; null values are left out.</param>
  /// <param name="cancellationToken">Cancels the request.</param>
  /// <returns>Picture file and its MIME type.</returns>
  /// <exception cref="McpException">
  /// The editor is not reachable, did not answer in time, or answered with an error (its message is included) or without a picture.
  /// </exception>
  public Task<(byte[] Bytes, string MimeType)> GetImageAsync(string route, IEnumerable<KeyValuePair<string, string?>> parameters,
                                                             CancellationToken cancellationToken) =>
    SendAsync(HttpMethod.Get, route, parameters, async (content, stopping) =>
    {
      string? mimeType = content.Headers.ContentType?.MediaType;
      if (mimeType?.StartsWith("image/", StringComparison.Ordinal) != true)
        throw new McpException($"The editor answered '{route}' without a picture ({mimeType}).");
      return (await content.ReadAsByteArrayAsync(stopping).ConfigureAwait(false), mimeType);
    }, cancellationToken);

  /// <summary>
  /// Tells the editor to do something (routes that write or change something).
  /// </summary>
  /// <param name="route">Route, for example <c>export</c>.</param>
  /// <param name="parameters">Query parameters by name; null values are left out.</param>
  /// <param name="cancellationToken">Cancels the request.</param>
  /// <returns>JSON answer.</returns>
  /// <exception cref="McpException">The editor is not reachable, did not answer in time, or answered with an error (its message is included).</exception>
  public Task<string> PostAsync(string route, IEnumerable<KeyValuePair<string, string?>> parameters,
                                CancellationToken cancellationToken) =>
    SendAsync(HttpMethod.Post, route, parameters, ReadText, cancellationToken);

  /// <summary>
  /// Reads a JSON answer.
  /// </summary>
  /// <param name="content">Body.</param>
  /// <param name="cancellationToken">Cancels the request.</param>
  /// <returns>JSON.</returns>
  private static Task<string> ReadText(HttpContent content, CancellationToken cancellationToken) =>
    content.ReadAsStringAsync(cancellationToken);

  /// <summary>
  /// Sends a request; a POST carries the header the editor requires.
  /// </summary>
  /// <param name="method">HTTP method.</param>
  /// <param name="route">Route.</param>
  /// <param name="parameters">Query parameters by name; null values are left out.</param>
  /// <param name="read">Reads the body of a successful answer.</param>
  /// <param name="cancellationToken">Cancels the request.</param>
  /// <typeparam name="T">Type of the answer.</typeparam>
  /// <returns>Answer.</returns>
  /// <exception cref="McpException">The editor is not reachable, did not answer in time, or answered with an error (its message is included).</exception>
  private async Task<T> SendAsync<T>(HttpMethod method, string route, IEnumerable<KeyValuePair<string, string?>> parameters,
                                     Func<HttpContent, CancellationToken, Task<T>> read, CancellationToken cancellationToken)
  {
    string requestUri = BuildRequestUri(route, parameters);
    using var request = new HttpRequestMessage(method, requestUri);
    if (method == HttpMethod.Post) request.Headers.Add(WriteHeaderName, WriteHeaderValue);

    HttpResponseMessage response;
    try
    {
      response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
    catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
    {
      throw new McpException(
        $"The level editor did not answer '{route}' within {RequestTimeout.TotalSeconds:0} s. It may be busy and still carry out the " +
        "request, so do not repeat it at once; ask status first.", exception);
    }
    catch (HttpRequestException exception)
    {
      throw new McpException(
        $"The level editor is not reachable at {_http.BaseAddress}: {exception.Message} " +
        "Start it in a Debug build (dotnet run --project LostInLimbo.LevelEditor.Windows); the endpoint exists only there.",
        exception);
    }

    using (response)
    {
      if (response.IsSuccessStatusCode) return await read(response.Content, cancellationToken).ConfigureAwait(false);
      string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
      throw new McpException($"The editor answered {(int)response.StatusCode} for '{requestUri}': {body}");
    }
  }

  /// <inheritdoc />
  public void Dispose() => _http.Dispose();
}
