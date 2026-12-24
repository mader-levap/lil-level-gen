using System;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Status;

/// <summary>
/// Reference to an object or grid location involved in a <see cref="LilIssue"/>, so tooling (e.g. the
/// editor) can highlight it. Immutable; compares by value.
/// </summary>
/// <remarks>
/// The fields used follow <see cref="Kind"/>, enforced by the constructor: graph kinds use only
/// <see cref="GraphId"/>; map object and table kinds only <see cref="MapId"/>;
/// <see cref="EnIssueSubjectKind.Cells"/> only <see cref="SpaceId"/> and <see cref="Box"/>;
/// <see cref="EnIssueSubjectKind.Faces"/> only <see cref="SpaceId"/> and <see cref="Rect"/>;
/// <see cref="EnIssueSubjectKind.Catalog"/> only <see cref="Key"/>. One cell is a 1×1×1 box and one face a 1×1 rect, so regions use the same fields. Prefer the factories.
/// </remarks>
public readonly record struct LilIssueSubject
{
  /// <summary>Create a subject, checking that only the fields of <paramref name="kind"/> are set.</summary>
  /// <param name="kind">What kind of object or location is referenced.</param>
  /// <param name="graphId">Id of a graph object (graph kinds only).</param>
  /// <param name="mapId">Id of a map object, or index of a table entry (map object and table kinds only).</param>
  /// <param name="spaceId">Space of a grid location (<see cref="EnIssueSubjectKind.Cells"/> and <see cref="EnIssueSubjectKind.Faces"/> only).</param>
  /// <param name="box">Cells (<see cref="EnIssueSubjectKind.Cells"/> only; required there).</param>
  /// <param name="rect">Faces (<see cref="EnIssueSubjectKind.Faces"/> only; required there).</param>
  /// <param name="key">Path of a catalog entry (<see cref="EnIssueSubjectKind.Catalog"/> only; required there, not empty).</param>
  /// <exception cref="ArgumentException">A field of another kind is set, a required field is missing, or the kind is undefined.</exception>
  public LilIssueSubject(
    EnIssueSubjectKind kind, Guid graphId = default, int mapId = 0, int spaceId = 0, LilBox? box = null, LilFaceRect? rect = null,
    string? key = null)
  {
    var shape = ShapeOf(kind);
    if (shape == SubjectShape.Undefined)
      throw new ArgumentException($"Undefined subject kind {kind}.", nameof(kind));
    if (shape != SubjectShape.Graph && graphId != Guid.Empty)
      throw new ArgumentException($"Subject kind {kind} does not use a graph id.", nameof(graphId));
    if (shape != SubjectShape.MapObject && mapId != 0)
      throw new ArgumentException($"Subject kind {kind} does not use a map id.", nameof(mapId));
    if (shape is not (SubjectShape.Cells or SubjectShape.Faces) && spaceId != 0)
      throw new ArgumentException($"Subject kind {kind} does not use a space id.", nameof(spaceId));
    if ((shape == SubjectShape.Cells) != box.HasValue)
      throw new ArgumentException($"Subject kind {kind} {(box.HasValue ? "does not use" : "requires")} a box.", nameof(box));
    if ((shape == SubjectShape.Faces) != rect.HasValue)
      throw new ArgumentException($"Subject kind {kind} {(rect.HasValue ? "does not use" : "requires")} a rect.", nameof(rect));
    if (shape == SubjectShape.CatalogEntry ? string.IsNullOrEmpty(key) : key is not null)
      throw new ArgumentException($"Subject kind {kind} {(shape == SubjectShape.CatalogEntry ? "requires" : "does not use")} a key.", nameof(key));

    Kind = kind;
    GraphId = graphId;
    MapId = mapId;
    SpaceId = spaceId;
    Box = box;
    Rect = rect;
    Key = key;
  }

  /// <summary>What kind of object or location is referenced.</summary>
  public EnIssueSubjectKind Kind { get; }

  /// <summary>Id of a graph object; <see cref="Guid.Empty"/> for map subjects.</summary>
  public Guid GraphId { get; }

  /// <summary>Id of a map object (piece: list index + 1) or index of a table entry; 0 for other kinds.</summary>
  public int MapId { get; }

  /// <summary>Space of a grid location; 0 for other kinds.</summary>
  public int SpaceId { get; }

  /// <summary>Cells of a <see cref="EnIssueSubjectKind.Cells"/> subject; <see langword="null"/> otherwise.</summary>
  public LilBox? Box { get; }

  /// <summary>Faces of a <see cref="EnIssueSubjectKind.Faces"/> subject; <see langword="null"/> otherwise.</summary>
  public LilFaceRect? Rect { get; }

  /// <summary>
  /// Path of a <see cref="EnIssueSubjectKind.Catalog"/> subject, parts separated by slashes: the table or theme, then the
  /// entry (<c>assets/home.tv.crt</c>, <c>home/zones/bathroom</c>); <see langword="null"/> otherwise.
  /// </summary>
  public string? Key { get; }

  #region Graph factories

  /// <summary>Creates a subject pointing at a graph node.</summary>
  /// <param name="id">Node id.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Node(Guid id) => new(EnIssueSubjectKind.Node, graphId: id);

  /// <summary>Creates a subject pointing at a graph edge.</summary>
  /// <param name="id">Edge id.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Edge(Guid id) => new(EnIssueSubjectKind.Edge, graphId: id);

  /// <summary>Creates a subject pointing at a graph POI.</summary>
  /// <param name="id">POI id.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Poi(Guid id) => new(EnIssueSubjectKind.Poi, graphId: id);

  #endregion

  #region Map factories

  /// <summary>Creates a subject pointing at a map space.</summary>
  /// <param name="id">Space id.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Space(int id) => new(EnIssueSubjectKind.Space, mapId: id);

  /// <summary>Creates a subject pointing at a map area.</summary>
  /// <param name="id">Area id.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Area(int id) => new(EnIssueSubjectKind.Area, mapId: id);

  /// <summary>Creates a subject pointing at an opening.</summary>
  /// <param name="id">Opening id.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Opening(int id) => new(EnIssueSubjectKind.Opening, mapId: id);

  /// <summary>Creates a subject pointing at a feature.</summary>
  /// <param name="id">Feature id.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Feature(int id) => new(EnIssueSubjectKind.Feature, mapId: id);

  /// <summary>Creates a subject pointing at a passage.</summary>
  /// <param name="id">Passage id.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Passage(int id) => new(EnIssueSubjectKind.Passage, mapId: id);

  /// <summary>Creates a subject pointing at a portal.</summary>
  /// <param name="id">Portal id.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Portal(int id) => new(EnIssueSubjectKind.Portal, mapId: id);

  /// <summary>Creates a subject pointing at an entity.</summary>
  /// <param name="id">Entity id.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Entity(int id) => new(EnIssueSubjectKind.Entity, mapId: id);

  /// <summary>Creates a subject pointing at an object link.</summary>
  /// <param name="id">Object link id.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject ObjectLink(int id) => new(EnIssueSubjectKind.ObjectLink, mapId: id);

  /// <summary>Creates a subject pointing at a realization piece (pieces have no id).</summary>
  /// <param name="listIndex">Index of the piece in the map's piece list.</param>
  /// <returns>The subject, with <see cref="MapId"/> = <paramref name="listIndex"/> + 1.</returns>
  public static LilIssueSubject Piece(int listIndex) => new(EnIssueSubjectKind.Piece, mapId: listIndex + 1);

  /// <summary>Creates a subject pointing at a boundary type table entry.</summary>
  /// <param name="index">Table index.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject BoundaryType(int index) => new(EnIssueSubjectKind.BoundaryType, mapId: index);

  /// <summary>Creates a subject pointing at a finish table entry.</summary>
  /// <param name="index">Table index.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Finish(int index) => new(EnIssueSubjectKind.Finish, mapId: index);

  /// <summary>Creates a subject pointing at an entity type table entry.</summary>
  /// <param name="index">Table index.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject EntityType(int index) => new(EnIssueSubjectKind.EntityType, mapId: index);

  /// <summary>Creates a subject pointing at a string table entry.</summary>
  /// <param name="index">String index.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject String(int index) => new(EnIssueSubjectKind.String, mapId: index);

  /// <summary>Creates a subject pointing at one cell.</summary>
  /// <param name="spaceId">Space id.</param>
  /// <param name="cell">Cell coordinates.</param>
  /// <returns>A <see cref="EnIssueSubjectKind.Cells"/> subject with a 1×1×1 box.</returns>
  public static LilIssueSubject Cell(int spaceId, LilPoint cell) => Cells(spaceId, LilBox.FromCell(cell));

  /// <summary>Creates a subject pointing at a box of cells.</summary>
  /// <param name="spaceId">Space id.</param>
  /// <param name="box">The cells.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Cells(int spaceId, LilBox box) => new(EnIssueSubjectKind.Cells, spaceId: spaceId, box: box);

  /// <summary>Creates a subject pointing at one face.</summary>
  /// <param name="spaceId">Space id.</param>
  /// <param name="face">The face.</param>
  /// <returns>A <see cref="EnIssueSubjectKind.Faces"/> subject with a 1×1 rect.</returns>
  /// <exception cref="ArgumentOutOfRangeException">The face's axis is not a defined value.</exception>
  public static LilIssueSubject Face(int spaceId, LilFaceRef face) => Faces(spaceId, LilFaceRect.FromFace(face));

  /// <summary>Creates a subject pointing at a rectangle of faces.</summary>
  /// <param name="spaceId">Space id.</param>
  /// <param name="rect">The faces.</param>
  /// <returns>The subject.</returns>
  public static LilIssueSubject Faces(int spaceId, LilFaceRect rect) => new(EnIssueSubjectKind.Faces, spaceId: spaceId, rect: rect);

  #endregion

  #region Catalog factories

  /// <summary>Creates a subject pointing at an entry of a theme catalog.</summary>
  /// <param name="key">Path of the entry (see <see cref="Key"/>); not empty.</param>
  /// <returns>The subject.</returns>
  /// <exception cref="ArgumentException"><paramref name="key"/> is null or empty.</exception>
  public static LilIssueSubject Catalog(string key) => new(EnIssueSubjectKind.Catalog, key: key);

  #endregion

  /// <summary>Which fields a kind uses.</summary>
  private enum SubjectShape : byte
  {
    /// <summary>Undefined kind.</summary>
    Undefined,
    /// <summary>Graph kinds: graph id only.</summary>
    Graph,
    /// <summary>Map object and table kinds: map id only.</summary>
    MapObject,
    /// <summary>Cells: space id and box.</summary>
    Cells,
    /// <summary>Faces: space id and rect.</summary>
    Faces,
    /// <summary>Catalog entries: key only.</summary>
    CatalogEntry,
  }

  /// <summary>Field shape of a kind; map object and table kinds share <see cref="SubjectShape.MapObject"/>.</summary>
  private static SubjectShape ShapeOf(EnIssueSubjectKind kind)
  {
    return kind switch
    {
      EnIssueSubjectKind.Node or EnIssueSubjectKind.Edge or EnIssueSubjectKind.Poi => SubjectShape.Graph,
      >= EnIssueSubjectKind.Space and <= EnIssueSubjectKind.String or EnIssueSubjectKind.EntityType or EnIssueSubjectKind.ObjectLink => SubjectShape.MapObject,
      EnIssueSubjectKind.Cells => SubjectShape.Cells,
      EnIssueSubjectKind.Faces => SubjectShape.Faces,
      EnIssueSubjectKind.Catalog => SubjectShape.CatalogEntry,
      _ => SubjectShape.Undefined,
    };
  }
}
