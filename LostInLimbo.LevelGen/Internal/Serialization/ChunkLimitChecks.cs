using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Serialization;

/// <summary>
/// The coordinate limits of stored grid chunks, shared by the map writer (which refuses to save a chunk that breaks
/// them) and the map reader (which refuses to load one). Pure and deterministic.
/// </summary>
/// <remarks>
/// A chunk key must lie in the key range (<see cref="ChunkAddressing.IsKeyInLimits"/>). A chunk at the top key of an
/// axis starts at <c>MaxCoordinate</c>, so it may hold only faces on that plane: no cells and no owners. Chunks at any
/// other key in the range lie wholly within the limits, so their content is not scanned.
/// </remarks>
internal static class ChunkLimitChecks
{
  /// <summary>What a message says about a chunk that lies outside the limits as a whole.</summary>
  private const string ChunkOutside = "lies outside the coordinate limits";

  /// <summary>Why a geometry chunk breaks the limits: its key, or the first cell or face outside them.</summary>
  /// <param name="chunk">The chunk.</param>
  /// <param name="key">Its key.</param>
  /// <returns>The problem, to follow the chunk's name in a message; null when the chunk is within the limits.</returns>
  public static string? GeometryProblem(LilGeometryChunk chunk, LilPoint key)
  {
    if (!ChunkAddressing.IsKeyInLimits(key)) return ChunkOutside;
    if (!IsTopKey(key)) return null;
    for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
    {
      var cell = ChunkAddressing.CellAt(chunk.Origin, index);
      if (chunk.Cells[index] != default && !CoordinateLimits.IsCellInLimits(cell))
        return Invariant($"holds cell {cell} outside the coordinate limits");
      for (var axis = EnDimension.X; axis <= EnDimension.Z; axis++)
      {
        if (chunk.Faces[LilGeometryChunk.FaceIndex(index, axis)] != default && !new LilFaceRef(cell, axis).IsWithinLimits)
          return Invariant($"holds face ({cell}, {axis}) outside the coordinate limits");
      }
    }
    return null;
  }

  /// <summary>Why a non-empty owner chunk breaks the limits.</summary>
  /// <param name="chunk">The chunk; holds at least one owner (not read: only its place matters).</param>
  /// <param name="key">Its key.</param>
  /// <returns>The problem, to follow the chunk's name in a message; null when the chunk is within the limits.</returns>
  public static string? OwnerProblem(LilOwnerChunk chunk, LilPoint key)
  {
    // Every cell of a top-key chunk is outside the limits, so a non-empty one is always invalid.
    return ChunkAddressing.IsKeyInLimits(key) && !IsTopKey(key) ? null : ChunkOutside;
  }

  /// <summary>Whether a key is the top key on some axis (its chunk starts at <c>MaxCoordinate</c>).</summary>
  private static bool IsTopKey(LilPoint key) =>
    key.X == ChunkAddressing.MaxKeyXY || key.Y == ChunkAddressing.MaxKeyXY || key.Z == ChunkAddressing.MaxKeyZ;
}
