using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>
/// Missing blocks of a platform: which missing faces of a Z plane are gaps in a slab, and which slab such a gap stands
/// in for, so that walls along it can keep the height they have beside the slab (see <see cref="NotchFillers"/>).
/// Pure and deterministic; engine-neutral, so any realizer may use it.
/// </summary>
/// <remarks>
/// <para>
/// A position is a 1×1 face of one Z plane, addressed by the cell above it. It is slab when the face is a panel
/// (<see cref="NotchFillers.PanelHalf"/>), else missing: never set, cleared or cut by a hole. Each side of a missing
/// position is slab (the position across is slab, whether or not a wall runs between), else wall (a wall panel stands
/// on or hangs under that side), else open.
/// </para>
/// <para>
/// Pocket: missing positions connected across open sides. A position across an open side joins when it has a slab or
/// wall side of its own; otherwise that side is a leak. A pocket counts as a gap when it has at most
/// <see cref="MaxPocketBlocks"/> positions, no leak, and slab on at least half of its sides. It counts as a whole or not
/// at all, so no step appears inside a gap.
/// </para>
/// <para>
/// Single block: a missing position with a slab side also counts when it has no open side, or when it has exactly one,
/// the position across has no slab side, and either two or more of its own sides are slab or the position across has no
/// wall side either. So a missing corner block counts though a wall leads on past it, and a wall that merely leaves the
/// platform does not count as bordering a gap.
/// </para>
/// <para>
/// A gap stands in for the thinnest slab on its slab sides; of equally thin ones, the one at the lowest X, then Y.
/// </para>
/// </remarks>
internal static class MissingBlocks
{
  /// <summary>Most positions of a pocket that counts as a gap.</summary>
  public const int MaxPocketBlocks = 4;

  /// <summary>
  /// How far, in cells along X and Y, a search reads faces from its position. The sides of a position beyond a full
  /// pocket are never read, so it equals <see cref="MaxPocketBlocks"/>.
  /// </summary>
  public const int Reach = MaxPocketBlocks;

  /// <summary>Number of sides of a position.</summary>
  private const int SideCount = 4;

  /// <summary>What lies along one side of a missing position.</summary>
  private enum EnSide : byte
  {
    /// <summary>Neither slab nor wall.</summary>
    Open,

    /// <summary>A wall panel above or below the plane, and no slab across.</summary>
    Wall,

    /// <summary>The position across is slab.</summary>
    Slab,
  }

  #region Public

  /// <summary>The slab a missing position stands in for.</summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="position">Cell above the position's face.</param>
  /// <param name="slab">The slab face (for its finishes); default when false.</param>
  /// <param name="half">Half its thickness, metres; 0 when false.</param>
  /// <returns>Whether the position is missing and part of a gap.</returns>
  public static bool TryGetSlab(LilMap map, ref SpaceAccessor faces, LilPoint position, out LilFace slab, out float half)
  {
    var best = default(ThinnestSlab);
    var isGap = NotchFillers.PanelHalf(map, faces.GetFace(new LilFaceRef(position, EnDimension.Z))) == 0
      && (IsPocket(map, ref faces, position, ref best) || IsSingle(map, ref faces, position, ref best));
    (slab, half) = isGap ? (best.Face, best.Half) : (default, 0);
    return isGap;
  }

  #endregion

  #region Gaps

  /// <summary>Whether the pocket of a missing position counts as a gap; offers its slabs to <paramref name="best"/>.</summary>
  private static bool IsPocket(LilMap map, ref SpaceAccessor faces, LilPoint position, ref ThinnestSlab best)
  {
    Span<LilPoint> pocket = stackalloc LilPoint[MaxPocketBlocks];
    pocket[0] = position;
    var count = 1;
    var slabSides = 0;
    var closedSides = 0;
    for (var at = 0; at < count; at++)
    {
      for (var side = 0; side < SideCount; side++)
      {
        var across = Across(pocket[at], side);
        switch (SideOf(map, ref faces, pocket[at], side, out var face, out var half))
        {
          case EnSide.Slab:
            best.Offer(across, face, half);
            slabSides++;
            closedSides++;
            break;
          case EnSide.Wall:
            closedSides++;
            break;
          default:
            if (pocket[..count].IndexOf(across) >= 0) break;
            // Full: whether the position across joins or is a leak, this is no gap (so its sides need no reading).
            if (count == MaxPocketBlocks) return false;
            CountSides(map, ref faces, across, out var slabsAcross, out var wallsAcross);
            if (slabsAcross + wallsAcross == 0) return false;
            pocket[count++] = across;
            break;
        }
      }
    }
    return slabSides > 0 && 2 * slabSides >= closedSides;
  }

  /// <summary>Whether a missing position counts as a single missing block; offers its slabs to <paramref name="best"/>.</summary>
  private static bool IsSingle(LilMap map, ref SpaceAccessor faces, LilPoint position, ref ThinnestSlab best)
  {
    best = default; // without the slabs of a pocket that did not count
    var slabSides = 0;
    LilPoint? beyond = null;
    for (var side = 0; side < SideCount; side++)
    {
      var across = Across(position, side);
      switch (SideOf(map, ref faces, position, side, out var face, out var half))
      {
        case EnSide.Slab:
          best.Offer(across, face, half);
          slabSides++;
          break;
        case EnSide.Open when beyond is not null:
          return false;
        case EnSide.Open:
          beyond = across;
          break;
      }
    }
    if (slabSides == 0) return false;
    if (beyond is not { } outside) return true;
    CountSides(map, ref faces, outside, out var slabsOutside, out var wallsOutside);
    return slabsOutside == 0 && (slabSides >= 2 || wallsOutside == 0);
  }

  #endregion

  #region Sides

  /// <summary>The position across a side: −X, +X, −Y, +Y.</summary>
  private static LilPoint Across(LilPoint position, int side) => side switch
  {
    0 => position.Move(EnDimension.X, -1),
    1 => position.Move(EnDimension.X, 1),
    2 => position.Move(EnDimension.Y, -1),
    _ => position.Move(EnDimension.Y, 1),
  };

  /// <summary>What lies along a side of a position, with the slab face across and half its thickness (else default, 0).</summary>
  private static EnSide SideOf(LilMap map, ref SpaceAccessor faces, LilPoint position, int side, out LilFace slab, out float half)
  {
    var across = Across(position, side);
    slab = faces.GetFace(new LilFaceRef(across, EnDimension.Z));
    half = NotchFillers.PanelHalf(map, slab);
    if (half > 0) return EnSide.Slab;
    slab = default;
    // The wall faces belong to the cells on the plus side of the border, above and below the plane.
    var axis = side < 2 ? EnDimension.X : EnDimension.Y;
    var above = side % 2 == 0 ? position : across;
    var isWall = NotchFillers.PanelHalf(map, faces.GetFace(new LilFaceRef(above, axis))) > 0
      || NotchFillers.PanelHalf(map, faces.GetFace(new LilFaceRef(above.Move(EnDimension.Z, -1), axis))) > 0;
    return isWall ? EnSide.Wall : EnSide.Open;
  }

  /// <summary>Count the slab and wall sides of a position.</summary>
  private static void CountSides(LilMap map, ref SpaceAccessor faces, LilPoint position, out int slabs, out int walls)
  {
    (slabs, walls) = (0, 0);
    for (var side = 0; side < SideCount; side++)
    {
      var kind = SideOf(map, ref faces, position, side, out _, out _);
      if (kind == EnSide.Slab) slabs++;
      else if (kind == EnSide.Wall) walls++;
    }
  }

  /// <summary>The thinnest slab offered so far; of equally thin ones, the one at the lowest X, then Y.</summary>
  private struct ThinnestSlab
  {
    /// <summary>Its position.</summary>
    private LilPoint _position;

    /// <summary>The face; default when none was offered.</summary>
    public LilFace Face { get; private set; }

    /// <summary>Half its thickness, metres; 0 when none was offered.</summary>
    public float Half { get; private set; }

    /// <summary>Offer a slab.</summary>
    public void Offer(LilPoint position, LilFace face, float half)
    {
      var isBetter = Half == 0 || half < Half
        || half == Half && (position.X < _position.X || position.X == _position.X && position.Y < _position.Y);
      if (isBetter) (_position, Face, Half) = (position, face, half);
    }
  }

  #endregion
}
