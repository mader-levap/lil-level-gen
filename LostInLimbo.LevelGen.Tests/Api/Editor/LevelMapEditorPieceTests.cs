using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of pieces in <see cref="LevelMapEditor"/>: <see cref="LevelMapEditor.AddPiece(LilPieceSpec)"/>,
/// <see cref="LevelMapEditor.ClearPieces"/>, <see cref="LevelMapEditor.RemovePieces"/>,
/// <see cref="LevelMapEditor.MarkRealized"/> and the stale chunks after <see cref="LilMap.RealizedRevision"/>.
/// </summary>
public sealed class LevelMapEditorPieceTests
{
  #region Helpers

  /// <summary>World seed of the test editors.</summary>
  private const long Seed = 1;

  /// <summary>
  /// Spaces 1 and 2; area 1 owning cells (0..1, 0..1, 0) of space 1; marker entity 1 (claims nothing) in cell (0, 0, 0).
  /// Not realized.
  /// </summary>
  private static LevelMapEditor NewEditor()
  {
    var editor = new LevelMapEditor(new LilMap(), Seed);
    editor.AddSpace();
    editor.AddSpace();
    var area = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["s.room"] });
    editor.FillOwners(1, new LilBox(new LilPoint(0, 0, 0), new LilPoint(2, 2, 1)), area);
    var marker = editor.AddEntityType(new LilEntityTypeSpec { Key = "marker" });
    editor.AddEntity(new LilEntitySpec
    {
      Kind = EnEntityKind.Marker, Type = marker, SpaceId = 1, Anchor = new LilPoint(0, 0, 0), Position = new Vector3(0.5f, 0.5f, 0.5f),
    });
    return editor;
  }

  /// <summary>A valid piece sourced from entity 1.</summary>
  private static readonly LilPieceSpec ValidPiece = new()
  {
    Key = "debug.ent.marker", SpaceId = 1, Position = new Vector3(0.5f, 0.5f, 0.5f), Source = new LilPieceSource(EnPieceSource.Entity, null, null, 1),
  };

  /// <summary>A 1 × 1 face rect on the floor plane.</summary>
  private static readonly LilFaceRect FloorRect = new(EnDimension.Z, 0, 0, 0, 1, 1);

  #endregion

  /// <summary>AddPiece: accepted and rejected input.</summary>
  public sealed class AddPieceTests
  {
    [Fact]
    public void AddPiece_Valid_AppendsWithInternedKeyAndReturnsIndex()
    {
      // Arrange: An editor with no pieces.
      var editor = NewEditor();

      // Act: Add two pieces.
      var first = editor.AddPiece(ValidPiece);
      var finish = editor.AddFinish("paint");
      var second = editor.AddPiece(ValidPiece with
      {
        Variant = 3, Scale = new Vector3(1, 1, 2), Source = new LilPieceSource(EnPieceSource.Faces, null, FloorRect, 0),
        Materials = new LilPieceMaterials(finish, 0, finish), ColorSeed = -5,
      });

      // Assert: Indices 0 and 1, key interned, fields kept.
      Assert.True((first, second) == (0, 1), $"Indices: {first}, {second}.");
      var piece = editor.Map.Pieces[1];
      Assert.True(editor.Map.Strings[piece.AssetKey] == "debug.ent.marker", "The key should be interned.");
      Assert.True(piece.Variant == 3 && piece.Scale == new Vector3(1, 1, 2) && piece.Source.Rect == FloorRect
        && piece.Materials == new LilPieceMaterials(finish, 0, finish) && piece.ColorSeed == -5, $"Piece: {piece}.");
    }

    /// <summary>Names of the bad-input cases; <see cref="Bad"/> builds each spec.</summary>
    public static TheoryData<string> BadInputs => new()
    {
      "empty key", "negative variant", "infinite position", "position out of limits", "not unit rotation", "zero X scale", "zero Y scale", "zero Z scale",
      "NaN scale", "faces without rect", "cells with rect", "entity with box", "none with id", "bad box", "removed space",
      "missing space", "missing entity", "finish X out of range", "finish Y out of range", "finish Z out of range",
      "undefined hidden side", "hidden side of an entity", "undefined source kind", "bad rect", "finish one past the table",
    };

    /// <summary>The spec for a bad-input case.</summary>
    private static LilPieceSpec Bad(string name) => name switch
    {
      "empty key" => ValidPiece with { Key = "" },
      "negative variant" => ValidPiece with { Variant = -1 },
      "infinite position" => ValidPiece with { Position = new Vector3(float.PositiveInfinity, 0, 0) },
      "position out of limits" => ValidPiece with { Position = new Vector3(1e9f, 0, 0) },
      "not unit rotation" => ValidPiece with { Rotation = new Quaternion(0, 0, 0, 2) },
      "zero X scale" => ValidPiece with { Scale = new Vector3(0, 1, 1) },
      "zero Y scale" => ValidPiece with { Scale = new Vector3(1, 0, 1) },
      "zero Z scale" => ValidPiece with { Scale = new Vector3(1, 1, 0) },
      "undefined source kind" => ValidPiece with { Source = new LilPieceSource((EnPieceSource)50, null, null, 0) },
      "bad rect" => ValidPiece with { Source = new LilPieceSource(EnPieceSource.Faces, null, FloorRect with { SizeU = 0 }, 0) },
      "finish one past the table" => ValidPiece with { Materials = new LilPieceMaterials(1, 0, 0) },
      "NaN scale" => ValidPiece with { Scale = new Vector3(float.NaN, 1, 1) },
      "faces without rect" => ValidPiece with { Source = new LilPieceSource(EnPieceSource.Faces, null, null, 0) },
      "cells with rect" =>
      ValidPiece with { Source = new LilPieceSource(EnPieceSource.Cells, new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 1)), FloorRect, 0) },
      "entity with box" =>
      ValidPiece with { Source = new LilPieceSource(EnPieceSource.Entity, new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 1)), null, 1) },
      "none with id" => ValidPiece with { Source = new LilPieceSource(EnPieceSource.None, null, null, 1) },
      "bad box" => ValidPiece with { Source = new LilPieceSource(EnPieceSource.Cells, new LilBox(new LilPoint(0, 0, 0), new LilPoint(0, 1, 1)), null, 0) },
      "removed space" => ValidPiece with { SpaceId = 3, Source = new LilPieceSource(EnPieceSource.Faces, null, FloorRect, 0) },
      "missing space" => ValidPiece with { SpaceId = 9 },
      "missing entity" => ValidPiece with { Source = new LilPieceSource(EnPieceSource.Entity, null, null, 7) },
      "finish X out of range" => ValidPiece with { Materials = new LilPieceMaterials(9, 0, 0) },
      "finish Y out of range" => ValidPiece with { Materials = new LilPieceMaterials(0, 9, 0) },
      "finish Z out of range" => ValidPiece with { Materials = new LilPieceMaterials(0, 0, 9) },
      "undefined hidden side" => ValidPiece with { Source = new LilPieceSource(EnPieceSource.Faces, null, FloorRect, 0), HiddenSides = (EnPieceSides)64 },
      "hidden side of an entity" => ValidPiece with { HiddenSides = EnPieceSides.MaxZ },
      _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown case."),
    };

    [Theory]
    [MemberData(nameof(BadInputs))]
    public void AddPiece_BadInput_IsRejectedAndChangesNothing(string name)
    {
      // Arrange: An editor with a third, removed space.
      var editor = NewEditor();
      editor.RemoveSpace(editor.AddSpace());

      // Act/Assert: Refused with ArgumentException; the map is unchanged.
      var exception = EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPiece(Bad(name)));
      Assert.True(exception.ParamName == "spec", $"{name}: parameter {exception.ParamName}.");
    }

    [Theory]
    [MemberData(nameof(BrokenTexts.Names), MemberType = typeof(BrokenTexts))]
    public void AddPiece_BrokenKey_ThrowsArgumentExceptionAndChangesNothing(string name)
    {
      // Arrange: An editor that accepts the piece; a key with broken Unicode.
      var editor = NewEditor();
      var key = BrokenTexts.Get(name);

      // Act: Try to add it.
      var exception = EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddPiece(ValidPiece with { Key = key }));

      // Assert: The caller's parameter is named.
      Assert.True(exception.ParamName == "spec", $"{name}: parameter {exception.ParamName}.");
    }

    [Fact]
    public void AddPiece_SourceInAnotherSpace_IsRejected()
    {
      // Arrange: An editor; a piece in space 2 sourced from entity 1 (space 1).
      var editor = NewEditor();

      // Act/Assert: Refused; nothing changes.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddPiece(ValidPiece with { SpaceId = 2 }));
    }

    [Fact]
    public void AddPiece_Null_Throws()
    {
      // Arrange/Act/Assert: A null spec is refused.
      Assert.Throws<ArgumentNullException>(() => NewEditor().AddPiece(null!));
    }

    [Fact]
    public void AddPieceById_Valid_AppendsItsKeyIdAndVariant()
    {
      // Arrange: An editor with no pieces; the key interned.
      var editor = NewEditor();
      var key = editor.Intern("debug.ent.marker");

      // Act: Add a piece of look 2 by key id.
      var index = editor.AddPiece(key, 2, 1, ValidPiece.Position, Quaternion.Identity, new Vector3(1, 2, 1), ValidPiece.Source, default);

      // Assert: Appended with the key id, the variant and the given fields.
      var piece = Assert.Single(editor.Map.Pieces);
      Assert.True(index == 0 && piece.AssetKey == key && piece.Variant == 2 && piece.Scale == new Vector3(1, 2, 1) && piece.Source == ValidPiece.Source,
        $"Index {index}, piece {piece}.");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1000)]
    public void AddPieceById_NotAStringId_IsRejected(int key)
    {
      // Arrange: An editor with no pieces.
      var editor = NewEditor();

      // Act/Assert: A key id outside the string table is refused; nothing is added.
      var error = Assert.Throws<ArgumentOutOfRangeException>(() =>
        editor.AddPiece(key, 0, 1, ValidPiece.Position, Quaternion.Identity, Vector3.One, ValidPiece.Source, default));
      Assert.True(error.ParamName == "keyId", $"Parameter {error.ParamName}.");
      Assert.True(editor.Map.Pieces.Count == 0, "Nothing should be added.");
    }

    [Fact]
    public void AddPieceById_OnePastTheStrings_IsRejected()
    {
      // Arrange: An editor with no pieces.
      var editor = NewEditor();
      var key = editor.Map.Strings.Count;

      // Act/Assert: Refused as an argument, before anything is looked up.
      Assert.Throws<ArgumentOutOfRangeException>("keyId", () =>
        editor.AddPiece(key, 0, 1, ValidPiece.Position, Quaternion.Identity, Vector3.One, ValidPiece.Source, default));
    }

    [Fact]
    public void AddPieceById_NegativeVariant_IsRejected()
    {
      // Arrange: An editor with no pieces; the key interned.
      var editor = NewEditor();
      var key = editor.Intern("debug.ent.marker");

      // Act/Assert: Refused; nothing is added.
      var error = Assert.Throws<ArgumentOutOfRangeException>(() =>
        editor.AddPiece(key, -1, 1, ValidPiece.Position, Quaternion.Identity, Vector3.One, ValidPiece.Source, default));
      Assert.True(error.ParamName == "variant", $"Parameter {error.ParamName}.");
      Assert.True(editor.Map.Pieces.Count == 0, "Nothing should be added.");
    }

    [Fact]
    public void AddPieceById_EmptyKeyOrBadField_IsRejected()
    {
      // Arrange: An editor with no pieces; the empty string interned.
      var editor = NewEditor();
      var empty = editor.Intern("");
      var key = editor.Intern("debug.ent.marker");

      // Act/Assert: An empty key string and a zero scale are refused, as by the spec overload; nothing is added.
      Assert.Throws<ArgumentException>(() => editor.AddPiece(empty, 0, 1, ValidPiece.Position, Quaternion.Identity, Vector3.One, ValidPiece.Source, default));
      Assert.Throws<ArgumentException>(() => editor.AddPiece(key, 0, 1, ValidPiece.Position, Quaternion.Identity, Vector3.Zero, ValidPiece.Source, default));
      Assert.True(editor.Map.Pieces.Count == 0, "Nothing should be added.");
    }

    [Fact]
    public void AddPiece_SameChunkOfEachSpace_StampsBoth()
    {
      // Arrange: A realized editor.
      var editor = NewEditor();
      editor.MarkRealized();
      var start = editor.Map.Revision;

      // Act: The same place in both spaces.
      foreach (var space in new[] { 1, 2 })
        editor.AddPiece(ValidPiece with { SpaceId = space, Source = new LilPieceSource(EnPieceSource.Faces, null, FloorRect, 0) });

      // Assert: Each space has its chunk stamped.
      foreach (var space in editor.Map.Spaces)
        Assert.True(space.ChunksChangedSince(start - 1).SequenceEqual([new LilPoint(0, 0, 0)]), $"Space {space.Id}: {string.Join(", ", space.ChunksChangedSince(start - 1))}.");
    }

    [Fact]
    public void AddPiece_RepeatedChunk_StampsEveryChunkAndEveryRevision()
    {
      // Arrange: A realized editor.
      var editor = NewEditor();
      editor.MarkRealized();
      var space = editor.Map.Spaces[0];
      var start = editor.Map.Revision;

      // Act: Pieces alternating between chunks (0, 0, 0) and (1, 0, 0), ending in (1, 0, 0); a new revision, then one
      // more in chunk (1, 0, 0), the chunk stamped last.
      var key = editor.Intern("debug.ent.marker");
      var none = new LilPieceSource(EnPieceSource.None, null, null, 0);
      foreach (var x in new[] { 0.5f, 16.5f, 1.5f, 17.5f })
        editor.AddPiece(key, 0, 1, new Vector3(x, 0.5f, 0.5f), Quaternion.Identity, Vector3.One, none, default);
      var both = space.ChunksChangedSince(start - 1);
      editor.BeginRevision();
      editor.AddPiece(key, 0, 1, new Vector3(18.5f, 0.5f, 0.5f), Quaternion.Identity, Vector3.One, none, default);

      // Assert: Both chunks are stamped at once; chunk (1, 0, 0) again at the newer revision.
      Assert.True(both.SequenceEqual([new LilPoint(0, 0, 0), new LilPoint(1, 0, 0)]), $"Changed at {start}: {string.Join(", ", both)}.");
      Assert.True(space.ChunksChangedSince(start - 1).Contains(new LilPoint(0, 0, 0)), "Chunk (0, 0, 0) should be stamped.");
      Assert.True(space.ChunksChangedSince(start).SequenceEqual([new LilPoint(1, 0, 0)]),
        $"Changed after {start}: {string.Join(", ", space.ChunksChangedSince(start))}.");
    }
  }

  /// <summary>
  /// The realized revision: set by <see cref="LevelMapEditor.MarkRealized"/>; a write stamping a chunk after it makes
  /// that chunk's pieces stale; tables, areas and rejected writes stamp nothing.
  /// </summary>
  public sealed class RealizedTests
  {
    /// <summary>A realized editor with one piece.</summary>
    private static LevelMapEditor RealizedEditor()
    {
      var editor = NewEditor();
      editor.AddPiece(ValidPiece);
      editor.MarkRealized();
      return editor;
    }

    /// <summary>Chunks of space 1 stale since the last realization.</summary>
    private static IReadOnlyList<LilPoint> Stale(LevelMapEditor editor) =>
      editor.Map.Spaces[0].ChunksChangedSince(editor.Map.RealizedRevision);

    [Fact]
    public void NewMap_IsNeverRealized()
    {
      // Act/Assert: A fresh map has realized revision −1.
      Assert.True(new LilMap().RealizedRevision == -1, $"Realized revision {new LilMap().RealizedRevision}.");
    }

    [Fact]
    public void MarkRealized_RecordsRevisionAndBeginsNewOne()
    {
      // Arrange: An editor at revision 3 with a piece.
      var editor = NewEditor();
      editor.Map.Revision = 3;
      editor.AddPiece(ValidPiece);

      // Act: Mark it realized.
      editor.MarkRealized();

      // Assert: Realized at 3, current revision 4; the piece's own stamp is not stale.
      Assert.True(editor.Map.RealizedRevision == 3 && editor.Map.Revision == 4, $"Realized {editor.Map.RealizedRevision}, revision {editor.Map.Revision}.");
      Assert.True(Stale(editor).Count == 0, $"Stale: {string.Join(", ", Stale(editor))}.");
    }

    [Fact]
    public void ClearPieces_DeletesAllAndStampsTheirChunks()
    {
      // Arrange: A realized editor.
      var editor = RealizedEditor();

      // Act: Clear the pieces.
      editor.ClearPieces();

      // Assert: No pieces; the piece's chunk is stale.
      Assert.True(editor.Map.Pieces.Count == 0, $"{editor.Map.Pieces.Count} pieces.");
      Assert.True(Stale(editor).SequenceEqual([new LilPoint(0, 0, 0)]), $"Stale: {string.Join(", ", Stale(editor))}.");
    }

    [Fact]
    public void RemovePieces_DeletesMatchesKeepsOrderAndStampsTheirChunks()
    {
      // Arrange: Three pieces, the middle one in chunk (1, 0, 0); realized.
      var editor = NewEditor();
      editor.AddPiece(ValidPiece with { Key = "a" });
      editor.AddPiece(ValidPiece with { Key = "b", Position = new Vector3(16.5f, 0.5f, 0.5f) });
      editor.AddPiece(ValidPiece with { Key = "c" });
      editor.MarkRealized();

      // Act: Remove the middle one.
      var removed = editor.RemovePieces(piece => editor.Map.Strings[piece.AssetKey] == "b");

      // Assert: One removed; "a" then "c" remain; only chunk (1, 0, 0) is stale. A null predicate is refused.
      var keys = editor.Map.Pieces.Select(piece => editor.Map.Strings[piece.AssetKey]);
      Assert.True(removed == 1 && keys.SequenceEqual(["a", "c"]), $"Removed {removed}, left {string.Join(", ", keys)}.");
      Assert.True(Stale(editor).SequenceEqual([new LilPoint(1, 0, 0)]), $"Stale: {string.Join(", ", Stale(editor))}.");
      Assert.Throws<ArgumentNullException>(() => editor.RemovePieces(null!));
    }

    /// <summary>A face piece in chunk (1, 0, 0) with sides hidden, after <see cref="ValidPiece"/>; realized.</summary>
    private static LevelMapEditor EditorWithFacePiece(EnPieceSides hiddenSides)
    {
      var editor = NewEditor();
      editor.AddPiece(ValidPiece);
      editor.AddPiece(ValidPiece with
      {
        Position = new Vector3(16.5f, 0.5f, 0.5f), Source = new LilPieceSource(EnPieceSource.Faces, null, FloorRect, 0), HiddenSides = hiddenSides,
      });
      editor.MarkRealized();
      return editor;
    }

    [Fact]
    public void HiddenSides_AreNoneByDefault_AndKeptWhenGiven()
    {
      // Act: A piece without the field and one with it.
      var pieces = EditorWithFacePiece(EnPieceSides.MinY | EnPieceSides.MaxZ).Map.Pieces;

      // Assert: Nothing hidden by default; the given sides kept.
      Assert.True(pieces[0].HiddenSides == EnPieceSides.None, $"Default: {pieces[0].HiddenSides}.");
      Assert.True(pieces[1].HiddenSides == (EnPieceSides.MinY | EnPieceSides.MaxZ), $"Given: {pieces[1].HiddenSides}.");
    }

    [Fact]
    public void SetPieceHiddenSides_StampsThePiecesChunk_OnlyWhenTheyChange()
    {
      // Arrange: A realized piece that hides one side.
      var editor = EditorWithFacePiece(EnPieceSides.MinX);

      // Act/Assert: Writing the same sides changes and stamps nothing.
      Assert.False(editor.SetPieceHiddenSides(1, EnPieceSides.MinX), "Nothing should change.");
      Assert.True(Stale(editor).Count == 0, $"Stale: {string.Join(", ", Stale(editor))}.");

      // Act/Assert: Other sides are written and stamp the piece's chunk only.
      Assert.True(editor.SetPieceHiddenSides(1, EnPieceSides.All), "The sides should change.");
      Assert.True(editor.Map.Pieces[1].HiddenSides == EnPieceSides.All, $"Sides: {editor.Map.Pieces[1].HiddenSides}.");
      Assert.True(Stale(editor).SequenceEqual([new LilPoint(1, 0, 0)]), $"Stale: {string.Join(", ", Stale(editor))}.");
    }

    [Fact]
    public void SetPieceHiddenSides_BadInput_IsRejectedAndChangesNothing()
    {
      // Arrange: Piece 0 comes from an entity, piece 1 from a face.
      var editor = EditorWithFacePiece(EnPieceSides.None);

      // Act/Assert: Indices outside the list, undefined bits and sides of an entity's piece are refused; none is fine.
      EditorAssert.Rejected<ArgumentOutOfRangeException>(editor, () => editor.SetPieceHiddenSides(-1, EnPieceSides.None));
      EditorAssert.Rejected<ArgumentOutOfRangeException>(editor, () => editor.SetPieceHiddenSides(2, EnPieceSides.None));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.SetPieceHiddenSides(1, (EnPieceSides)128));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.SetPieceHiddenSides(0, EnPieceSides.MinX));
      Assert.False(editor.SetPieceHiddenSides(0, EnPieceSides.None), "None changes nothing.");
    }

    /// <summary>Writes that make chunk (0, 0, 0) stale.</summary>
    public static TheoryData<string> StalingWrites => new() { "FillFaces", "AddEntity", "RemoveEntity", "FillOwners", "AddPiece" };

    [Theory]
    [MemberData(nameof(StalingWrites))]
    public void Write_ChangingMap_StampsChunkAfterRealizedRevision(string write)
    {
      // Arrange: A realized editor.
      var editor = RealizedEditor();
      var slab = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "slab", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.2f,
      });

      // Act: The write (no BeginRevision: MarkRealized already began a new revision).
      switch (write)
      {
        case "FillFaces": editor.FillFaces(1, FloorRect, new LilFace(slab, 0, 0, 0)); break;
        case "AddEntity":
          editor.AddEntity(new LilEntitySpec
          {
            Kind = EnEntityKind.Marker, Type = 1, SpaceId = 1, Anchor = new LilPoint(1, 1, 0), Position = new Vector3(1.5f, 1.5f, 0.5f),
          });
          break;
        case "RemoveEntity": editor.RemoveEntity(1); break;
        case "FillOwners": editor.FillOwners(1, new LilBox(new LilPoint(1, 0, 0), new LilPoint(1, 1, 1)), 0); break;
        case "AddPiece": editor.AddPiece(ValidPiece); break;
      }

      // Assert: The chunk is stale.
      Assert.True(Stale(editor).SequenceEqual([new LilPoint(0, 0, 0)]), $"{write}: stale {string.Join(", ", Stale(editor))}.");
    }

    [Fact]
    public void TablesAreasAndRejectedWrites_LeaveNothingStale()
    {
      // Arrange: A realized editor.
      var editor = RealizedEditor();

      // Act: Table additions, a string, area and space writes, and a rejected write.
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.15f });
      editor.AddFinish("paint");
      editor.AddEntityType(new LilEntityTypeSpec { Key = "other" });
      editor.Intern("text");
      editor.AddArea(new LilAreaSpec { SpaceId = 2, Tags = ["s.other"] });
      editor.FinalizeArea(1);
      editor.AddSpace();
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemoveEntity(9));

      // Assert: Nothing stale.
      Assert.True(Stale(editor).Count == 0, $"Stale: {string.Join(", ", Stale(editor))}.");
    }
  }
}
