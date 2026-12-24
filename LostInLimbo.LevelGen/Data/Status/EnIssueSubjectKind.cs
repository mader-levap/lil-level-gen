namespace LostInLimbo.LevelGen.Data.Status;

/// <summary>
/// Kind of object or location a <see cref="LilIssueSubject"/> points at.
/// </summary>
/// <remarks>
/// Graph kinds use <see cref="LilIssueSubject.GraphId"/>; map object and table kinds use
/// <see cref="LilIssueSubject.MapId"/>; <see cref="Cells"/> and <see cref="Faces"/> use
/// <see cref="LilIssueSubject.SpaceId"/> with <see cref="LilIssueSubject.Box"/> or
/// <see cref="LilIssueSubject.Rect"/>; <see cref="Catalog"/> uses <see cref="LilIssueSubject.Key"/>. There is deliberately no value 0, so a <see langword="default"/>
/// kind is detectably invalid.
/// </remarks>
public enum EnIssueSubjectKind : byte
{
  /// <summary>A graph node (<see cref="Result.Graph.LilNode"/>).</summary>
  Node = 1,
  /// <summary>A graph edge (<see cref="Result.Graph.LilEdge"/>).</summary>
  Edge = 2,
  /// <summary>A graph POI (<see cref="Result.Graph.LilPoi"/>).</summary>
  Poi = 3,
  /// <summary>A map space; <c>MapId</c> is its id.</summary>
  Space = 4,
  /// <summary>A map area; <c>MapId</c> is its id.</summary>
  Area = 5,
  /// <summary>An opening; <c>MapId</c> is its id.</summary>
  Opening = 6,
  /// <summary>A feature; <c>MapId</c> is its id.</summary>
  Feature = 7,
  /// <summary>A passage; <c>MapId</c> is its id.</summary>
  Passage = 8,
  /// <summary>A portal; <c>MapId</c> is its id.</summary>
  Portal = 9,
  /// <summary>An entity; <c>MapId</c> is its id.</summary>
  Entity = 10,
  /// <summary>A realization piece; <c>MapId</c> is its list index + 1 (pieces have no id).</summary>
  Piece = 11,
  /// <summary>A boundary type table entry; <c>MapId</c> is its index.</summary>
  BoundaryType = 12,
  /// <summary>A finish table entry; <c>MapId</c> is its index.</summary>
  Finish = 13,
  /// <summary>A string table entry; <c>MapId</c> is its index.</summary>
  String = 14,
  /// <summary>A box of cells in one space (<c>SpaceId</c> + <c>Box</c>).</summary>
  Cells = 15,
  /// <summary>A rectangle of faces in one space (<c>SpaceId</c> + <c>Rect</c>).</summary>
  Faces = 16,
  /// <summary>An entity type table entry; <c>MapId</c> is its index.</summary>
  EntityType = 17,
  /// <summary>An object link; <c>MapId</c> is its id.</summary>
  ObjectLink = 18,
  /// <summary>An entry of a theme catalog; <c>Key</c> is its path, e.g. <c>assets/home.tv.crt</c> or <c>home/zones/bathroom</c>.</summary>
  Catalog = 19,
}
