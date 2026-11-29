using System;

namespace LostInLimbo.LevelGen.Data.Status;

/// <summary>
/// Reference to an object involved in a <see cref="LilIssue"/>, so tooling (e.g. the editor) can
/// highlight it.
/// </summary>
/// <param name="Kind">What kind of object is referenced.</param>
/// <param name="GraphId">Id of a graph object; <see cref="Guid.Empty"/> for map subjects.</param>
/// <param name="MapId">Id of a map object (map objects use int ids); 0 for graph subjects.</param>
public readonly record struct LilIssueSubject(EnIssueSubjectKind Kind, Guid GraphId, int MapId)
{
  /// <summary>Creates a subject pointing at a graph node.</summary>
  /// <param name="id">Node id.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Node(Guid id) => new(EnIssueSubjectKind.Node, id, 0);

  /// <summary>Creates a subject pointing at a graph edge.</summary>
  /// <param name="id">Edge id.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Edge(Guid id) => new(EnIssueSubjectKind.Edge, id, 0);

  /// <summary>Creates a subject pointing at a graph POI.</summary>
  /// <param name="id">POI id.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Poi(Guid id) => new(EnIssueSubjectKind.Poi, id, 0);
}
