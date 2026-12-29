using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Ui.Main;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Generation state the inspector answers from, taken on the game thread in one go so every answer is consistent.
/// </summary>
/// <param name="Status">Generation status.</param>
/// <param name="World">Generated world (shared and read-only); null when there is none.</param>
/// <param name="RunInputs">Inputs of the current or last run; null when none was started.</param>
/// <param name="CommandVersion">Command version of the level generation service.</param>
/// <param name="Camera">Pose of the main camera; null when there is none (yet).</param>
/// <param name="ImportedFrom">Path of the map file the world was imported from; null when it was generated.</param>
/// <param name="Control">What goes on in the level generation panel; null while there is none.</param>
/// <param name="CatalogProblems">Why the picked theme catalog can't be used; null or empty when it can.</param>
/// <param name="Ui">What of the UI is open; null while there is none.</param>
public sealed record InspectSnapshot(
  GenerationStatus Status, LilWorld? World, LevelGenRunInputs? RunInputs, long CommandVersion, InspectCamera? Camera = null,
  string? ImportedFrom = null, LevelGenControlState? Control = null, IReadOnlyList<string>? CatalogProblems = null,
  EditorUiState? Ui = null)
{
  /// <summary>
  /// Takes a snapshot from the level generation service. Call on the game thread.
  /// </summary>
  /// <param name="levelGenService">Level generation service.</param>
  /// <param name="camera">Pose of the main camera, read by the caller; null when there is none.</param>
  /// <param name="control">State of the level generation panel, read by the caller; null when there is none.</param>
  /// <param name="ui">What of the UI is open, read by the caller; null while there is none.</param>
  /// <returns>Snapshot.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="levelGenService"/> is null.</exception>
  public static InspectSnapshot Take(ILevelGenService levelGenService, InspectCamera? camera, LevelGenControlState? control = null,
                                     EditorUiState? ui = null)
  {
    ArgumentNullException.ThrowIfNull(levelGenService);
    return new InspectSnapshot(levelGenService.Status(), levelGenService.World(), levelGenService.RunInputs(),
                               levelGenService.CommandVersion, camera, levelGenService.Imported()?.FilePath, control,
                               levelGenService.CatalogProblems, ui);
  }
}

/// <summary>
/// Pose of the main camera in the Stride frame: the local transform of the camera entity, as the camera controller and
/// machinima use it.
/// </summary>
/// <param name="Position">Position.</param>
/// <param name="Rotation">Rotation.</param>
public sealed record InspectCamera(Vector3 Position, Quaternion Rotation);

/// <summary>
/// One inspection request: a route and its query parameters. Transport-free, so the inspector can be tested.
/// </summary>
/// <param name="Route">Route without leading or trailing slashes, lower case (for example <c>graph/node</c>).</param>
/// <param name="Query">Query parameters by name (case ignored).</param>
public sealed record InspectRequest(string Route, IReadOnlyDictionary<string, string> Query)
{
  /// <summary>
  /// Creates a request from a URL path and query parameters.
  /// </summary>
  /// <param name="path">URL path, for example <c>/graph/node/</c>.</param>
  /// <param name="query">Query parameters; null for none. Later duplicates win.</param>
  /// <returns>Request.</returns>
  public static InspectRequest Create(string? path, IEnumerable<KeyValuePair<string, string>>? query = null)
  {
    var parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    if (query != null)
    {
      foreach ((string key, string value) in query) parameters[key] = value;
    }
    string route = (path ?? string.Empty).Trim('/').ToLowerInvariant();
    return new InspectRequest(route, parameters);
  }

  /// <summary>
  /// Reads the parameters of a query string. What is ambiguous is refused, not guessed.
  /// </summary>
  /// <param name="query">Query string as parsed by .NET (already URL-decoded): the values of a repeated parameter are in one entry,
  /// and a part without '=' has no name.</param>
  /// <returns>Parameters.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="query"/> is null.</exception>
  /// <exception cref="InspectException">A parameter is repeated, or has no name or no '='.</exception>
  public static IReadOnlyList<KeyValuePair<string, string>> ReadQuery(NameValueCollection query)
  {
    ArgumentNullException.ThrowIfNull(query);
    var parameters = new List<KeyValuePair<string, string>>();
    for (int index = 0; index < query.Count; index++)
    {
      string? name = query.GetKey(index);
      string[] values = query.GetValues(index) ?? [];
      if (name == null)
      {
        if (Array.Find(values, value => value.Length > 0) is { } part)
          throw new InspectException($"'{part}' in the query is no parameter. Write 'name=value'.");
        continue; // two '&' in a row, or one at the end
      }
      if (name.Length == 0) throw new InspectException("The query holds a value without a name. Write 'name=value'.");
      if (values.Length > 1) throw new InspectException($"Parameter '{name}' is given more than once.");
      parameters.Add(new KeyValuePair<string, string>(name, values.Length > 0 ? values[0] : string.Empty));
    }
    return parameters;
  }

  /// <summary>
  /// Reads an optional text parameter.
  /// </summary>
  /// <param name="name">Parameter name.</param>
  /// <returns>Value, or null when missing or blank.</returns>
  public string? Text(string name) =>
    Query.TryGetValue(name, out string? value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

  /// <summary>
  /// Reads a required path parameter. It must be absolute: the caller does not know the editor's working directory.
  /// </summary>
  /// <param name="name">Parameter name.</param>
  /// <returns>Path as given.</returns>
  /// <exception cref="InspectException">The parameter is missing or relative.</exception>
  public string AbsolutePath(string name)
  {
    string path = Text(name) ?? throw new InspectException($"Parameter '{name}' is required.");
    return Path.IsPathFullyQualified(path) ? path : throw new InspectException($"Parameter '{name}' must be absolute, got '{path}'.");
  }

  /// <summary>
  /// Reads an optional integer parameter.
  /// </summary>
  /// <param name="name">Parameter name.</param>
  /// <param name="fallback">Value when the parameter is missing.</param>
  /// <returns>Value.</returns>
  /// <exception cref="InspectException">The parameter is not an integer.</exception>
  public int Int(string name, int fallback)
  {
    string? text = Text(name);
    if (text == null) return fallback;
    return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
      ? value
      : throw new InspectException($"Parameter '{name}' must be an integer, got '{text}'.");
  }

  /// <summary>
  /// Reads a required integer parameter.
  /// </summary>
  /// <param name="name">Parameter name.</param>
  /// <returns>Value.</returns>
  /// <exception cref="InspectException">The parameter is missing or not an integer.</exception>
  public int RequiredInt(string name) =>
    Text(name) == null ? throw new InspectException($"Parameter '{name}' is required.") : Int(name, 0);

  /// <summary>
  /// Reads an optional number.
  /// </summary>
  /// <param name="name">Parameter name.</param>
  /// <param name="fallback">Value when the parameter is missing.</param>
  /// <returns>Value; always finite when given.</returns>
  /// <exception cref="InspectException">The parameter is not a number.</exception>
  public float Float(string name, float fallback)
  {
    string? text = Text(name);
    if (text == null) return fallback;
    return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && float.IsFinite(value)
      ? value
      : throw new InspectException($"Parameter '{name}' must be a number, got '{text}'.");
  }

  /// <summary>
  /// Reads an optional list of numbers separated by commas.
  /// </summary>
  /// <param name="name">Parameter name.</param>
  /// <param name="count">Expected number of values.</param>
  /// <returns>Values, all finite; null when the parameter is missing.</returns>
  /// <exception cref="InspectException">Another count, or something that is not a number.</exception>
  public float[]? Floats(string name, int count)
  {
    if (Text(name) is not { } text) return null;
    string[] parts = text.Split(',', StringSplitOptions.TrimEntries);
    var values = new float[count];
    bool valid = parts.Length == count;
    for (int index = 0; index < count && valid; index++)
    {
      valid = float.TryParse(parts[index], NumberStyles.Float, CultureInfo.InvariantCulture, out values[index])
              && float.IsFinite(values[index]);
    }
    return valid ? values : throw new InspectException($"Parameter '{name}' must hold {count} comma-separated numbers, got '{text}'.");
  }

  /// <summary>
  /// Refuses a request without any parameter, or with an empty one. For routes on which everything is optional and what isn't
  /// given stays: such a request would change nothing without saying so.
  /// </summary>
  /// <exception cref="InspectException">No parameter, or an empty one.</exception>
  public void RequireValues()
  {
    if (Query.Count == 0) throw new InspectException($"'{Route}' needs at least one parameter.");
    RefuseEmptyValues();
  }

  /// <summary>
  /// Refuses a request with an empty parameter: it would be taken for one that isn't given.
  /// </summary>
  /// <exception cref="InspectException">An empty parameter.</exception>
  public void RefuseEmptyValues()
  {
    foreach (string name in Query.Keys)
    {
      if (Text(name) == null) throw new InspectException($"Parameter '{name}' has no value.");
    }
  }

  /// <summary>
  /// Reads an optional boolean parameter (<c>true</c>/<c>false</c>/<c>1</c>/<c>0</c>).
  /// </summary>
  /// <param name="name">Parameter name.</param>
  /// <param name="fallback">Value when the parameter is missing.</param>
  /// <returns>Value.</returns>
  /// <exception cref="InspectException">The parameter is not a boolean.</exception>
  public bool Bool(string name, bool fallback)
  {
    string? text = Text(name);
    if (text == null) return fallback;
    if (text == "1" || text.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
    if (text == "0" || text.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
    throw new InspectException($"Parameter '{name}' must be true or false, got '{text}'.");
  }

  /// <summary>
  /// Reads an optional parameter that names a value of an enum. Its number is no name.
  /// </summary>
  /// <typeparam name="T">Enum.</typeparam>
  /// <param name="name">Parameter name.</param>
  /// <returns>Value; null when the parameter is missing.</returns>
  /// <exception cref="InspectException">Unknown name.</exception>
  public T? Choice<T>(string name) where T : struct, Enum
  {
    if (Text(name) is not { } text) return null;
    foreach (T value in Enum.GetValues<T>())
    {
      if (value.ToString().Equals(text, StringComparison.OrdinalIgnoreCase)) return value;
    }
    throw new InspectException($"Parameter '{name}' must be one of {string.Join(", ", Enum.GetNames<T>())}, got '{text}'.");
  }

  /// <summary>
  /// Reads a required GUID parameter.
  /// </summary>
  /// <param name="name">Parameter name.</param>
  /// <returns>Value.</returns>
  /// <exception cref="InspectException">The parameter is missing or not a GUID.</exception>
  public Guid RequiredGuid(string name)
  {
    string text = Text(name) ?? throw new InspectException($"Parameter '{name}' is required.");
    return Guid.TryParse(text, out Guid value)
      ? value
      : throw new InspectException($"Parameter '{name}' must be a GUID, got '{text}'.");
  }

  /// <summary>
  /// Reads a required list of integers separated by commas.
  /// </summary>
  /// <param name="name">Parameter name.</param>
  /// <param name="count">Expected number of values.</param>
  /// <returns>Values.</returns>
  /// <exception cref="InspectException">The parameter is missing, has another count or holds a non-integer.</exception>
  public int[] RequiredInts(string name, int count)
  {
    string text = Text(name) ?? throw new InspectException($"Parameter '{name}' is required.");
    string[] parts = text.Split(',', StringSplitOptions.TrimEntries);
    if (parts.Length != count)
      throw new InspectException($"Parameter '{name}' must hold {count} comma-separated integers, got '{text}'.");

    var values = new int[count];
    for (int index = 0; index < count; index++)
    {
      if (!int.TryParse(parts[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out values[index]))
        throw new InspectException($"Parameter '{name}' must hold integers only, got '{text}'.");
    }
    return values;
  }
}

/// <summary>
/// Answer to an inspection request.
/// </summary>
/// <param name="StatusCode">HTTP status code.</param>
/// <param name="Json">JSON body.</param>
/// <param name="Png">Picture to send instead of <paramref name="Json"/>; null for a normal answer.</param>
/// <param name="AfterSent">What to do once the answer was sent (or could not be); null for nothing.</param>
public sealed record InspectResponse(int StatusCode, string Json, byte[]? Png = null, Func<Task>? AfterSent = null)
{
  /// <summary>HTTP status code of a successful answer.</summary>
  public const int Ok = 200;

  /// <summary>HTTP status code of a bad request (bad or missing parameter).</summary>
  public const int BadRequest = 400;

  /// <summary>HTTP status code of an unknown route or object.</summary>
  public const int NotFound = 404;

  /// <summary>
  /// HTTP status code when the state of the editor does not allow the request: no world, an open menu or dialog, a playing machinima,
  /// a file that already exists and so on.
  /// </summary>
  public const int Conflict = 409;

  /// <summary>HTTP status code of an unexpected failure.</summary>
  public const int InternalError = 500;

  /// <summary>HTTP status code when the editor did not answer in time, is still loading or is shutting down.</summary>
  public const int Unavailable = 503;

  /// <summary>
  /// Creates a successful answer.
  /// </summary>
  /// <param name="value">Value to serialize, an <see cref="InspectPicture"/> or an <see cref="InspectLastAnswer"/>.</param>
  /// <returns>Answer.</returns>
  public static InspectResponse Success(object value) => value switch
  {
    InspectPicture picture => new(Ok, string.Empty, picture.Png),
    InspectLastAnswer last => new(Ok, InspectJson.Serialize(last.Value), AfterSent: last.AfterSent),
    _ => new(Ok, InspectJson.Serialize(value)),
  };

  /// <summary>
  /// Creates an error answer <c>{ "error": message }</c>.
  /// </summary>
  /// <param name="statusCode">HTTP status code.</param>
  /// <param name="message">Error message.</param>
  /// <returns>Answer.</returns>
  public static InspectResponse Error(int statusCode, string message) =>
    new(statusCode, InspectJson.Serialize(new Dictionary<string, string> { ["error"] = message }));
}

/// <summary>
/// Answer that is a picture.
/// </summary>
/// <param name="Png">PNG file.</param>
public sealed record InspectPicture(byte[] Png);

/// <summary>
/// Answer to a request whose work ends the endpoint itself, so that the answer has to go out first.
/// </summary>
/// <param name="Value">Value to serialize.</param>
/// <param name="AfterSent">The work.</param>
public sealed record InspectLastAnswer(object Value, Func<Task> AfterSent);

/// <summary>
/// A request the inspector cannot answer, with the HTTP status code to report.
/// </summary>
public sealed class InspectException : Exception
{
  /// <summary>
  /// Creates the exception.
  /// </summary>
  /// <param name="message">Message for the caller.</param>
  /// <param name="statusCode">HTTP status code; bad request by default.</param>
  public InspectException(string message, int statusCode = InspectResponse.BadRequest) : base(message)
  {
    StatusCode = statusCode;
  }

  /// <summary>HTTP status code to report.</summary>
  public int StatusCode { get; }
}
