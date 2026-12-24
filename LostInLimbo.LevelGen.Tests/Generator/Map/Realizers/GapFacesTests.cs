using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>Tests of <see cref="GapFaces"/>: the limits shared by the searches for gaps.</summary>
public sealed class GapFacesTests
{
  [Fact]
  public void Limits_StayWithinANeighboringChunk()
  {
    // Act/Assert: A realizer looks for fillers one chunk around a change; a search plus the edge's own cell must fit.
    Assert.True(GapFaces.MaxLength + 1 < Math.Min(ChunkAddressing.ChunkSizeX, ChunkAddressing.ChunkSizeY), $"Length {GapFaces.MaxLength}.");
    Assert.True(GapFaces.MaxHeight + 1 <= ChunkAddressing.ChunkSizeZ, $"Height {GapFaces.MaxHeight}.");
  }
}
