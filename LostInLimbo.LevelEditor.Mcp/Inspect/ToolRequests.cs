using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// Short forms for what every tool does: ask the editor something, or tell it to do something, with some optional parameters.
/// </summary>
internal static class ToolRequests
{
  /// <summary>
  /// Asks the editor something.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  /// <param name="route">Route.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <param name="parameters">Parameters as name, value pairs; null values are left out.</param>
  /// <returns>JSON answer.</returns>
  public static Task<string> Get(this EditorInspectClient client, string route, CancellationToken cancellationToken,
                                 params (string Name, string? Value)[] parameters) =>
    client.GetAsync(route, Pairs(parameters), cancellationToken);

  /// <summary>
  /// Asks the editor for a picture.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  /// <param name="route">Route.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <param name="parameters">Parameters as name, value pairs; null values are left out.</param>
  /// <returns>Picture file and its MIME type.</returns>
  public static Task<(byte[] Bytes, string MimeType)> GetImage(this EditorInspectClient client, string route,
                                                               CancellationToken cancellationToken,
                                                               params (string Name, string? Value)[] parameters) =>
    client.GetImageAsync(route, Pairs(parameters), cancellationToken);

  /// <summary>
  /// Tells the editor to do something.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  /// <param name="route">Route.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <param name="parameters">Parameters as name, value pairs; null values are left out.</param>
  /// <returns>JSON answer.</returns>
  public static Task<string> Post(this EditorInspectClient client, string route, CancellationToken cancellationToken,
                                  params (string Name, string? Value)[] parameters) =>
    client.PostAsync(route, Pairs(parameters), cancellationToken);

  /// <summary>Formats an optional integer for a query.</summary>
  /// <param name="value">Value.</param>
  /// <returns>Text, or null.</returns>
  public static string? Text(int? value) => value?.ToString(CultureInfo.InvariantCulture);

  /// <summary>Formats an optional number for a query.</summary>
  /// <param name="value">Value.</param>
  /// <returns>Text, or null.</returns>
  public static string? Text(float? value) => value?.ToString(CultureInfo.InvariantCulture);

  /// <summary>Formats an optional boolean for a query.</summary>
  /// <param name="value">Value.</param>
  /// <returns><c>true</c>, <c>false</c> or null.</returns>
  public static string? Text(bool? value) => value switch { true => "true", false => "false", null => null };

  /// <summary>
  /// Converts parameters for the client.
  /// </summary>
  /// <param name="parameters">Parameters.</param>
  /// <returns>Pairs.</returns>
  private static KeyValuePair<string, string?>[] Pairs((string Name, string? Value)[] parameters) =>
    parameters.Select(parameter => new KeyValuePair<string, string?>(parameter.Name, parameter.Value)).ToArray();
}
