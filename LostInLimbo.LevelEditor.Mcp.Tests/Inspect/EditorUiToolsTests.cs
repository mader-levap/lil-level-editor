using LostInLimbo.LevelEditor.Mcp.Inspect;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Headless tests for <see cref="EditorUiTools"/>: route, parameter names and HTTP method of each tool.
/// </summary>
public sealed class EditorUiToolsTests : IDisposable
{
  /// <summary>Fake editor that records the requests.</summary>
  private readonly FakeHttpHandler _handler = new();

  /// <summary>Client over the fake editor.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>Tools under test.</summary>
  private readonly EditorUiTools _tools;

  /// <summary>
  /// Creates the tools over a fake editor.
  /// </summary>
  public EditorUiToolsTests()
  {
    _client = new EditorInspectClient(new Uri("http://localhost:47811/"), _handler);
    _tools = new EditorUiTools(_client);
  }

  /// <inheritdoc />
  public void Dispose() => _client.Dispose();

  /// <summary>
  /// Asking what is open changes nothing.
  /// </summary>
  [Fact]
  public async Task State_Reads()
  {
    // Act
    string answer = await _tools.State();

    // Assert: A plain GET; the editor's answer is passed on.
    Assert.Equal(_handler.Body, answer);
    Assert.Equal((HttpMethod.Get, "ui/state"), (_handler.LastMethod!, _handler.LastPathAndQuery));
  }

  /// <summary>
  /// Everything that operates the UI is sent as a change to its own route.
  /// </summary>
  [Fact]
  public async Task Changes_PostWithHeader()
  {
    // Act + Assert: Answering a dialog names it.
    await _tools.AnswerDialog(3, "confirm");
    Assert.Equal((HttpMethod.Post, "dialog/answer?id=3&answer=confirm", "1"),
                 (_handler.LastMethod!, _handler.LastPathAndQuery, _handler.LastInspectHeader));

    // Act + Assert: The menu is opened on a page.
    await _tools.OpenMenu("Options");
    Assert.Equal((HttpMethod.Post, "menu/open?page=Options", "1"),
                 (_handler.LastMethod!, _handler.LastPathAndQuery, _handler.LastInspectHeader));

    // Act + Assert: Closing the menu needs nothing.
    await _tools.CloseMenu();
    Assert.Equal((HttpMethod.Post, "menu/close", "1"),
                 (_handler.LastMethod!, _handler.LastPathAndQuery, _handler.LastInspectHeader));

    // Act + Assert: An overlay is given by name.
    await _tools.ShowOverlay("LevelInfo");
    Assert.Equal((HttpMethod.Post, "show-overlay?overlay=LevelInfo", "1"),
                 (_handler.LastMethod!, _handler.LastPathAndQuery, _handler.LastInspectHeader));
  }
}
