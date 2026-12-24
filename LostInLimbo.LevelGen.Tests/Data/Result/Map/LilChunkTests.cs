using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>
/// Tests <see cref="LilGeometryChunk.IsDefault"/>, <see cref="LilOwnerChunk.IsDefault"/> and the face indices of
/// geometry chunks.
/// </summary>
public sealed class LilChunkTests
{
  /// <summary>Geometry chunks: cells and faces.</summary>
  public sealed class GeometryChunkTests
  {
    [Fact]
    public void IsDefault_FreshChunk_IsTrue()
    {
      // Act/Assert: A new chunk holds only defaults.
      Assert.True(new LilGeometryChunk(new LilPoint(0, 0, 0)).IsDefault(), "New geometry chunk should be default.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(ChunkAddressing.CellsPerChunk - 1)]
    public void IsDefault_OneNonDefaultCell_IsFalse(int index)
    {
      // Arrange: One cell filled.
      var chunk = new LilGeometryChunk(new LilPoint(0, 0, 0));
      chunk.Cells[index] = chunk.Cells[index] with { Material = 1 };

      // Act/Assert: The chunk is no longer default.
      Assert.False(chunk.IsDefault(), "Chunk should no longer be default.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(ChunkAddressing.FacesPerChunk - 1)]
    public void IsDefault_OneNonDefaultFace_IsFalse(int index)
    {
      // Arrange: One face given a boundary type.
      var chunk = new LilGeometryChunk(new LilPoint(0, 0, 0));
      chunk.Faces[index] = chunk.Faces[index] with { BoundaryType = 1 };

      // Act/Assert: The chunk is no longer default.
      Assert.False(chunk.IsDefault(), "Chunk should no longer be default.");
    }
  }

  /// <summary>Face indices of geometry chunks: <see cref="LilGeometryChunk.FaceIndex"/> and its inverse.</summary>
  public sealed class FaceAddressingTests
  {
    [Theory]
    [InlineData(0, 0, 0, EnDimension.X)]
    [InlineData(0, 0, 0, EnDimension.Y)]
    [InlineData(0, 0, 0, EnDimension.Z)]
    [InlineData(15, 15, 3, EnDimension.Z)]
    [InlineData(7, 2, 1, EnDimension.Y)]
    [InlineData(-1, -17, -2, EnDimension.X)]
    [InlineData(-16, -32, -4, EnDimension.Z)]
    public void FaceRefAt_InvertsFaceIndex(int x, int y, int z, EnDimension axis)
    {
      // Arrange: The chunk holding the cell (negative coordinates included).
      var cell = new LilPoint(x, y, z);
      var chunk = new LilGeometryChunk(ChunkAddressing.OriginOf(ChunkAddressing.ChunkKeyOf(cell)));

      // Act: Encode the face, then decode it.
      var faceRef = chunk.FaceRefAt(LilGeometryChunk.FaceIndex(ChunkAddressing.LocalIndex(cell), axis));

      // Assert: The same face comes back.
      Assert.Equal(new LilFaceRef(cell, axis), faceRef);
    }

    [Fact]
    public void FaceRefAt_FirstAndLastIndex_AreChunkCorners()
    {
      // Arrange: A chunk with a negative origin.
      var origin = new LilPoint(-16, -32, -4);
      var chunk = new LilGeometryChunk(origin);
      var last = new LilPoint(origin.X + ChunkAddressing.ChunkSizeX - 1, origin.Y + ChunkAddressing.ChunkSizeY - 1, origin.Z + ChunkAddressing.ChunkSizeZ - 1);

      // Act/Assert: Index 0 is the origin's X face; the last index is the far corner's Z face.
      Assert.Equal(new LilFaceRef(origin, EnDimension.X), chunk.FaceRefAt(0));
      Assert.Equal(new LilFaceRef(last, EnDimension.Z), chunk.FaceRefAt(ChunkAddressing.FacesPerChunk - 1));
    }
  }

  /// <summary>Owner chunks.</summary>
  public sealed class OwnerChunkTests
  {
    [Fact]
    public void IsDefault_FreshChunk_IsTrue()
    {
      // Act/Assert: A new chunk has no owned cell.
      Assert.True(new LilOwnerChunk(new LilPoint(0, 0, 0)).IsDefault(), "New owner chunk should be default.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(ChunkAddressing.CellsPerChunk - 1)]
    public void IsDefault_OneOwnedCell_IsFalse(int index)
    {
      // Arrange: One cell owned.
      var chunk = new LilOwnerChunk(new LilPoint(0, 0, 0));
      chunk.Owner[index] = 1;

      // Act/Assert: The chunk is no longer default.
      Assert.False(chunk.IsDefault(), "Chunk should no longer be default.");
    }
  }
}
