using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.PlannedTree;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests the geometry writes of <see cref="LevelMapEditor"/> (<c>SetCell</c>, <c>FillCells</c>, <c>SetFace</c>,
/// <c>FillFaces</c>): cells keep space bounds tight, faces never change them, and rejected writes change nothing.
/// </summary>
public sealed class LevelMapEditorGeometryTests
{
  #region Helpers

  /// <summary>Editor over a fresh <see cref="TestMaps.PlannedTree"/> map (layout: see there).</summary>
  private static LevelMapEditor NewEditor() => TestMaps.PlannedTree.CreateEditor();

  #endregion

  /// <summary>Space bounds on geometry writes.</summary>
  public sealed class SpaceBoundsTests
  {
    [Fact]
    public void SetCell_SolidCells_GrowAndShrinkSpaceBounds()
    {
      // Arrange: Editor with the tree.
      var editor = NewEditor();

      // Act: Two solid cells, then one cleared.
      editor.SetCell(1, new LilPoint(-1, -1, -1), LilCell.Solid());
      editor.SetCell(1, new LilPoint(2, 2, 2), LilCell.Solid(1));
      var grown = editor.Map.Spaces[0].Bounds;
      editor.SetCell(1, new LilPoint(2, 2, 2), LilCell.Empty);

      // Assert: Grown over both, then shrunk to the remaining one; areas untouched.
      Assert.Equal(Box(-1, -1, -1, 2, 2, 2), grown);
      Assert.Equal(LilBox.FromCell(new LilPoint(-1, -1, -1)), editor.Map.Spaces[0].Bounds);
      Assert.All(editor.Map.Areas, area => Assert.Null(area.Bounds));
    }

    [Fact]
    public void FaceWrites_DoNotChangeBounds()
    {
      // Arrange: Editor with one solid cell.
      var editor = NewEditor();
      editor.SetCell(1, new LilPoint(0, 0, 0), LilCell.Solid());

      // Act: Faces far away, including a roof face above the cell.
      editor.SetFace(1, new LilFaceRef(new LilPoint(30, 30, 30), EnDimension.X), new LilFace(1, 1, 0, 0));
      editor.FillFaces(1, new LilFaceRect(EnDimension.Z, 1, 0, 0, 3, 3), new LilFace(1, 0, 0, 0));

      // Assert: The space still covers only the cell.
      Assert.Equal(LilBox.FromCell(default), editor.Map.Spaces[0].Bounds);
    }
  }

  /// <summary>Rejected and edge-case geometry writes.</summary>
  public sealed class RejectionTests
  {
    [Fact]
    public void SetCell_InvalidValues_ThrowArgumentException()
    {
      // Arrange: Editor with the tree.
      var editor = NewEditor();
      var cell = new LilPoint(0, 0, 0);

      // Act/Assert: Non-canonical, feature and undefined-fill cells, and a finish index out of range.
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.SetCell(1, cell, new LilCell(EnCellFill.Empty, EnCellShape.Full, 1, 0)));
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.SetCell(1, cell, new LilCell(EnCellFill.Solid, EnCellShape.Full, 0, 3)));
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.SetCell(1, cell, LilCell.OfFeature(1)));
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.SetCell(1, cell, new LilCell((EnCellFill)9, EnCellShape.Full, 0, 0)));
      EditorAssert.Rejected<ArgumentOutOfRangeException>(editor.Map, () => editor.SetCell(1, cell, LilCell.Solid(2)));
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.FillCells(1, Box(0, 0, 0, 1, 1, 1), LilCell.OfFeature(1)));
    }

    [Fact]
    public void CellWrites_OverFeatureCell_ThrowInvalidOperationException()
    {
      // Arrange: A feature cell written raw (past AddFeature) and a feature to own it.
      var editor = NewEditor();
      editor.Map.Features.Add(new LilFeature { Id = 1, SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = LilBox.FromCell(new LilPoint(2, 0, 0)) });
      editor.Map.Spaces[0].WriteCell(new LilPoint(2, 0, 0), LilCell.OfFeature(1));
      editor = new LevelMapEditor(editor.Map, WorldSeed);

      // Act/Assert: Neither a single write nor a box over it may overwrite the feature.
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.SetCell(1, new LilPoint(2, 0, 0), LilCell.Empty));
      EditorAssert.Rejected<InvalidOperationException>(editor.Map, () => editor.FillCells(1, Box(0, 0, 0, 3, 0, 0), LilCell.Solid()));
    }

    [Fact]
    public void FaceWrites_ChangingOpeningOrBadIndices_Throw()
    {
      // Arrange: A face carrying opening 1 (stamped raw, past AddOpening).
      var editor = NewEditor();
      var cut = new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.X);
      editor.Map.Openings.Add(new LilOpening { Id = 1, SpaceId = 1, Rect = LilFaceRect.FromFace(cut), Kind = EnOpeningKind.Doorway });
      editor.Map.Spaces[0].WriteFace(cut, new LilFace(1, 0, 0, 1));
      editor = new LevelMapEditor(editor.Map, WorldSeed);
      var plain = new LilFaceRef(new LilPoint(5, 0, 0), EnDimension.X);

      // Act/Assert: Clearing or stamping an opening, indices out of range, a rect over the cut face.
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.SetFace(1, cut, new LilFace(1, 0, 0, 0)));
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.SetFace(1, plain, new LilFace(1, 0, 0, 1)));
      EditorAssert.Rejected<ArgumentOutOfRangeException>(editor.Map, () => editor.SetFace(1, plain, new LilFace(2, 0, 0, 0)));
      EditorAssert.Rejected<ArgumentOutOfRangeException>(editor.Map, () => editor.SetFace(1, plain, new LilFace(1, 0, 2, 0)));
      EditorAssert.Rejected<ArgumentOutOfRangeException>(editor.Map, () => editor.SetFace(1, plain, new LilFace(1, 2, 0, 0)));
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.FillFaces(1, new LilFaceRect(EnDimension.X, 0, -1, 0, 3, 1), new LilFace(1, 0, 0, 0)));

      // Act/Assert: The same for a rect of plain faces, also where there is no chunk yet.
      foreach (var x in new[] { 5, 5 + 4 * ChunkAddressing.ChunkSizeX })
      {
        var rect = new LilFaceRect(EnDimension.X, x, 0, 0, 2, 1);
        EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.FillFaces(1, rect, new LilFace(1, 0, 0, 1)));
        EditorAssert.Rejected<ArgumentOutOfRangeException>(editor.Map, () => editor.FillFaces(1, rect, new LilFace(2, 0, 0, 0)));
        EditorAssert.Rejected<ArgumentOutOfRangeException>(editor.Map, () => editor.FillFaces(1, rect, new LilFace(1, 2, 0, 0)));
        EditorAssert.Rejected<ArgumentOutOfRangeException>(editor.Map, () => editor.FillFaces(1, rect, new LilFace(1, 0, 2, 0)));
      }

      // Act: Changing finishes while keeping the opening is allowed.
      editor.SetFace(1, cut, new LilFace(1, 1, 1, 1));

      // Assert: Written.
      Assert.Equal(new LilFace(1, 1, 1, 1), editor.Map.Spaces[0].GetFace(cut));
    }

    [Fact]
    public void GeometryWrites_OutsideLimitsOrInBadSpace_Throw()
    {
      // Arrange: Editor with the tree and a removed space 3.
      var editor = NewEditor();
      var removed = editor.AddSpace();
      editor.Map.Spaces[removed - 1].Removed = true;
      var beyond = new LilPoint(CoordinateLimits.MaxCoordinate, 0, 0);
      var tooBig = new LilBox(new LilPoint(CoordinateLimits.MaxCoordinate - 1, 0, 0), new LilPoint(2, 1, 1));

      // Act/Assert: Coordinates beyond the limits, an undefined axis and an empty box.
      EditorAssert.Rejected<ArgumentOutOfRangeException>(editor.Map, () => editor.SetCell(1, beyond, LilCell.Solid()));
      EditorAssert.Rejected<ArgumentOutOfRangeException>(editor.Map,
        () => editor.SetFace(1, new LilFaceRef(beyond with { X = CoordinateLimits.MaxCoordinate + 1 }, EnDimension.X), new LilFace(1, 0, 0, 0)));
      EditorAssert.Rejected<ArgumentOutOfRangeException>(editor.Map, () => editor.SetFace(1, new LilFaceRef(default, (EnDimension)7), new LilFace(1, 0, 0, 0)));
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.FillCells(1, tooBig, LilCell.Solid()));
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.FillCells(1, new LilBox(default, new LilPoint(0, 1, 1)), LilCell.Solid()));

      // Act/Assert: Unknown and removed spaces.
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.SetCell(9, default, LilCell.Solid()));
      EditorAssert.Rejected<ArgumentException>(editor.Map, () => editor.SetFace(removed, new LilFaceRef(default, EnDimension.Z), new LilFace(1, 0, 0, 0)));
    }

    [Fact]
    public void FaceOnTopPlane_IsAllowed()
    {
      // Arrange: Editor with the tree.
      var editor = NewEditor();
      var roof = new LilFaceRef(new LilPoint(0, 0, CoordinateLimits.MaxCoordinate), EnDimension.Z);

      // Act: Write the face on plane MaxCoordinate.
      editor.SetFace(1, roof, new LilFace(1, 0, 0, 0));

      // Assert: Written; bounds unaffected.
      Assert.Equal(new LilFace(1, 0, 0, 0), editor.Map.Spaces[0].GetFace(roof));
      Assert.Null(editor.Map.Spaces[0].Bounds);
    }
  }
}
