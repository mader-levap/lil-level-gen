using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Data.Result.Map;

/// <summary>Tests <see cref="LilGeometryChunk.IsDefault"/> and <see cref="LilOwnerChunk.IsDefault"/>.</summary>
public sealed class LilChunkTests
{
  /// <summary>Geometry chunks: cells and faces.</summary>
  public sealed class GeometryChunkTests
  {
    [Fact]
    public void IsDefault_FreshChunk_IsTrue()
    {
      // Act/Assert: A new chunk holds only defaults.
      Assert.True(new LilGeometryChunk(new LilPoint(0, 0, 0)).IsDefault());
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
      Assert.False(chunk.IsDefault());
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
      Assert.False(chunk.IsDefault());
    }
  }

  /// <summary>Owner chunks.</summary>
  public sealed class OwnerChunkTests
  {
    [Fact]
    public void IsDefault_FreshChunk_IsTrue()
    {
      // Act/Assert: A new chunk has no owned cell.
      Assert.True(new LilOwnerChunk(new LilPoint(0, 0, 0)).IsDefault());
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
      Assert.False(chunk.IsDefault());
    }
  }
}
