namespace LostInLimbo.LevelGen.Data.Status;

/// <summary>
/// Kind of object a <see cref="LilIssueSubject"/> points at.
/// </summary>
/// <remarks>
/// Graph kinds use <see cref="LilIssueSubject.GraphId"/>. Map kinds (space, area, opening, cell, ...)
/// will use <see cref="LilIssueSubject.MapId"/> and are added together with the map checks.
/// There is deliberately no value 0, so a <see langword="default"/> kind is detectably invalid.
/// </remarks>
public enum EnIssueSubjectKind : byte
{
  /// <summary>A graph node (<see cref="Result.Graph.LilNode"/>).</summary>
  Node = 1,
  /// <summary>A graph edge (<see cref="Result.Graph.LilEdge"/>).</summary>
  Edge = 2,
  /// <summary>A graph POI (<see cref="Result.Graph.LilPoi"/>).</summary>
  Poi = 3,
}
