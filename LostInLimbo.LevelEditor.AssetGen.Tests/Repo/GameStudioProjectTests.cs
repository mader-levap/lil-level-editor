using System.Xml.Linq;
using LostInLimbo.LevelEditor.AssetGen.Repo;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Repo;

/// <summary>
/// Checks the project files of this repository for what Stride Game Studio makes of them.
/// </summary>
/// <remarks>
/// Game Studio takes the first Windows program (by name) as its current project, and shows assets that this project doesn't use as
/// excluded from the build. Stride's packages make a program a Windows program unless it says otherwise.
/// </remarks>
public sealed class GameStudioProjectTests
{
  /// <summary>Name of the project that has the assets.</summary>
  private const string GameProject = "LostInLimbo.LevelEditor.Game";

  /// <summary>Beginning of the names of Stride's packages.</summary>
  private const string StridePackagePrefix = "Stride.";

  /// <summary>Value of <c>StridePlatform</c> that keeps a program from becoming Game Studio's current project.</summary>
  private const string SharedPlatform = "Shared";

  /// <summary>Projects that use Stride but not the assets can't become the current project of Game Studio.</summary>
  [Fact]
  public void ProjectsWithStrideButWithoutTheAssets_AreNotWindowsPrograms()
  {
    // Arrange
    string root = RepoPaths.Find(AppContext.BaseDirectory).Root;
    Dictionary<string, XDocument> projects = Directory.GetDirectories(root, "LostInLimbo.LevelEditor.*")
      .SelectMany(folder => Directory.GetFiles(folder, "*.csproj"))
      .ToDictionary(file => Path.GetFileNameWithoutExtension(file), file => XDocument.Load(file));

    // Act
    List<string> wrong = projects.Keys
      .Where(name => !WithReferences(name, projects).Contains(GameProject))
      .Where(name => WithReferences(name, projects).Any(used => UsesStride(projects[used])))
      .Where(name => projects[name].Descendants("StridePlatform").SingleOrDefault()?.Value != SharedPlatform)
      .ToList();

    // Assert: The project with the assets was found, and no other project gets in its way.
    Assert.Contains(GameProject, projects.Keys);
    Assert.Empty(wrong);
  }

  /// <summary>Gets a project and all projects it refers to, directly or not.</summary>
  /// <param name="name">Name of the project.</param>
  /// <param name="projects">All projects by name.</param>
  /// <returns>Names of the projects.</returns>
  private static HashSet<string> WithReferences(string name, IReadOnlyDictionary<string, XDocument> projects)
  {
    HashSet<string> found = [];
    Queue<string> open = new([name]);
    while (open.TryDequeue(out string? current))
    {
      if (!found.Add(current))
        continue;

      foreach (string reference in Includes(projects[current], "ProjectReference"))
        open.Enqueue(Path.GetFileNameWithoutExtension(reference));
    }

    return found;
  }

  /// <summary>Tells whether a project refers to a package of Stride itself.</summary>
  /// <param name="project">The project file.</param>
  /// <returns>True if it does.</returns>
  private static bool UsesStride(XDocument project) =>
    Includes(project, "PackageReference").Any(package => package.StartsWith(StridePackagePrefix, StringComparison.Ordinal));

  /// <summary>Gets what the items of one kind include.</summary>
  /// <param name="project">The project file.</param>
  /// <param name="item">Name of the kind of item.</param>
  /// <returns>The included names or paths.</returns>
  private static IEnumerable<string> Includes(XDocument project, string item) =>
    project.Descendants(item).Select(element => (string?)element.Attribute("Include")).OfType<string>();
}
