using System.Runtime.CompilerServices;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>
/// Tests the grid structs <see cref="LilCell"/> and <see cref="LilFace"/>: defaults, canonical form,
/// and the memory budget (struct sizes and chunk arrays below the Large Object Heap threshold).
/// </summary>
public sealed class GridStructTests
{
  /// <summary>Arrays of this many bytes or more go to the Large Object Heap.</summary>
  private const int LargeObjectHeapThreshold = 85_000;

  #region LilCell

  [Fact]
  public void DefaultCell_IsEmptyFullAndCanonical()
  {
    // Arrange: The zero-filled cell every new chunk holds.
    var cell = default(LilCell);

    // Act/Assert: Empty, full shape, canonical, and equal to LilCell.Empty.
    Assert.Equal(EnCellFill.Empty, cell.Fill);
    Assert.Equal(EnCellShape.Full, cell.Shape);
    Assert.True(cell.IsCanonical, "Empty cell should be canonical.");
    Assert.Equal(LilCell.Empty, cell);
  }

  [Fact]
  public void Factories_MakeCanonicalCells()
  {
    // Act: Cells from each factory.
    var solid = LilCell.Solid(7);
    var feature = LilCell.OfFeature(3);

    // Assert: Each uses only its own field.
    Assert.Equal(new LilCell(EnCellFill.Solid, EnCellShape.Full, 7, 0), solid);
    Assert.Equal(new LilCell(EnCellFill.Feature, EnCellShape.Full, 0, 3), feature);
    Assert.True(solid.IsCanonical, "Solid cell should be canonical.");
    Assert.True(feature.IsCanonical, "Feature cell should be canonical.");
  }

  [Theory]
  [InlineData(EnCellFill.Empty, 0, 1, 0)]
  [InlineData(EnCellFill.Empty, 0, 0, 1)]
  [InlineData(EnCellFill.Solid, 0, 0, 1)]
  [InlineData(EnCellFill.Feature, 0, 1, 1)]
  [InlineData(EnCellFill.Solid, 1, 0, 0)]
  [InlineData((EnCellFill)9, 0, 0, 0)]
  public void IsCanonical_FieldOfOtherFillOrUnknownValue_IsFalse(EnCellFill fill, byte shape, ushort material, int feature)
  {
    // Act/Assert: A field belonging to another fill, a non-Full shape or an undefined fill breaks the form.
    Assert.False(new LilCell(fill, (EnCellShape)shape, material, feature).IsCanonical,
      $"Cell ({fill}, shape {shape}, material {material}, feature {feature}) should not be canonical.");
  }

  #endregion

  #region LilFace

  [Fact]
  public void DefaultFace_IsEmpty()
  {
    // Act/Assert: The zero-filled face is open with nothing on it; content alone makes a face non-empty.
    Assert.True(default(LilFace).IsEmpty, "Default face should be empty.");
    Assert.False(new LilFace(0, 0, 0, 1).IsEmpty, "Face with content should not be empty.");
    Assert.False(new LilFace { Dominant = EnFaceSide.A }.IsEmpty, "Face with a dominant side should not be empty.");
  }

  [Theory]
  [InlineData(null)]
  [InlineData(EnFaceSide.A)]
  [InlineData(EnFaceSide.B)]
  public void Dominant_IsKept_AndCounts(EnFaceSide? side)
  {
    // Act: A face with that dominant side, and another change to it.
    var face = new LilFace(1, 2, 3, 4) { Dominant = side };
    var changed = face with { Opening = 5 };

    // Assert: Kept by both; faces that differ only in it are not equal.
    Assert.Equal(side, face.Dominant);
    Assert.Equal((side, 5), (changed.Dominant, changed.Opening));
    Assert.Equal(side is null, face == new LilFace(1, 2, 3, 4));
  }

  [Fact]
  public void Dominant_UndefinedSide_ThrowsArgumentOutOfRangeException()
  {
    // Act/Assert: It can't be stored.
    Assert.Throws<ArgumentOutOfRangeException>(() => new LilFace { Dominant = (EnFaceSide)2 });
  }

  [Fact]
  public void GetFinish_ReturnsSideFinish()
  {
    // Arrange: Face with different finishes per side.
    var face = new LilFace(1, 2, 3, 0);

    // Act/Assert: A and B map to their fields; undefined throws.
    Assert.Equal(2, face.GetFinish(EnFaceSide.A));
    Assert.Equal(3, face.GetFinish(EnFaceSide.B));
    Assert.Throws<ArgumentOutOfRangeException>(() => face.GetFinish((EnFaceSide)2));
  }

  #endregion

  #region Memory budget

  [Fact]
  public void StructSizes_MatchBudget()
  {
    // Act/Assert: Cell 8 bytes, face 12 bytes (three ushorts padded, plus an int).
    Assert.Equal(8, Unsafe.SizeOf<LilCell>());
    Assert.Equal(12, Unsafe.SizeOf<LilFace>());
  }

  [Fact]
  public void ChunkArrays_StayBelowLargeObjectHeapThreshold()
  {
    // Arrange: Payload bytes of each chunk array.
    var faces = ChunkAddressing.FacesPerChunk * Unsafe.SizeOf<LilFace>();
    var cells = ChunkAddressing.CellsPerChunk * Unsafe.SizeOf<LilCell>();
    var owners = ChunkAddressing.CellsPerChunk * sizeof(int);

    // Act/Assert: The documented sizes, all below the threshold.
    Assert.Equal(36_864, faces);
    Assert.Equal(8_192, cells);
    Assert.Equal(4_096, owners);
    Assert.True(faces < LargeObjectHeapThreshold, $"Face array of {faces} bytes reaches the large object heap.");
  }

  #endregion
}
