using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests of pieces in <see cref="LevelMapEditor"/>: <see cref="LevelMapEditor.AddPiece"/>,
/// <see cref="LevelMapEditor.ClearPieces"/>, <see cref="LevelMapEditor.MarkRealized"/> and the writes that clear
/// <see cref="LilMap.Realized"/>.
/// </summary>
public sealed class LevelMapEditorPieceTests
{
  #region Helpers

  /// <summary>World seed of the test editors.</summary>
  private const long Seed = 1;

  /// <summary>
  /// Spaces 1 and 2; area 1 owning cells (0..1, 0..1, 0) of space 1; marker entity 1 (claims nothing) in cell (0, 0, 0);
  /// a slab boundary type. Not realized.
  /// </summary>
  private static LevelMapEditor NewEditor()
  {
    var editor = new LevelMapEditor(new LilMap(), Seed);
    editor.AddSpace();
    editor.AddSpace();
    var area = editor.AddArea(new LilAreaSpec { SpaceId = 1, Tags = ["room"] });
    editor.FillOwners(1, new LilBox(new LilPoint(0, 0, 0), new LilPoint(2, 2, 1)), area);
    var marker = editor.AddEntityType(new LilEntityTypeSpec { Key = "marker" });
    editor.AddEntity(new LilEntitySpec { Kind = EnEntityKind.Marker, Type = marker, SpaceId = 1, Anchor = new LilPoint(0, 0, 0), Position = new Vector3(0.5f, 0.5f, 0.5f) });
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
      var second = editor.AddPiece(ValidPiece with { Variant = 3, Scale = new Vector3(1, 1, 2), Source = new LilPieceSource(EnPieceSource.Faces, null, FloorRect, 0) });

      // Assert: Indices 0 and 1, key interned, fields kept.
      Assert.True((first, second) == (0, 1), $"Indices: {first}, {second}.");
      var piece = editor.Map.Pieces[1];
      Assert.True(editor.Map.Strings[piece.AssetKey] == "debug.ent.marker", "The key should be interned.");
      Assert.True(piece.Variant == 3 && piece.Scale == new Vector3(1, 1, 2) && piece.Source.Rect == FloorRect, $"Piece: {piece}.");
    }

    /// <summary>Bad input: the spec change and the expected exception.</summary>
    public static TheoryData<string> BadInputs => new()
    {
      "empty key", "negative variant", "infinite position", "position out of limits", "not unit rotation", "zero scale",
      "infinite scale", "faces without rect", "cells with rect", "entity with box", "none with id", "bad box", "removed space",
      "missing space", "missing entity",
    };

    /// <summary>The spec for a bad-input case.</summary>
    private static LilPieceSpec Bad(string name) => name switch
    {
      "empty key" => ValidPiece with { Key = "" },
      "negative variant" => ValidPiece with { Variant = -1 },
      "infinite position" => ValidPiece with { Position = new Vector3(float.PositiveInfinity, 0, 0) },
      "position out of limits" => ValidPiece with { Position = new Vector3(1e9f, 0, 0) },
      "not unit rotation" => ValidPiece with { Rotation = new Quaternion(0, 0, 0, 2) },
      "zero scale" => ValidPiece with { Scale = new Vector3(1, 0, 1) },
      "infinite scale" => ValidPiece with { Scale = new Vector3(float.NaN, 1, 1) },
      "faces without rect" => ValidPiece with { Source = new LilPieceSource(EnPieceSource.Faces, null, null, 0) },
      "cells with rect" => ValidPiece with { Source = new LilPieceSource(EnPieceSource.Cells, new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 1)), FloorRect, 0) },
      "entity with box" => ValidPiece with { Source = new LilPieceSource(EnPieceSource.Entity, new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 1)), null, 1) },
      "none with id" => ValidPiece with { Source = new LilPieceSource(EnPieceSource.None, null, null, 1) },
      "bad box" => ValidPiece with { Source = new LilPieceSource(EnPieceSource.Cells, new LilBox(new LilPoint(0, 0, 0), new LilPoint(0, 1, 1)), null, 0) },
      "removed space" => ValidPiece with { SpaceId = 3, Source = new LilPieceSource(EnPieceSource.Faces, null, FloorRect, 0) },
      "missing space" => ValidPiece with { SpaceId = 9 },
      "missing entity" => ValidPiece with { Source = new LilPieceSource(EnPieceSource.Entity, null, null, 7) },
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
  }

  /// <summary>The realized flag: set, cleared by writes, kept by tables and pieces.</summary>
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

    [Fact]
    public void MarkRealized_SetsFlag_ClearPiecesClearsBoth()
    {
      // Arrange/Act: A realized editor.
      var editor = RealizedEditor();
      Assert.True(editor.Map.Realized, "MarkRealized should set the flag.");

      // Act: Clear the pieces.
      editor.ClearPieces();

      // Assert: No pieces, not realized.
      Assert.True(editor.Map.Pieces.Count == 0 && !editor.Map.Realized, $"{editor.Map.Pieces.Count} pieces, realized {editor.Map.Realized}.");
    }

    /// <summary>Writes that must clear the flag.</summary>
    public static TheoryData<string> StalingWrites => new() { "FillFaces", "AddEntity", "RemoveEntity", "AddArea", "FinalizeArea", "FillOwners", "AddSpace" };

    [Theory]
    [MemberData(nameof(StalingWrites))]
    public void Write_ChangingMap_ClearsRealized(string write)
    {
      // Arrange: A realized editor.
      var editor = RealizedEditor();
      var slab = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.2f });

      // Act: The write.
      switch (write)
      {
        case "FillFaces": editor.FillFaces(1, FloorRect, new LilFace(slab, 0, 0, 0)); break;
        case "AddEntity":
          editor.AddEntity(new LilEntitySpec { Kind = EnEntityKind.Marker, Type = 1, SpaceId = 1, Anchor = new LilPoint(1, 1, 0), Position = new Vector3(1.5f, 1.5f, 0.5f) });
          break;
        case "RemoveEntity": editor.RemoveEntity(1); break;
        case "AddArea": editor.AddArea(new LilAreaSpec { SpaceId = 2, Tags = ["other"] }); break;
        case "FinalizeArea": editor.FinalizeArea(1); break;
        case "FillOwners": editor.FillOwners(1, new LilBox(new LilPoint(2, 0, 0), new LilPoint(1, 1, 1)), 1); break;
        case "AddSpace": editor.AddSpace(); break;
      }

      // Assert: The pieces are stale.
      Assert.False(editor.Map.Realized, $"{write} should clear Realized.");
    }

    [Fact]
    public void TablesAndPieces_KeepRealized()
    {
      // Arrange: A realized editor.
      var editor = RealizedEditor();

      // Act: Table additions, an interned string and another piece.
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.15f });
      editor.AddFinish("paint");
      editor.AddEntityType(new LilEntityTypeSpec { Key = "other" });
      editor.Intern("text");
      editor.AddPiece(ValidPiece);

      // Assert: Still realized.
      Assert.True(editor.Map.Realized, "Tables, strings and pieces should not clear Realized.");
    }

    [Fact]
    public void RejectedWrite_KeepsRealized()
    {
      // Arrange: A realized editor.
      var editor = RealizedEditor();

      // Act/Assert: A refused write changes nothing, the flag included.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemoveEntity(9));
      Assert.True(editor.Map.Realized, "A rejected write should keep Realized.");
    }
  }
}
