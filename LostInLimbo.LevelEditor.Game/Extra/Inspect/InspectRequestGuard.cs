using System;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Decides which HTTP requests may reach the inspector. Transport-free, so the rules can be tested.
/// </summary>
/// <remarks>
/// Any web page open in a browser on this computer can send requests to a local endpoint; it only cannot read the
/// answers. So requests of foreign pages are refused, and a route that writes or changes something needs a header which a foreign page may
/// send only with the endpoint's permission (a CORS preflight, an OPTIONS request). The endpoint never gives it.
/// </remarks>
public static class InspectRequestGuard
{
  /// <summary>Header required by routes that write or change something; the MCP server sends the same one (<c>EditorInspectClient</c>).</summary>
  public const string HeaderName = "X-Lil-Inspect";

  /// <summary>Required value of <see cref="HeaderName"/>.</summary>
  public const string HeaderValue = "1";

  /// <summary>HTTP method of routes that only read.</summary>
  public const string ReadMethod = "GET";

  /// <summary>HTTP method of routes that write or change something.</summary>
  public const string WriteMethod = "POST";

  /// <summary>HTTP status code of a request whose sender is refused.</summary>
  public const int Forbidden = 403;

  /// <summary>HTTP status code of a request with the wrong method for its route.</summary>
  public const int MethodNotAllowed = 405;

  /// <summary>
  /// Checks a request.
  /// </summary>
  /// <param name="method">HTTP method.</param>
  /// <param name="route">Route, normalized (see <see cref="InspectRequest.Route"/>).</param>
  /// <param name="port">Port the endpoint listens on.</param>
  /// <param name="origin"><c>Origin</c> header (sent by browsers); null when missing.</param>
  /// <param name="fetchSite"><c>Sec-Fetch-Site</c> header (sent by browsers); null when missing.</param>
  /// <param name="headerValue">Value of <see cref="HeaderName"/>; null when missing.</param>
  /// <returns>Refusal to send back; null when the request may be answered.</returns>
  public static InspectResponse? Check(string method, string route, int port, string? origin, string? fetchSite, string? headerValue)
  {
    if (IsForeignPage(port, origin, fetchSite))
      return InspectResponse.Error(Forbidden, "Requests from other web pages are refused.");

    string required = WorldInspector.MethodOf(route);
    if (!string.Equals(method, required, StringComparison.OrdinalIgnoreCase))
      return InspectResponse.Error(MethodNotAllowed, $"Route '{route}' needs {required}, got {method}.");

    if (required == WriteMethod && headerValue != HeaderValue)
      return InspectResponse.Error(Forbidden, $"Route '{route}' changes something, so it needs the header '{HeaderName}: {HeaderValue}'.");

    return null;
  }

  /// <summary>
  /// Tells whether a web page other than the endpoint's own answers sent the request.
  /// </summary>
  /// <param name="port">Port the endpoint listens on.</param>
  /// <param name="origin"><c>Origin</c> header; null when missing.</param>
  /// <param name="fetchSite"><c>Sec-Fetch-Site</c> header; null when missing.</param>
  /// <returns>True for a foreign page; false for tools (no such headers) and addresses typed into the browser.</returns>
  private static bool IsForeignPage(int port, string? origin, string? fetchSite)
  {
    // "same-site" is foreign too: it is what a page of another local server gets (ports do not count for a site).
    if (fetchSite is not (null or "same-origin" or "none")) return true;
    return origin != null && !string.Equals(origin, $"http://localhost:{port}", StringComparison.OrdinalIgnoreCase);
  }
}
