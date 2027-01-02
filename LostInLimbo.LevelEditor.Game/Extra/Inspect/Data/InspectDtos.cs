using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.Lighting;
using LostInLimbo.LevelEditor.Services.Options.Data;
using LostInLimbo.LevelEditor.Services.SystemInfo.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Data;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer.Layouts;
using LostInLimbo.LevelEditor.Ui.Main;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Vector2 = Stride.Core.Mathematics.Vector2;

namespace LostInLimbo.LevelEditor.Extra.Inspect.Data;

/// <summary>One page of a long list.</summary>
/// <param name="Total">Number of matching items in the whole list.</param>
/// <param name="Offset">Index of the first item of this page among the matching items.</param>
/// <param name="Count">Number of items in this page.</param>
/// <param name="Items">Items of this page.</param>
public sealed record DatInspectPage(int Total, int Offset, int Count, IReadOnlyList<object> Items);

/// <summary>One route of the inspection endpoint, for the help answer.</summary>
/// <param name="Route">Route, for example <c>graph/node</c>.</param>
/// <param name="Description">What it answers.</param>
/// <param name="Parameters">Query parameters; null when it has none.</param>
/// <param name="Method">HTTP method it needs (see <see cref="InspectRequestGuard"/>).</param>
public sealed record DatInspectRoute(
  string Route, string Description, string? Parameters, string Method = InspectRequestGuard.ReadMethod);

/// <summary>Generation status.</summary>
/// <param name="Result">Generation result (None, Running, Paused, Finished, ...).</param>
/// <param name="Seed">Numeric seed of the run.</param>
/// <param name="TextSeed">Seed text the run was started with; null when no run was started.</param>
/// <param name="Completion">Completion, 0 to 1.</param>
/// <param name="ElapsedMs">Elapsed run time in milliseconds.</param>
/// <param name="Error">
/// Exception of a failed run, or the reason why a paused run could not be resumed (it stays Paused); null when none.
/// Check <paramref name="Result"/>, not this value, to detect a failed run.
/// </param>
/// <param name="ErrorIssues">Number of validation errors.</param>
/// <param name="WarningIssues">Number of validation warnings.</param>
/// <param name="CommandVersion">Command version of the level generation service (raised by every accepted command).</param>
/// <param name="HasWorld">Whether a world is available.</param>
/// <param name="RunId">Run id of the world; null without a world.</param>
/// <param name="Phase">Generation phase of the world; null without a world.</param>
/// <param name="ImportedFrom">
/// Path of the map file the world was imported from; null when it was generated or continued since. An imported map has
/// no elapsed time; its seed is 0 when the file holds no configuration.
/// </param>
/// <param name="Looping">Whether a generation loop runs; null (like the two below) while the UI is still loading.</param>
/// <param name="Settled">Whether nothing is going on: no loop, no run, and the level is drawn.</param>
/// <param name="PossibleCommands">
/// Generation commands possible now, like the enabled buttons (<c>start</c>, <c>loopOn</c>, ...). An open menu or dialog, or a
/// machinima, blocks them all the same.
/// </param>
/// <param name="CatalogProblems">
/// Why the theme catalog picked in the forms can't be used, so no run can be started from scratch and no level is shown; null when
/// all is well.
/// </param>
/// <param name="BlockedBy">
/// What is open while it blocks everything that changes something: the main menu, a dialog or a machinima; null when nothing does.
/// </param>
public sealed record DatInspectStatus(
  string Result, long Seed, string? TextSeed, float Completion, double ElapsedMs, string? Error, int ErrorIssues,
  int WarningIssues, long CommandVersion, bool HasWorld, long? RunId, string? Phase, string? ImportedFrom,
  bool? Looping, bool? Settled, IReadOnlyList<string>? PossibleCommands, IReadOnlyList<string>? CatalogProblems,
  EditorUiState? BlockedBy);

/// <summary>Overview of a world.</summary>
/// <param name="Phase">Generation phase.</param>
/// <param name="Steps">Generation steps taken.</param>
/// <param name="RunId">Run id.</param>
/// <param name="Revision">Map revision.</param>
/// <param name="RealizedRevision">Realized map revision.</param>
/// <param name="Degeneration">Degeneration of every area that neither sets nor inherits one.</param>
/// <param name="Wear">Wear, 0 to 1, of every area that neither sets nor inherits one.</param>
/// <param name="Counts">Number of objects by list (removed ones excluded, tables and strings included).</param>
/// <param name="Spaces">Live spaces.</param>
public sealed record DatInspectSummary(
  string Phase, long Steps, long RunId, long Revision, long RealizedRevision, float Degeneration, float Wear,
  IReadOnlyDictionary<string, int> Counts, IReadOnlyList<DatInspectSpace> Spaces);

/// <summary>A space.</summary>
/// <param name="Id">Space id.</param>
/// <param name="Removed">Whether it is removed.</param>
/// <param name="Bounds">Cell bounds; null when empty.</param>
/// <param name="ChunkCount">Number of chunks with a revision.</param>
public sealed record DatInspectSpace(int Id, bool Removed, LilBox? Bounds, int ChunkCount);

/// <summary>A graph node, short form.</summary>
/// <param name="Id">Node id.</param>
/// <param name="BuildOrder">Build order (debug).</param>
/// <param name="RelSize">Relative size.</param>
/// <param name="MaxEdges">Most edges allowed.</param>
/// <param name="Degree">Number of edges that touch the node.</param>
/// <param name="Secret">Whether the node is secret.</param>
/// <param name="Group">Style group; null when none.</param>
/// <param name="PoiCount">Number of points of interest.</param>
public sealed record DatInspectNodeSummary(
  Guid Id, int BuildOrder, int RelSize, int MaxEdges, int Degree, bool Secret, string? Group, int PoiCount);

/// <summary>A graph node with its surroundings.</summary>
/// <param name="Node">Node.</param>
/// <param name="Edges">Edges that touch the node.</param>
/// <param name="AreaIds">Map areas that realize the node.</param>
public sealed record DatInspectNodeDetail(LilNode Node, IReadOnlyList<LilEdge> Edges, IReadOnlyList<int> AreaIds);

/// <summary>A graph edge with its surroundings.</summary>
/// <param name="Edge">Edge.</param>
/// <param name="PassageIds">Map passages that realize the edge.</param>
public sealed record DatInspectEdgeDetail(LilEdge Edge, IReadOnlyList<int> PassageIds);

/// <summary>A validation issue.</summary>
/// <param name="Index">Index in the issue list of the generation status.</param>
/// <param name="Severity">Severity.</param>
/// <param name="Code">Issue code.</param>
/// <param name="Message">Message.</param>
/// <param name="Subjects">Objects the issue is about.</param>
public sealed record DatInspectIssue(
  int Index, string Severity, string Code, string Message, IReadOnlyList<DatInspectIssueSubject> Subjects);

/// <summary>Object an issue is about; only the fields of its kind are set.</summary>
/// <param name="Kind">Subject kind.</param>
/// <param name="GraphId">Graph object id (node, edge, POI).</param>
/// <param name="MapId">Map object id or table index.</param>
/// <param name="SpaceId">Space of cells or faces.</param>
/// <param name="Box">Cells.</param>
/// <param name="Rect">Faces.</param>
/// <param name="Key">Path of a catalog entry, as <c>catalog/entry</c> takes it.</param>
public sealed record DatInspectIssueSubject(
  string Kind, Guid? GraphId, int? MapId, int? SpaceId, LilBox? Box, LilFaceRect? Rect, string? Key);

/// <summary>A map area, with its string ids resolved.</summary>
/// <param name="Area">Area as stored.</param>
/// <param name="ThemeName">Theme string; null when inherited.</param>
/// <param name="SubthemeName">Subtheme string; null when inherited.</param>
/// <param name="ZoneName">Zone string; null when inherited.</param>
/// <param name="BuilderName">Builder string; null when none.</param>
/// <param name="TagNames">Tag strings.</param>
/// <param name="EffectiveDegeneration">
/// Degeneration that counts for the area: its own, or else the nearest one above it, or else the map's. Null when a broken map
/// does not tell what is above it.
/// </param>
/// <param name="EffectiveWear">Wear, 0 to 1, that counts for the area; found, and null, in the same way.</param>
public sealed record DatInspectArea(
  LilMapArea Area, string? ThemeName, string? SubthemeName, string? ZoneName, string? BuilderName,
  IReadOnlyList<string> TagNames, float? EffectiveDegeneration, float? EffectiveWear);

/// <summary>An opening, with its assets resolved.</summary>
/// <param name="AssetName">Key of its asset; null for the theme's default.</param>
/// <param name="DressingFrontName">Key of the dressing on its front side; null when none.</param>
/// <param name="DressingBackName">Key of the dressing on its back side; null when none.</param>
/// <param name="Opening">Opening as stored.</param>
public sealed record DatInspectOpening(
  string? AssetName, string? DressingFrontName, string? DressingBackName, LilOpening Opening);

/// <summary>An entity, with its type resolved.</summary>
/// <param name="TypeName">Key of its entity type, which is also the key of its asset, except for a reservation, which has none.</param>
/// <param name="Entity">Entity as stored.</param>
public sealed record DatInspectEntity(string? TypeName, LilEntity Entity);

/// <summary>A piece, with its id (list index + 1), and its asset key and materials resolved.</summary>
/// <param name="Id">List index + 1.</param>
/// <param name="AssetKeyName">Asset key string.</param>
/// <param name="MaterialNames">
/// Keys of its materials 0 to 2, which its asset's slots refer to by number; null for one it lacks. Null when it has none at all.
/// </param>
/// <param name="Colors">What it got from color sets of the catalog; null when none of its materials has one.</param>
/// <param name="Textures">What it got from texture sets of the catalog; null when none of its materials has one.</param>
/// <param name="Piece">Piece as stored.</param>
public sealed record DatInspectPiece(
  int Id, string? AssetKeyName, IReadOnlyList<string?>? MaterialNames, IReadOnlyList<DatInspectPieceColor>? Colors, IReadOnlyList<DatInspectPieceTexture>? Textures,
  LilPiece Piece);

/// <summary>The color that a piece got from a color set of the catalog.</summary>
/// <param name="Slot">Material slot of its asset.</param>
/// <param name="Material">Key of the material in that slot.</param>
/// <param name="ColorSet">Key of the color set that the material names.</param>
/// <param name="Color">The color; null when the set is missing or empty, which only a faulty catalog has.</param>
public sealed record DatInspectPieceColor(string Slot, string Material, string ColorSet, string? Color);

/// <summary>The picture that a piece got from a texture set of the catalog, such as a label.</summary>
/// <param name="Slot">Material slot of its asset.</param>
/// <param name="Material">Key of the material in that slot.</param>
/// <param name="TextureSet">Key of the texture set that the material names.</param>
/// <param name="Index">Number of the picture in the set, from 0; null when the set is missing or empty, which only a faulty catalog has.</param>
/// <param name="Description">What the picture shows; null when unknown.</param>
public sealed record DatInspectPieceTexture(string Slot, string Material, string TextureSet, int? Index, string? Description);

/// <summary>An entry of a map table (boundary types, finishes, entity types), with its key resolved.</summary>
/// <param name="Id">Table index.</param>
/// <param name="KeyName">Key string.</param>
/// <param name="Entry">Entry as stored.</param>
public sealed record DatInspectTableEntry(int Id, string? KeyName, object Entry);

/// <summary>An entry of the theme catalog, short form.</summary>
/// <param name="Key">Path of the entry, as <c>catalog/entry</c> takes it.</param>
/// <param name="Name">Name of a theme; null for other entries.</param>
/// <param name="Kind">Kind of an asset or boundary type; null for other entries.</param>
/// <param name="Tags">Tags of an asset or material; null when it has none.</param>
public sealed record DatInspectCatalogItem(string Key, string? Name, string? Kind, IReadOnlyList<string>? Tags);

/// <summary>An entry of the theme catalog, or a part of one.</summary>
/// <param name="Key">Path it was found by.</param>
/// <param name="Entry">Entry in the library's catalog JSON format.</param>
public sealed record DatInspectCatalogEntry(string Key, JsonNode Entry);

/// <summary>An entry of the map's string table.</summary>
/// <param name="Id">String id (index).</param>
/// <param name="Value">String.</param>
public sealed record DatInspectString(int Id, string Value);

/// <summary>A cell.</summary>
/// <param name="Position">Cell coordinates.</param>
/// <param name="Fill">Fill.</param>
/// <param name="Shape">Shape.</param>
/// <param name="Material">Material (finish index).</param>
/// <param name="Feature">Feature id; 0 for none.</param>
/// <param name="Owner">Owning area id; 0 for none.</param>
/// <param name="Faces">Non-empty faces: its own −X, −Y, −Z faces, plus +X, +Y, +Z for a single-cell query; null when not asked.</param>
public sealed record DatInspectCell(
  LilPoint Position, EnCellFill Fill, EnCellShape Shape, int Material, int Feature, int Owner,
  IReadOnlyList<DatInspectFace>? Faces);

/// <summary>One cell with what it belongs to.</summary>
/// <param name="SpaceId">Space.</param>
/// <param name="Cell">Cell, with all six non-empty faces around it.</param>
/// <param name="OwnerArea">Owning area; null when none.</param>
/// <param name="Feature">Feature of a feature cell; null when none.</param>
/// <param name="SkyLight">Share of the sky's light that reaches the cell, 0 to 1; null when it can't be calculated.</param>
public sealed record DatInspectCellDetail(int SpaceId, DatInspectCell Cell, DatInspectArea? OwnerArea, LilFeature? Feature, float? SkyLight);

/// <summary>A face.</summary>
/// <param name="Side">Side of the queried cell: <c>-X</c>, <c>+X</c>, <c>-Y</c>, ...</param>
/// <param name="Cell">Owning cell (side B of the face).</param>
/// <param name="Axis">Face normal.</param>
/// <param name="BoundaryType">Boundary type index; 0 for none.</param>
/// <param name="FinishA">Finish on side A (the minus neighbor).</param>
/// <param name="FinishB">Finish on side B (the owning cell).</param>
/// <param name="Opening">Opening id; 0 for none.</param>
/// <param name="Dominant">Side whose theme decides the look, when a builder has set it; null when the general rule decides.</param>
public sealed record DatInspectFace(
  string Side, LilPoint Cell, EnDimension Axis, int BoundaryType, int FinishA, int FinishB, int Opening,
  EnFaceSide? Dominant);

/// <summary>Cells of a box.</summary>
/// <param name="SpaceId">Space.</param>
/// <param name="Box">Queried box.</param>
/// <param name="Matching">Number of cells that matched (non-empty, or all when empty cells were asked).</param>
/// <param name="Offset">Number of matching cells skipped.</param>
/// <param name="Truncated">Whether more matching cells follow the returned ones.</param>
/// <param name="Cells">Returned cells, in z, y, x order.</param>
public sealed record DatInspectCells(int SpaceId, LilBox Box, int Matching, int Offset, bool Truncated, IReadOnlyList<DatInspectCell> Cells);

/// <summary>A chunk of a space.</summary>
/// <param name="Key">Chunk key.</param>
/// <param name="Box">Cells of the chunk.</param>
/// <param name="Revision">Revision of its last change.</param>
public sealed record DatInspectChunk(LilPoint Key, LilBox Box, long Revision);

/// <summary>Inputs of the current or last run.</summary>
/// <param name="TextSeed">Seed text; null when the properties are unknown.</param>
/// <param name="Props">
/// Properties in the canonical LevelGen JSON format; null when they could not be written or the imported map holds none.
/// </param>
/// <param name="Config">Generated configuration in the canonical LevelGen JSON format; null when it could not be written.</param>
/// <param name="Error">Why props or config could not be written; null when both were.</param>
public sealed record DatInspectRunInputs(string? TextSeed, JsonNode? Props, JsonNode? Config, string? Error);

/// <summary>Pose of the main camera, in the Stride frame and in the LevelGen frame.</summary>
/// <param name="Position">Position, Stride frame (Y up, −Z forward); what machinima waypoints use.</param>
/// <param name="Rotation">Rotation quaternion <c>[x, y, z, w]</c>, Stride frame.</param>
/// <param name="YawPitchRollDegrees">Yaw, pitch and roll in degrees, as <c>MchWaypoint.FromYawPitchRoll</c> takes them.</param>
/// <param name="Forward">Viewing direction (unit), Stride frame.</param>
/// <param name="LevelPosition">Position in the LevelGen frame (Z up), comparable with map cells, entities and pieces.</param>
/// <param name="LevelForward">Viewing direction (unit) in the LevelGen frame.</param>
/// <param name="WaypointCode">Ready-to-paste JSON waypoint line for a machinima file (same as Ctrl+F12 in the editor).</param>
public sealed record DatInspectCamera(
  Stride.Core.Mathematics.Vector3 Position, Stride.Core.Mathematics.Quaternion Rotation,
  Stride.Core.Mathematics.Vector3 YawPitchRollDegrees, Stride.Core.Mathematics.Vector3 Forward,
  System.Numerics.Vector3 LevelPosition, System.Numerics.Vector3 LevelForward, string WaypointCode);

/// <summary>Places from which a map object can be seen.</summary>
/// <param name="Target">The object.</param>
/// <param name="Views">Views from different directions, best first; empty when it can't be seen from anywhere.</param>
/// <param name="HiddenBy">Without a view: what is in the way, over all places tried, most first. Otherwise null.</param>
public sealed record DatInspectCameraViews(
  DatInspectCameraTarget Target, IReadOnlyList<DatInspectCameraView> Views, IReadOnlyList<DatInspectHiding>? HiddenBy);

/// <summary>Object to look at.</summary>
/// <param name="Kind">Kind of the map object.</param>
/// <param name="Id">Id of the map object.</param>
/// <param name="Key">Asset key of what is drawn for it; null when nothing is, as for a plain hole.</param>
public sealed record DatInspectCameraTarget(string Kind, int Id, string? Key);

/// <summary>Camera pose that shows a map object, ready for the route <c>set-camera</c>.</summary>
/// <param name="Position">Position, LevelGen frame.</param>
/// <param name="Yaw">Yaw, degrees.</param>
/// <param name="Pitch">Pitch, degrees.</param>
/// <param name="Side">Side of the object that is seen; null when it has no front.</param>
/// <param name="Visible">Share of the sides toward the camera that is in the picture and not hidden, 0 to 1.</param>
/// <param name="PictureHeight">Height of the object as a share of the picture's.</param>
/// <param name="HiddenBy">What hides parts of it, most first; null for nothing.</param>
public sealed record DatInspectCameraView(
  System.Numerics.Vector3 Position, float Yaw, float Pitch, EnViewSide? Side, float Visible, float PictureHeight,
  IReadOnlyList<DatInspectHiding>? HiddenBy);

/// <summary>Something that hides a part of a map object.</summary>
/// <param name="Kind">Kind of the map object in the way; <c>pieces</c> for walls, floors and the like.</param>
/// <param name="Id">Its id; null for pieces.</param>
/// <param name="Key">Asset key.</param>
/// <param name="Share">Hidden share, 0 to 1.</param>
public sealed record DatInspectHiding(string Kind, int? Id, string? Key, float Share);

/// <summary>Result of an export.</summary>
/// <param name="Path">Written file.</param>
/// <param name="Bytes">File size.</param>
public sealed record DatInspectExport(string Path, long Bytes);

/// <summary>State reached by a command (see <see cref="InspectCommands"/>).</summary>
/// <param name="Status">Generation status when the answer was made.</param>
/// <param name="Settled">
/// Whether nothing is going on anymore: no run or loop, and the level on screen follows the status. False when the answer
/// did not wait, or the wait was too short.
/// </param>
/// <param name="FollowUp">What became of the follow-up; null when none was asked for.</param>
/// <param name="Log">Lines added to the editor's status log since the command.</param>
public sealed record DatInspectCommand(
  DatInspectStatus Status, bool Settled, DatInspectFollowUp? FollowUp, IReadOnlyList<LevelGenLogLine> Log);

/// <summary>Follow-up of a start.</summary>
/// <param name="Command">Command: <c>pause</c> or <c>stop</c>.</param>
/// <param name="Done">Whether it was given in time.</param>
/// <param name="Reason">Why it was not given; null when it was.</param>
public sealed record DatInspectFollowUp(string Command, bool Done, string? Reason);

/// <summary>Generation forms.</summary>
/// <param name="CanChange">Whether they can be changed; not during a run, also a paused one.</param>
/// <param name="Seed">Seed text; null when the box is blank.</param>
/// <param name="RandomSeed">Whether the box is blank, so that the seed comes from the current time.</param>
/// <param name="Difficulty">Difficulty.</param>
/// <param name="ManyThemes">Whether the map may use different themes.</param>
/// <param name="OverrideActive">Whether the configuration override is on. <paramref name="GraphBuilder"/> and what the map starts with count only then.</param>
/// <param name="GraphBuilder">Graph builder; <c>auto</c> when it is left to the library.</param>
/// <param name="Catalog">Id of the theme catalog.</param>
/// <param name="StartBuilder">Map builder the map starts with; <c>auto</c>, here and below, for what is left to the library or the first of the catalog.</param>
/// <param name="StartSize">Size in cells, as typed.</param>
/// <param name="StartTheme">Key of the theme.</param>
/// <param name="StartSubtheme">Key of the subtheme.</param>
/// <param name="StartZone">Key of the zone.</param>
/// <param name="StartTags">Tags, as typed.</param>
/// <param name="StartGraph">Whether the level graph decides about the map: <c>yes</c>, <c>no</c> or <c>auto</c>.</param>
/// <param name="Difficulties">Difficulties to choose from.</param>
/// <param name="GraphBuilders">Graph builders to choose from.</param>
/// <param name="Catalogs">Theme catalogs to choose from.</param>
/// <param name="StartBuilders">Map builders to choose from for the picked theme catalog.</param>
/// <param name="StartThemes">Themes to choose from.</param>
/// <param name="StartSubthemes">Subthemes of the picked theme to choose from.</param>
/// <param name="StartZones">Zones to choose from, those the picked theme and subtheme allow.</param>
/// <param name="StartGraphs">Values of <paramref name="StartGraph"/> to choose from.</param>
public sealed record DatInspectForms(
  bool CanChange, string? Seed, bool RandomSeed, int Difficulty, bool ManyThemes, bool OverrideActive, string GraphBuilder, string Catalog,
  string StartBuilder, string StartSize, string StartTheme, string StartSubtheme, string StartZone, string StartTags, string StartGraph,
  IReadOnlyList<DifficultyPreset> Difficulties, IReadOnlyList<string> GraphBuilders, IReadOnlyList<ThemeCatalogSource> Catalogs,
  IReadOnlyList<string> StartBuilders, IReadOnlyList<string> StartThemes, IReadOnlyList<string> StartSubthemes, IReadOnlyList<string> StartZones,
  IReadOnlyList<string> StartGraphs);

/// <summary>Result of clearing the status log.</summary>
/// <param name="Removed">Number of lines removed.</param>
public sealed record DatInspectLogCleared(int Removed);

/// <summary>What the 3D view shows.</summary>
/// <param name="DebugOverlay">Whether the debug overlay is shown.</param>
/// <param name="ChunkBorders">Whether the overlay has chunk borders.</param>
/// <param name="Areas">Whether the overlay has areas and their labels.</param>
/// <param name="Reservations">Whether the overlay has reservations.</param>
/// <param name="Collisions">Whether the overlay has the boxes entities collide by when things are placed, and their surfaces and holders.</param>
/// <param name="Pois">Whether the overlay has points of interest.</param>
/// <param name="Realizer">Realizer that draws the level.</param>
/// <param name="ScreenSpaceAo">Whether screen-space ambient occlusion is on.</param>
/// <param name="LensFlare">Whether bright things leave faint reflections across the image.</param>
/// <param name="NearLampShadowsFirst">Whether the lamps nearest to the camera get room for their shadows first.</param>
/// <param name="LightProfiles">Whether lamps shine as the light profiles in the theme catalog say, and through the pictures of their shades.</param>
/// <param name="SkyLightProbe">Whether the sky's light comes into rooms through windows and doors only.</param>
/// <param name="SceneLighting">Scene lighting.</param>
/// <param name="Height">Chosen height above which the level is hidden, or <c>all</c>; kept over levels that don't have it.</param>
/// <param name="HeightInEffect">Height above which this level is hidden, or <c>all</c> when nothing is.</param>
/// <param name="HeightRange">Heights to choose from besides <c>all</c>; null without a level.</param>
/// <param name="WearFromLevel">Whether <paramref name="Wear"/> and <paramref name="Corruption"/> are the level's own and follow each new one.</param>
/// <param name="Wear">How much natural ageing is shown, 0 to 1.</param>
/// <param name="Corruption">How much is shown of what should not be there, 0 to 1.</param>
/// <param name="CorruptionSet">What corruption looks like.</param>
/// <param name="CorruptionSets">Looks of corruption to choose from.</param>
/// <param name="DebugUv">Whether a test picture is shown instead of wear and corruption, and whose place it shows.</param>
/// <param name="WearUnevenness">How much both differ from place to place, 0 to 1.</param>
/// <param name="WearScaleWalls">Factor on the size of the patterns of both on walls, floors and the like.</param>
/// <param name="WearScaleModels">Factor on the size of the patterns of both on models.</param>
/// <param name="Realizers">Realizers to choose from: those that draw levels of <paramref name="Catalog"/>.</param>
/// <param name="Catalog">Id of the level's theme catalog, empty when it has none; without a level, the one picked in the forms.</param>
/// <param name="Problem">Why no level is shown, although there may be one; null when levels are shown.</param>
public sealed record DatInspectView(
  bool DebugOverlay, bool ChunkBorders, bool Areas, bool Reservations, bool Collisions, bool Pois, string Realizer,
  bool ScreenSpaceAo, bool LensFlare, bool NearLampShadowsFirst, bool LightProfiles, bool SkyLightProbe, EnSceneLighting SceneLighting, string Height, string HeightInEffect, DatInspectHeightRange? HeightRange,
  bool WearFromLevel, float Wear, float Corruption, string CorruptionSet, IReadOnlyList<string> CorruptionSets, EnDebugUv DebugUv,
  float WearUnevenness, float WearScaleWalls, float WearScaleModels,
  IReadOnlyList<string> Realizers, string Catalog, string? Problem);

/// <summary>Heights above which a level can be hidden, Z cell coordinates.</summary>
/// <param name="Min">Lowest: only the lowest cells stay.</param>
/// <param name="Max">Highest: only a ceiling or roof on top of the highest cells is hidden.</param>
public sealed record DatInspectHeightRange(int Min, int Max);

/// <summary>Options in effect.</summary>
/// <param name="MouseSensitivityX">Multiplier of the horizontal mouse-look speed.</param>
/// <param name="MouseSensitivityY">Multiplier of the vertical mouse-look speed.</param>
/// <param name="WindowMode">How the window is shown.</param>
/// <param name="Resolution">Size of the window in windowed mode, for example <c>1920x1080</c>.</param>
/// <param name="FpsCap">Highest frame rate; 0 for none.</param>
/// <param name="LimitOnDefocus">Whether the frame rate is kept low while another window has the focus.</param>
/// <param name="VSync">Whether each frame waits for the monitor.</param>
/// <param name="UiScale">Scale of the UI in percent; 0 follows Windows.</param>
/// <param name="Choices">Values to choose from.</param>
/// <param name="MonitorResolution">Size of the monitor the window is on, which a borderless window has; null when unknown.</param>
/// <param name="DisplayScale">Windows' display scale of that monitor (1.5 = 150 %).</param>
public sealed record DatInspectOptions(
  float MouseSensitivityX, float MouseSensitivityY, EnWindowMode WindowMode, string Resolution, int FpsCap, bool LimitOnDefocus,
  bool VSync, int UiScale, DatInspectOptionChoices Choices, string? MonitorResolution, float DisplayScale);

/// <summary>Values that options can have.</summary>
/// <param name="MouseSensitivity">Mouse sensitivities, both axes.</param>
/// <param name="WindowMode">Window modes.</param>
/// <param name="Resolution">Sizes that fit the monitor the window is on, and the one in effect.</param>
/// <param name="FpsCap">FPS caps; 0 for none.</param>
/// <param name="UiScale">UI scales in percent; 0 follows Windows.</param>
public sealed record DatInspectOptionChoices(
  DatInspectRange MouseSensitivity, IReadOnlyList<EnWindowMode> WindowMode, IReadOnlyList<string> Resolution, IReadOnlyList<int> FpsCap,
  IReadOnlyList<int> UiScale);

/// <summary>Numbers from a range.</summary>
/// <param name="Min">Lowest.</param>
/// <param name="Max">Highest.</param>
/// <param name="Step">Distance of two neighbors.</param>
public sealed record DatInspectRange(float Min, float Max, float Step);

/// <summary>Machinima animations and playback.</summary>
/// <param name="Folder">Folder of the animation files.</param>
/// <param name="Playing">Whether an animation plays.</param>
/// <param name="Selected">File name of the selected animation; null when none is selected.</param>
/// <param name="Animations">Animations as of the last scan of the folder: unusable files first, then by name.</param>
public sealed record DatInspectMachinima(
  string Folder, bool Playing, string? Selected, IReadOnlyList<DatInspectAnimation> Animations);

/// <summary>One machinima animation file. An unusable one has only a file name and an error.</summary>
/// <param name="File">File name.</param>
/// <param name="Error">Why the file is unusable; null when it is fine.</param>
/// <param name="Name">Name of the animation.</param>
/// <param name="Description">Description; null when it has none.</param>
/// <param name="Loop">Whether the motion repeats until it is stopped.</param>
/// <param name="MotionSeconds">Length of the motion, once through.</param>
/// <param name="PreRollSeconds">Hold before the motion.</param>
/// <param name="PostRollSeconds">Hold after the motion; not used when looping.</param>
/// <param name="Tracks">Number of tracks; each moves one object.</param>
/// <param name="Waypoints">Number of waypoints of all tracks.</param>
public sealed record DatInspectAnimation(
  string File, string? Error, string? Name = null, string? Description = null, bool? Loop = null, float? MotionSeconds = null,
  float? PreRollSeconds = null, float? PostRollSeconds = null, int? Tracks = null, int? Waypoints = null);

/// <summary>What a folder holds for the import and export of maps.</summary>
/// <param name="Folder">Full path of the folder.</param>
/// <param name="Parent">Full path of the folder above; null for a drive root.</param>
/// <param name="Entries">Subfolders, then map files (<see cref="DatInspectMapEntry"/>), each sorted by name.</param>
/// <param name="LastImported">
/// Full path of the map imported last, in any folder, which is loaded at the next start; null when there is none.
/// </param>
public sealed record DatInspectMapFiles(string Folder, string? Parent, DatInspectPage Entries, string? LastImported);

/// <summary>A subfolder or a map file.</summary>
/// <param name="Name">Name.</param>
/// <param name="IsFolder">Whether it is a folder.</param>
/// <param name="Path">Full path, as the import takes it.</param>
public sealed record DatInspectMapEntry(string Name, bool IsFolder, string Path);

/// <summary>What opens as one: a leaf of a door or window, or a moving part of an entity.</summary>
/// <param name="Opening">Id of the door or window in the map; null for a part of an entity.</param>
/// <param name="Entity">Id of the entity in the map; null for a leaf of a door or window.</param>
/// <param name="Leaf">Its number there, from 1.</param>
/// <param name="Openness">How far open it is now, 0 to 1.</param>
/// <param name="Target">How far open it will be when it comes to rest.</param>
/// <param name="OpenAngle">Angle from closed to fully open, degrees; the sign is the direction. Null when it only slides.</param>
/// <param name="Slide">How far it slides from closed to fully open, meters; null when it only turns.</param>
public sealed record DatInspectLeaf(int? Opening, int? Entity, int Leaf, float Openness, float Target, float? OpenAngle, float? Slide);

/// <summary>Answer to the request to open or close leaves.</summary>
/// <param name="Leaves">How many were told to.</param>
/// <param name="Open">How far open they will be.</param>
/// <param name="Seconds">After how many seconds they are there at the latest.</param>
public sealed record DatInspectLeavesSet(int Leaves, float Open, float Seconds);

/// <summary>The application itself.</summary>
/// <param name="Name">Name.</param>
/// <param name="Version">Version.</param>
/// <param name="Build">Kind of build.</param>
/// <param name="Fps">Frames drawn per second, measured once a second.</param>
/// <param name="FrameMilliseconds">Average time of a frame in the same second.</param>
/// <param name="WindowWidth">Width of the drawn area in pixels.</param>
/// <param name="WindowHeight">Height of the drawn area in pixels.</param>
/// <param name="Minimized">Whether the window is minimized; nothing is drawn then.</param>
/// <param name="Focused">Whether the window has the focus; without it an option may keep the frame rate low.</param>
/// <param name="UiScale">Scale of the UI in effect, in percent.</param>
public sealed record DatInspectApp(
  string Name, string Version, EnBuildType Build, float Fps, float FrameMilliseconds, int WindowWidth, int WindowHeight,
  bool Minimized, bool Focused, float UiScale);

/// <summary>Answer to the request to quit.</summary>
/// <param name="Quitting">Whether the editor closes now.</param>
public sealed record DatInspectQuit(bool Quitting);

/// <summary>
/// How the level information overlay shows the level graph. Positions are <c>[x, y]</c> in graph units: pixels at zoom 1, Y
/// down.
/// </summary>
/// <param name="Layout">Layout algorithm.</param>
/// <param name="Layouts">Layouts to choose from.</param>
/// <param name="EdgePull">How strongly edges pull their nodes together.</param>
/// <param name="MaxEdgePull">Strongest edge pull to choose; the weakest is 0.</param>
/// <param name="Selection">Selected node or edge; null when nothing is selected.</param>
/// <param name="Zoom">Zoom.</param>
/// <param name="MinZoom">Smallest zoom possible now.</param>
/// <param name="MaxZoom">Largest zoom possible.</param>
/// <param name="Center">Point of the graph in the middle of the drawing area.</param>
/// <param name="Fitted">Whether the view is as fitted to the whole graph, and not moved since; it follows the window size then.</param>
/// <param name="ViewSize">Size of the drawing area, in pixels of the UI.</param>
/// <param name="Min">Corner of the graph with the smallest coordinates.</param>
/// <param name="Max">Corner of the graph with the largest coordinates.</param>
/// <param name="Settled">Whether the nodes came to rest.</param>
/// <param name="Moved">The node that was moved, where it is now; null in other answers.</param>
/// <param name="Nodes">Where the nodes are (<see cref="DatInspectGraphViewNode"/>); null in answers to changes.</param>
public sealed record DatInspectGraphView(
  EnGraphLayoutBuilder Layout, IReadOnlyList<EnGraphLayoutBuilder> Layouts, float EdgePull, float MaxEdgePull,
  DatInspectGraphSelection? Selection, float Zoom, float MinZoom, float MaxZoom, Vector2 Center, bool Fitted, Vector2 ViewSize,
  Vector2 Min, Vector2 Max, bool Settled, DatInspectGraphViewNode? Moved, DatInspectPage? Nodes);

/// <summary>Selected element of the level graph.</summary>
/// <param name="Kind">Node or Edge.</param>
/// <param name="Id">GUID of the node or edge.</param>
public sealed record DatInspectGraphSelection(EnGraphVisHitKind Kind, string Id);

/// <summary>A node as drawn.</summary>
/// <param name="Id">GUID of the node.</param>
/// <param name="Position">Center.</param>
/// <param name="Radius">Radius.</param>
public sealed record DatInspectGraphViewNode(string Id, Vector2 Position, float Radius);
