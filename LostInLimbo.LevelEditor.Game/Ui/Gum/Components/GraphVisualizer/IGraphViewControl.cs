using System.Collections.Generic;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer.Data;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer.Layouts;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer.Render;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer;

/// <summary>
/// What a graph visualizer shows now. World units are pixels at zoom 1; Y points down.
/// </summary>
/// <param name="Positions">Node centers, in node order.</param>
/// <param name="Radii">Node radii, in node order.</param>
/// <param name="Layout">Layout algorithm.</param>
/// <param name="EdgePull">Edge pull strength.</param>
/// <param name="Selection">Selected node or edge.</param>
/// <param name="Zoom">Zoom.</param>
/// <param name="MinZoom">Smallest zoom possible now: the whole graph fits, or the current zoom when that is smaller.</param>
/// <param name="MaxZoom">Largest zoom possible.</param>
/// <param name="Center">World point at the center of the drawing area.</param>
/// <param name="IsFitted">Whether the view still shows the whole graph as fitted.</param>
/// <param name="ViewportSize">Size of the drawing area.</param>
/// <param name="Bounds">World rectangle of the graph.</param>
/// <param name="IsSettled">Whether the nodes came to rest.</param>
public sealed record GraphViewState(
  IReadOnlyList<Vector2> Positions, IReadOnlyList<float> Radii, EnGraphLayoutBuilder Layout, float EdgePull, GraphVisHit Selection,
  float Zoom, float MinZoom, float MaxZoom, Vector2 Center, bool IsFitted, Vector2 ViewportSize, GraphVisBounds Bounds,
  bool IsSettled);

/// <summary>
/// Operates a graph visualizer the way the user does with mouse and controls, for callers that are not the UI. Its controls
/// follow. Game thread only.
/// </summary>
public interface IGraphViewControl
{
  /// <summary>Gets the graph shown; null when there is none.</summary>
  GraphVisData? Graph { get; }

  /// <summary>
  /// Reads what is shown.
  /// </summary>
  /// <returns>State; null when there is no graph, or no room to draw it (yet).</returns>
  GraphViewState? ReadState();

  /// <summary>
  /// Picks a layout. A different one lays the graph out again with its own edge pull, fits the view and clears the
  /// selection; the current one changes nothing.
  /// </summary>
  /// <param name="layout">Layout.</param>
  /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="layout"/> is not a known layout.</exception>
  void SetLayout(EnGraphLayoutBuilder layout);

  /// <summary>Starts the current layout afresh, as picking it again does.</summary>
  void ResetLayout();

  /// <summary>
  /// Changes the edge pull; the nodes follow over the next frames.
  /// </summary>
  /// <param name="strength">Strength, from 0 to <see cref="GumGraphControlPanel.MaxEdgePullStrength"/>.</param>
  /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="strength"/> is outside 0..1.</exception>
  void SetEdgePull(float strength);

  /// <summary>
  /// Selects a node or an edge.
  /// </summary>
  /// <param name="element">Element, by index in <see cref="Graph"/>; <see cref="GraphVisHit.None"/> to clear.</param>
  /// <exception cref="System.ArgumentOutOfRangeException">The graph has no such element.</exception>
  void Select(GraphVisHit element);

  /// <summary>Shows the whole graph. Does nothing while there is none to draw.</summary>
  void FitView();

  /// <summary>
  /// Moves the view, within the limits the user has. Does nothing while there is no graph to draw.
  /// </summary>
  /// <param name="zoom">Zoom, within the limits of <see cref="GraphViewState"/>.</param>
  /// <param name="center">World point wanted at the center.</param>
  /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="zoom"/> is outside the limits.</exception>
  void SetView(float zoom, Vector2 center);

  /// <summary>
  /// Puts a node somewhere, as if dragged there: the others make room, and it is selected.
  /// </summary>
  /// <param name="node">Node index in <see cref="Graph"/>.</param>
  /// <param name="position">New center, world units.</param>
  /// <exception cref="System.ArgumentOutOfRangeException">The graph has no such node.</exception>
  void PlaceNode(int node, Vector2 position);
}
