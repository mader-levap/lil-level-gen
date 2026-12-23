using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Data.Result.Graph;

/// <summary>
/// <para>Abstract representation of the level. Contains the level design: nodes are places and edges are
/// passages between places.
/// </para>
/// <para>The map generator translates the abstract graph into an actual level.</para>
/// </summary>
/// <remarks>
/// <para>Nodes:</para>
/// <list type="bullet">
/// <item>Represent places. Note "places" is deliberately vague; it can be a small room or multiple large areas.</item>
/// <item>The player has access to everything within a given place.</item>
/// <item>A place can contain zero, one or many POIs (Points of Interest). It can be <c>start</c>, <c>exit</c>, <c>goal</c>, <c>solution</c> and more.</item>
/// <item>Example of a <c>solution</c>: a key/button/lever used to open a door.</item>
/// </list>
/// <para>Edges (the generator also calls them relationships):</para>
/// <list type="bullet">
/// <item>Represent passages between places. It can be a single door, wide archway or the entire width of an open level.</item>
/// <item>A passage can be open or conditional.</item>
/// <item>A passage can be bidirectional (most common case) or one-way.</item>
/// <item>Example of a <c>condition</c>: a door that requires a key.</item>
/// </list>
/// <para>
/// The algorithm that generates the graph needs to ensure the graph is possible to solve: for example,
/// the key (<c>solution</c>) is always before the door that requires it (<c>condition</c>). No softlock.
/// </para>
/// <para>
/// Mutable plain data: the generator builds the graph in place by appending nodes and edges and by
/// filling the collections of nodes and edges. Consumers receive a private deep copy (see
/// <see cref="Api.LevelGenSession.World"/>), so their changes never reach the generator or other
/// consumers. To detach a graph built or edited by a consumer, copy its owning world with
/// <see cref="WorldCopy.Copy"/>.
/// Iteration order of these lists is not significant; consumers must sort explicitly before using
/// order in generation logic.
/// </para>
/// </remarks>
public sealed record LilGraph
{
  /// <summary>All nodes (places) of this level graph. May be empty before graph generation runs.</summary>
  public List<LilNode> Nodes { get; set; } = new();

  /// <summary>
  /// All edges (passages) of this level graph. May be empty before graph generation runs.
  /// Every <see cref="LilEdge.From"/> and <see cref="LilEdge.To"/> must reference an
  /// existing node in <see cref="Nodes"/> (enforced by
  /// <see cref="Api.Graph.LevelGraphValidation"/>).
  /// </summary>
  public List<LilEdge> Edges { get; set; } = new();
}
