using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// HTTP handler for headless tests: records every request address and answers with a scripted response, or throws
/// <see cref="HttpRequestException"/> to imitate an editor that is not running. Never touches the network.
/// </summary>
internal sealed class FakeHttpHandler : HttpMessageHandler
{
  /// <summary>Status code of the scripted answer.</summary>
  public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;

  /// <summary>Body of the scripted answer.</summary>
  public string Body { get; set; } = "{}";

  /// <summary>Picture to answer with instead of <see cref="Body"/>; null for none.</summary>
  public byte[]? Picture { get; set; }

  /// <summary>Whether requests fail as if the connection was refused.</summary>
  public bool RefuseConnection { get; set; }

  /// <summary>Whether requests fail as if no answer came in time.</summary>
  public bool TimeOut { get; set; }

  /// <summary>Absolute addresses of the requests, in order.</summary>
  public List<Uri> Requests { get; } = [];

  /// <summary>Method of the last request; null before the first.</summary>
  public HttpMethod? LastMethod { get; private set; }

  /// <summary>Value of the inspection header of the last request; null when it had none.</summary>
  public string? LastInspectHeader { get; private set; }

  /// <summary>Address of the last request, relative to the base address (route and query).</summary>
  public string LastPathAndQuery => Requests[^1].PathAndQuery.TrimStart('/');

  /// <inheritdoc />
  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
  {
    cancellationToken.ThrowIfCancellationRequested();
    Requests.Add(request.RequestUri ?? throw new InvalidOperationException("Request without an address."));
    LastMethod = request.Method;
    LastInspectHeader = request.Headers.TryGetValues("X-Lil-Inspect", out IEnumerable<string>? values) ? values.Single() : null;
    if (RefuseConnection) throw new HttpRequestException("Connection refused (fake).");

    if (TimeOut) throw new TaskCanceledException("Timeout (fake).", new TimeoutException());

    if (Picture != null)
    {
      var content = new ByteArrayContent(Picture);
      content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
      return Task.FromResult(new HttpResponseMessage(StatusCode) { Content = content });
    }

    return Task.FromResult(new HttpResponseMessage(StatusCode)
    {
      Content = new StringContent(Body, Encoding.UTF8, "application/json"),
    });
  }
}
