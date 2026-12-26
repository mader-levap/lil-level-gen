using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Status;

/// <summary>
/// Tests <see cref="LilIssueSubject"/>: the factories and the per-kind shape enforced by the constructor.
/// </summary>
public sealed class LilIssueSubjectTests
{
  /// <summary>A graph id.</summary>
  private static readonly Guid SomeId = new(7, 0, 0, new byte[8]);

  /// <summary>A cell box at mixed-sign coordinates.</summary>
  private static readonly LilBox SomeBox = new(new LilPoint(-1, 2, 3), new LilPoint(2, 2, 1));

  /// <summary>A wall rect.</summary>
  private static readonly LilFaceRect SomeRect = new(EnDimension.X, 4, -2, 0, 3, 2);

  #region Factories

  [Fact]
  public void GraphFactories_SetOnlyKindAndGraphId()
  {
    // Act/Assert: Each factory sets its kind and graph id; map fields stay default.
    AssertGraphId(LilIssueSubject.Node(SomeId), EnIssueSubjectKind.Node);
    AssertGraphId(LilIssueSubject.Edge(SomeId), EnIssueSubjectKind.Edge);
    AssertGraphId(LilIssueSubject.Poi(SomeId), EnIssueSubjectKind.Poi);
  }

  [Fact]
  public void MapObjectAndTableFactories_SetOnlyKindAndMapId()
  {
    // Act/Assert: Each factory sets its kind and map id (a piece's is its list index + 1); other fields stay default.
    AssertMapId(LilIssueSubject.Space(1), EnIssueSubjectKind.Space, 1);
    AssertMapId(LilIssueSubject.Area(2), EnIssueSubjectKind.Area, 2);
    AssertMapId(LilIssueSubject.Opening(3), EnIssueSubjectKind.Opening, 3);
    AssertMapId(LilIssueSubject.Feature(4), EnIssueSubjectKind.Feature, 4);
    AssertMapId(LilIssueSubject.Passage(5), EnIssueSubjectKind.Passage, 5);
    AssertMapId(LilIssueSubject.Portal(6), EnIssueSubjectKind.Portal, 6);
    AssertMapId(LilIssueSubject.Entity(7), EnIssueSubjectKind.Entity, 7);
    AssertMapId(LilIssueSubject.Piece(0), EnIssueSubjectKind.Piece, 1);
    AssertMapId(LilIssueSubject.BoundaryType(0), EnIssueSubjectKind.BoundaryType, 0);
    AssertMapId(LilIssueSubject.Finish(8), EnIssueSubjectKind.Finish, 8);
    AssertMapId(LilIssueSubject.EntityType(10), EnIssueSubjectKind.EntityType, 10);
    AssertMapId(LilIssueSubject.ObjectLink(11), EnIssueSubjectKind.ObjectLink, 11);
    AssertMapId(LilIssueSubject.String(9), EnIssueSubjectKind.String, 9);
  }

  [Fact]
  public void LocationFactories_SetSpaceAndRegion()
  {
    // Act: Cell, box, face and rect subjects.
    var cell = LilIssueSubject.Cell(2, new LilPoint(-1, 2, 3));
    var cells = LilIssueSubject.Cells(2, SomeBox);
    var face = LilIssueSubject.Face(3, new LilFaceRef(new LilPoint(4, -2, 0), EnDimension.X));
    var faces = LilIssueSubject.Faces(3, SomeRect);

    // Assert: One cell is a unit box, one face a unit rect; no ids.
    Assert.Equal((EnIssueSubjectKind.Cells, 2, (LilBox?)LilBox.FromCell(new LilPoint(-1, 2, 3))), (cell.Kind, cell.SpaceId, cell.Box));
    Assert.Equal((EnIssueSubjectKind.Cells, 2, (LilBox?)SomeBox, (LilFaceRect?)null), (cells.Kind, cells.SpaceId, cells.Box, cells.Rect));
    Assert.Equal((EnIssueSubjectKind.Faces, 3, (LilFaceRect?)new LilFaceRect(EnDimension.X, 4, -2, 0, 1, 1)), (face.Kind, face.SpaceId, face.Rect));
    Assert.Equal((EnIssueSubjectKind.Faces, 3, (LilFaceRect?)SomeRect, (LilBox?)null), (faces.Kind, faces.SpaceId, faces.Rect, faces.Box));
    Assert.Equal((0, Guid.Empty), (cells.MapId, cells.GraphId));
  }

  [Fact]
  public void CatalogFactory_SetsOnlyKindAndKey()
  {
    // Act: A subject for a catalog entry.
    var subject = LilIssueSubject.Catalog("home/zones/bathroom");

    // Assert: Its path and nothing else; other kinds have no path.
    Assert.Equal((EnIssueSubjectKind.Catalog, "home/zones/bathroom"), (subject.Kind, subject.Key));
    Assert.Equal((Guid.Empty, 0, 0, (LilBox?)null, (LilFaceRect?)null), (subject.GraphId, subject.MapId, subject.SpaceId, subject.Box, subject.Rect));
    Assert.Null(LilIssueSubject.Area(1).Key);
  }

  #endregion

  #region Shape

  [Fact]
  public void Constructor_FieldOfAnotherKind_Throws()
  {
    // Act/Assert: Each wrong field is rejected, naming it.
    AssertRejected("mapId", () => new LilIssueSubject(EnIssueSubjectKind.Node, SomeId, mapId: 1));
    AssertRejected("graphId", () => new LilIssueSubject(EnIssueSubjectKind.Area, SomeId, mapId: 1));
    AssertRejected("spaceId", () => new LilIssueSubject(EnIssueSubjectKind.Area, mapId: 1, spaceId: 1));
    AssertRejected("box", () => new LilIssueSubject(EnIssueSubjectKind.Opening, mapId: 1, box: SomeBox));
    AssertRejected("rect", () => new LilIssueSubject(EnIssueSubjectKind.Cells, spaceId: 1, box: SomeBox, rect: SomeRect));
    AssertRejected("box", () => new LilIssueSubject(EnIssueSubjectKind.Faces, spaceId: 1, box: SomeBox, rect: SomeRect));
    AssertRejected("mapId", () => new LilIssueSubject(EnIssueSubjectKind.Cells, mapId: 1, spaceId: 1, box: SomeBox));
    AssertRejected("key", () => new LilIssueSubject(EnIssueSubjectKind.Area, mapId: 1, key: "home"));
    AssertRejected("mapId", () => new LilIssueSubject(EnIssueSubjectKind.Catalog, mapId: 1, key: "home"));
  }

  [Fact]
  public void Constructor_MissingRegion_Throws()
  {
    // Act/Assert: Cells need a box, faces a rect.
    AssertRejected("box", () => new LilIssueSubject(EnIssueSubjectKind.Cells, spaceId: 1));
    AssertRejected("rect", () => new LilIssueSubject(EnIssueSubjectKind.Faces, spaceId: 1));
  }

  [Fact]
  public void Constructor_WrongShape_SaysWhetherTheFieldIsMissingOrUnused()
  {
    // Act/Assert: The message tells what to do about the field.
    AssertMessage("requires a box", () => new LilIssueSubject(EnIssueSubjectKind.Cells, spaceId: 1));
    AssertMessage("does not use a box", () => new LilIssueSubject(EnIssueSubjectKind.Opening, mapId: 1, box: SomeBox));
    AssertMessage("requires a rect", () => new LilIssueSubject(EnIssueSubjectKind.Faces, spaceId: 1));
    AssertMessage("does not use a rect", () => new LilIssueSubject(EnIssueSubjectKind.Opening, mapId: 1, rect: SomeRect));
    AssertMessage("requires a key", () => new LilIssueSubject(EnIssueSubjectKind.Catalog));
    AssertMessage("does not use a key", () => new LilIssueSubject(EnIssueSubjectKind.Area, mapId: 1, key: "home"));

    static void AssertMessage(string expected, Func<LilIssueSubject> create) =>
      Assert.Contains(expected, Assert.Throws<ArgumentException>(() => { create(); }).Message);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  public void Constructor_CatalogWithoutKey_Throws(string? key)
  {
    // Act/Assert: A catalog entry needs its path.
    AssertRejected("key", () => new LilIssueSubject(EnIssueSubjectKind.Catalog, key: key));
  }

  [Theory]
  [InlineData(0)]
  [InlineData(20)]
  [InlineData(255)]
  public void Constructor_UndefinedKind_Throws(byte kind)
  {
    // Act/Assert: Kinds outside the enum are rejected.
    AssertRejected("kind", () => new LilIssueSubject((EnIssueSubjectKind)kind));
  }

  [Fact]
  public void Subjects_CompareByValue()
  {
    // Act/Assert: Same fields are equal; a different region is not.
    Assert.Equal(LilIssueSubject.Cells(1, SomeBox), LilIssueSubject.Cells(1, SomeBox));
    Assert.NotEqual(LilIssueSubject.Cells(1, SomeBox), LilIssueSubject.Cell(1, SomeBox.Min));
    Assert.NotEqual(LilIssueSubject.Area(1), LilIssueSubject.Space(1));
  }

  #endregion

  /// <summary>Asserts a graph subject that names <see cref="SomeId"/>.</summary>
  private static void AssertGraphId(LilIssueSubject subject, EnIssueSubjectKind kind)
  {
    Assert.Equal(kind, subject.Kind);
    Assert.Equal(SomeId, subject.GraphId);
    Assert.Equal(0, subject.MapId);
    Assert.Equal(0, subject.SpaceId);
    Assert.Null(subject.Box);
    Assert.Null(subject.Rect);
  }

  /// <summary>Asserts a map object or table subject.</summary>
  private static void AssertMapId(LilIssueSubject subject, EnIssueSubjectKind kind, int mapId)
  {
    Assert.Equal(kind, subject.Kind);
    Assert.Equal(mapId, subject.MapId);
    Assert.Equal(Guid.Empty, subject.GraphId);
    Assert.Equal(0, subject.SpaceId);
    Assert.Null(subject.Box);
    Assert.Null(subject.Rect);
  }

  /// <summary>Asserts the constructor throws <see cref="ArgumentException"/> naming <paramref name="paramName"/>.</summary>
  private static void AssertRejected(string paramName, Func<LilIssueSubject> create)
  {
    Assert.Throws<ArgumentException>(paramName, () => create());
  }
}
