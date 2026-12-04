using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer.Data;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer.Render;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Graph.En;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Info;

/// <summary>
/// Translates a generated level graph into the generic model of the graph visualizer. This is the
/// only place that knows both sides: the visualizer never sees level types.
/// </summary>
/// <remarks>
/// Pure and engine-independent. It only describes the graph; it does not reorder, fix or filter
/// what the generator produced.
/// </remarks>
public static class LevelGraphVisAdapter
{
  #region Constants

  /// <summary>Line color of secret passages (dark gray).</summary>
  public static readonly UiRgba SecretEdgeColor = new(70, 70, 70);

  /// <summary>
  /// Relative size used for a node whose <see cref="LilNode.RelSize"/> is not positive, so it is
  /// still drawn (at the visualizer's smallest radius) and the real value stays visible in its data.
  /// </summary>
  public const float SmallestRelativeSize = 0.01f;

  /// <summary>Value shown for an absent group.</summary>
  public const string NoGroupText = "(none)";

  /// <summary>Value shown for an unlimited edge count.</summary>
  public const string UnlimitedText = "unlimited";

  /// <summary>Value shown for an empty list.</summary>
  public const string NoneText = "-";

  /// <summary>Data-panel key of <see cref="LilNode.BuildOrder"/>, which is also shown as the node's badge.</summary>
  public const string BuildOrderKey = "Build order";

  /// <summary>Separator between the items of a list value.</summary>
  private const string ListSeparator = ", ";

  /// <summary>Short label of <see cref="EnPoiType.OptionalGoal"/>.</summary>
  public const string OptionalGoalShortName = "OptGoal";

  /// <summary>Short label of <see cref="EnPoiType.Solution"/>.</summary>
  public const string SolutionShortName = "Sol";

  #endregion

  /// <summary>
  /// Converts a level graph.
  /// </summary>
  /// <param name="graph">Level graph.</param>
  /// <returns>Graph for the visualizer.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="graph"/> is null.</exception>
  /// <exception cref="ArgumentException">
  /// The level graph is malformed (duplicate identifiers, a passage to a missing place or from a
  /// place to itself); see <see cref="GraphVisData"/>.
  /// </exception>
  public static GraphVisData Convert(LilGraph graph)
  {
    ArgumentNullException.ThrowIfNull(graph);

    // POI labels by identifier, used for markers and to describe conditions and reach data by
    // name instead of by GUID.
    IReadOnlyDictionary<Guid, string> poiTexts = PoiLabels(graph);

    IReadOnlyDictionary<string, UiRgba> groupColors = GraphVisColors.AssignColors(
      graph.Nodes.Select(node => node.Style.Group).Where(group => !string.IsNullOrEmpty(group)).Select(group => group!));

    GraphVisNode[] nodes = graph.Nodes.Select(node => ConvertNode(node, groupColors, poiTexts)).ToArray();
    GraphVisEdge[] edges = graph.Edges.Select(edge => ConvertEdge(edge, poiTexts)).ToArray();
    return new GraphVisData(nodes, edges);
  }

  #region Nodes

  /// <summary>
  /// Converts one place.
  /// </summary>
  /// <param name="node">Place.</param>
  /// <param name="groupColors">Color of each group.</param>
  /// <param name="poiTexts">Text of each POI of the graph, by identifier.</param>
  /// <returns>Visualizer node.</returns>
  private static GraphVisNode ConvertNode(
    LilNode node, IReadOnlyDictionary<string, UiRgba> groupColors, IReadOnlyDictionary<Guid, string> poiTexts)
  {
    string? group = string.IsNullOrEmpty(node.Style.Group) ? null : node.Style.Group;

    // Properties are added in display order.
    var properties = new OrderedDictionary<string, string>
    {
      ["Id"] = Id(node.Id),
      ["Relative size"] = node.RelSize.ToString(CultureInfo.InvariantCulture),
      ["Max edges"] = node.MaxEdges < 0 ? UnlimitedText : node.MaxEdges.ToString(CultureInfo.InvariantCulture),
      ["Secret"] = YesNo(node.Secret),
      ["Group"] = group ?? NoGroupText,
      ["POIs"] = node.Pois.Count.ToString(CultureInfo.InvariantCulture),
    };

    // The single POIs are shown indented under their count.
    var indentedKeys = new HashSet<string>();
    for (int i = 0; i < node.Pois.Count; i++)
    {
      LilPoi poi = node.Pois[i];
      string key = $"POI {i + 1}";
      properties[key] = IsUnnamed(poi) ? PoiText(poi.Id, poiTexts) : $"{poi.Name} ({poi.Type})";
      indentedKeys.Add(key);
    }

    properties["Open reach from"] = Join(node.OpenReach.Select(start => PoiText(start, poiTexts)));
    foreach ((Guid start, List<Guid> solutions) in node.Reach.OrderBy(entry => entry.Key))
    {
      properties[$"Reach from {PoiText(start, poiTexts)} needs"] = Join(solutions.Select(solution => PoiText(solution, poiTexts)));
    }

    // Debug data last.
    string buildOrder = node.BuildOrder.ToString(CultureInfo.InvariantCulture);
    properties[BuildOrderKey] = buildOrder;

    return new GraphVisNode
    {
      Id = Id(node.Id),
      RelativeSize = node.RelSize > 0 ? node.RelSize : SmallestRelativeSize,
      Color = group == null ? null : groupColors[group],
      IsDashed = node.Secret,
      IsLayoutRoot = node.Pois.Any(poi => poi.Type == EnPoiType.Start), // layered layout starts at the start room
      IsEmphasized = node.Pois.Any(poi => poi.Type is EnPoiType.Start or EnPoiType.Exit), // where the level begins and ends
      Markers = node.Pois.Select(poi => new GraphVisMarker(Id(poi.Id), PoiText(poi.Id, poiTexts))).ToArray(),
      Badge = buildOrder, // debug: order in which the generator built the place
      Properties = new GraphVisProperties(properties),
      IndentedPropertyKeys = indentedKeys,
    };
  }

  /// <summary>
  /// Labels every POI of the graph: its name, or the short name of its type when it has no name.
  /// Unnamed POIs whose type occurs unnamed more than once in the graph get a number, counted in
  /// graph order (places in order, POIs in order), so they can be told apart: "Sol 1", "Sol 2".
  /// </summary>
  /// <param name="graph">Level graph.</param>
  /// <returns>Label of each POI, by identifier; a repeated identifier keeps its first label.</returns>
  private static IReadOnlyDictionary<Guid, string> PoiLabels(LilGraph graph)
  {
    // First occurrence of each identifier, in graph order.
    var pois = new List<LilPoi>();
    var seen = new HashSet<Guid>();
    foreach (LilPoi poi in graph.Nodes.SelectMany(node => node.Pois))
    {
      if (seen.Add(poi.Id)) pois.Add(poi);
    }

    Dictionary<EnPoiType, int> unnamedTotals = pois.Where(IsUnnamed).GroupBy(poi => poi.Type).ToDictionary(group => group.Key, group => group.Count());
    var unnamedSoFar = new Dictionary<EnPoiType, int>();
    var labels = new Dictionary<Guid, string>();
    foreach (LilPoi poi in pois)
    {
      if (!IsUnnamed(poi))
      {
        labels[poi.Id] = poi.Name!;
        continue;
      }

      string typeName = ShortTypeName(poi.Type);
      if (unnamedTotals[poi.Type] == 1)
      {
        labels[poi.Id] = typeName;
        continue;
      }

      int number = unnamedSoFar.GetValueOrDefault(poi.Type) + 1;
      unnamedSoFar[poi.Type] = number;
      labels[poi.Id] = $"{typeName} {number.ToString(CultureInfo.InvariantCulture)}";
    }

    return labels;
  }

  /// <summary>
  /// Short name of a POI type, as shown in labels.
  /// </summary>
  /// <param name="type">POI type.</param>
  /// <returns><see cref="OptionalGoalShortName"/>, <see cref="SolutionShortName"/>, or the type's own name for the other types.</returns>
  public static string ShortTypeName(EnPoiType type) => type switch
  {
    EnPoiType.OptionalGoal => OptionalGoalShortName,
    EnPoiType.Solution => SolutionShortName,
    _ => type.ToString(),
  };

  /// <summary>
  /// Tells whether a POI has no usable name (missing or blank).
  /// </summary>
  /// <param name="poi">POI.</param>
  /// <returns>True when its label comes from its type.</returns>
  private static bool IsUnnamed(LilPoi poi) => string.IsNullOrWhiteSpace(poi.Name);

  /// <summary>
  /// Text of a POI referenced by identifier.
  /// </summary>
  /// <param name="poiId">POI identifier.</param>
  /// <param name="poiTexts">Text of each POI of the graph, by identifier.</param>
  /// <returns>The POI's label, or its identifier when the graph has no such POI.</returns>
  private static string PoiText(Guid poiId, IReadOnlyDictionary<Guid, string> poiTexts)
  {
    return poiTexts.TryGetValue(poiId, out string? text) ? text : Id(poiId);
  }

  #endregion

  #region Edges

  /// <summary>
  /// Converts one passage.
  /// </summary>
  /// <param name="edge">Passage.</param>
  /// <param name="poiTexts">Text of each POI of the graph, by identifier.</param>
  /// <returns>Visualizer edge.</returns>
  private static GraphVisEdge ConvertEdge(LilEdge edge, IReadOnlyDictionary<Guid, string> poiTexts)
  {
    // Properties are added in display order.
    var properties = new OrderedDictionary<string, string>
    {
      ["Id"] = Id(edge.Id),
      ["From"] = Id(edge.From),
      ["To"] = Id(edge.To),
      ["Direction"] = edge.Direction.ToString(),
      ["Chokepoint"] = YesNo(edge.Chokepoint),
      ["Secret"] = YesNo(edge.Secret),
      ["Conditions"] = edge.Conditions.Count.ToString(CultureInfo.InvariantCulture),
    };

    // The single conditions are shown indented under their count.
    var indentedKeys = new HashSet<string>();
    for (int i = 0; i < edge.Conditions.Count; i++)
    {
      LilCondition condition = edge.Conditions[i];
      string key = $"Condition {i + 1}";
      properties[key] = $"{condition.Type}: {PoiText(condition.RequiresPoi, poiTexts)}";
      indentedKeys.Add(key);
    }

    return new GraphVisEdge
    {
      Id = Id(edge.Id),
      FromId = Id(edge.From),
      ToId = Id(edge.To),
      // A two-way passage points both ways; a one-way passage only at its destination.
      ArrowAtFrom = edge.Direction == EnPassageDirection.Bidirectional,
      ArrowAtTo = true,
      IsDashed = edge.Secret,
      Color = edge.Secret ? SecretEdgeColor : null,
      Label = edge.Conditions.Count == 0 ? null : edge.Conditions.Count.ToString(CultureInfo.InvariantCulture),
      HighlightMarkerIds = edge.Conditions.Select(condition => Id(condition.RequiresPoi)).Distinct().ToArray(),
      Properties = new GraphVisProperties(properties),
      IndentedPropertyKeys = indentedKeys,
    };
  }

  #endregion

  #region Formatting

  /// <summary>
  /// Formats an identifier for the visualizer.
  /// </summary>
  /// <param name="id">Identifier.</param>
  /// <returns>Identifier text.</returns>
  private static string Id(Guid id) => id.ToString();

  /// <summary>
  /// Formats a flag.
  /// </summary>
  /// <param name="value">Flag.</param>
  /// <returns><c>"yes"</c> or <c>"no"</c>.</returns>
  private static string YesNo(bool value) => value ? "yes" : "no";

  /// <summary>
  /// Formats a list.
  /// </summary>
  /// <param name="items">Items.</param>
  /// <returns>Comma-separated items, or <see cref="NoneText"/> when there are none.</returns>
  private static string Join(IEnumerable<string> items)
  {
    string joined = string.Join(ListSeparator, items);
    return joined.Length == 0 ? NoneText : joined;
  }

  #endregion
}
