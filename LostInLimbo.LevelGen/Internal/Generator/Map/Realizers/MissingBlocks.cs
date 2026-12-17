using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>
/// Missing blocks of a slab or wall: which missing faces of a plane are gaps in it, and which panel such a gap stands in
/// for, so that what ends along it can reach as far as it does beside the slab or wall (see <see cref="NotchFillers"/>).
/// Pure and deterministic; engine-neutral, so any realizer may use it.
/// </summary>
/// <remarks>
/// <para>
/// A position is a 1×1 face of one plane, addressed by the cell on its plus side. It has a panel
/// (<see cref="NotchFillers.PanelHalf"/>) or is missing: never set, cleared or cut by a hole. Each side of a missing
/// position is a panel (the position across has one, whether or not another panel runs between), else crossed (a
/// perpendicular panel touches that side, on either side of the plane), else open.
/// </para>
/// <para>
/// Pocket: missing positions connected across open sides. A position across an open side joins when it has a panel or
/// crossed side of its own; otherwise that side is a leak. A pocket counts as a gap when it has at most
/// <see cref="MaxPocketBlocks"/> positions, spans at most <see cref="MaxPocketHeight"/> layers, has no leak, and panels on
/// at least half of its sides. It counts as a whole or not at all, so no step appears inside a gap.
/// </para>
/// <para>
/// Single block: a missing position with a panel side also counts when it has no open side, or when it has exactly one,
/// the position across has no panel side, and either two or more of its own sides are panels or the position across has no
/// crossed side either. So a missing corner block of a platform counts though a wall leads on past it, and a wall that
/// merely leaves the platform does not count as bordering a gap.
/// </para>
/// <para>
/// A gap stands in for the thinnest panel on its panel sides; of equally thin ones, the one at the lowest X, then Y, then Z.
/// </para>
/// </remarks>
internal static class MissingBlocks
{
  /// <summary>Most positions of a pocket that counts as a gap.</summary>
  public const int MaxPocketBlocks = 4;

  /// <summary>Most layers such a pocket spans along Z; only a pocket in a wall can span more than one.</summary>
  public const int MaxPocketHeight = 3;

  /// <summary>
  /// How far, in cells along X and Y, a search reads faces from its position. The sides of a position beyond a full
  /// pocket are never read, so it equals <see cref="MaxPocketBlocks"/>.
  /// </summary>
  public const int Reach = MaxPocketBlocks;

  /// <summary>The same along Z, in a wall: it equals <see cref="MaxPocketHeight"/>.</summary>
  public const int ReachZ = MaxPocketHeight;

  /// <summary>Number of sides of a position.</summary>
  private const int SideCount = 4;

  /// <summary>What lies along one side of a missing position.</summary>
  private enum EnSide : byte
  {
    /// <summary>Neither of the others.</summary>
    Open,

    /// <summary>A perpendicular panel on either side of the plane, and no panel across.</summary>
    Crossed,

    /// <summary>The position across has a panel.</summary>
    Panel,
  }

  #region Public

  /// <summary>The panel a missing position stands in for.</summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="position">Cell on the plus side of the position's face.</param>
  /// <param name="normal">Normal of the plane: Z for a slab, X or Y for a wall.</param>
  /// <param name="panel">The panel's face (for its finishes); default when false.</param>
  /// <param name="half">Half its thickness, metres; 0 when false.</param>
  /// <returns>Whether the position is missing and part of a gap.</returns>
  public static bool TryGetPanel(LilMap map, ref SpaceAccessor faces, LilPoint position, EnDimension normal, out LilFace panel, out float half)
  {
    var best = default(ThinnestPanel);
    var isGap = !GapFaces.IsPanel(map, ref faces, position, normal)
      && (IsPocket(map, ref faces, position, normal, ref best) || IsSingle(map, ref faces, position, normal, ref best));
    (panel, half) = isGap ? (best.Face, best.Half) : (default, 0);
    return isGap;
  }

  #endregion

  #region Gaps

  /// <summary>Whether the pocket of a missing position counts as a gap; offers its panels to <paramref name="best"/>.</summary>
  private static bool IsPocket(LilMap map, ref SpaceAccessor faces, LilPoint position, EnDimension normal, ref ThinnestPanel best)
  {
    Span<LilPoint> pocket = stackalloc LilPoint[MaxPocketBlocks];
    pocket[0] = position;
    var count = 1;
    var (minZ, maxZ) = (position.Z, position.Z);
    var panelSides = 0;
    var closedSides = 0;
    for (var at = 0; at < count; at++)
    {
      for (var side = 0; side < SideCount; side++)
      {
        var across = Across(pocket[at], normal, side);
        switch (SideOf(map, ref faces, pocket[at], normal, side, out var face, out var half))
        {
          case EnSide.Panel:
            best.Offer(across, face, half);
            panelSides++;
            closedSides++;
            break;
          case EnSide.Crossed:
            closedSides++;
            break;
          default:
            if (pocket[..count].IndexOf(across) >= 0) break;
            // Full: whether the position across joins or is a leak, this is no gap (so its sides need no reading).
            (minZ, maxZ) = (Math.Min(minZ, across.Z), Math.Max(maxZ, across.Z));
            if (count == MaxPocketBlocks || maxZ - minZ >= MaxPocketHeight) return false;
            CountSides(map, ref faces, across, normal, out var panelsAcross, out var crossedAcross);
            if (panelsAcross + crossedAcross == 0) return false;
            pocket[count++] = across;
            break;
        }
      }
    }
    return panelSides > 0 && 2 * panelSides >= closedSides;
  }

  /// <summary>Whether a missing position counts as a single missing block; offers its panels to <paramref name="best"/>.</summary>
  private static bool IsSingle(LilMap map, ref SpaceAccessor faces, LilPoint position, EnDimension normal, ref ThinnestPanel best)
  {
    best = default; // without the panels of a pocket that did not count
    var panelSides = 0;
    LilPoint? beyond = null;
    for (var side = 0; side < SideCount; side++)
    {
      var across = Across(position, normal, side);
      switch (SideOf(map, ref faces, position, normal, side, out var face, out var half))
      {
        case EnSide.Panel:
          best.Offer(across, face, half);
          panelSides++;
          break;
        case EnSide.Open when beyond is not null:
          return false;
        case EnSide.Open:
          beyond = across;
          break;
      }
    }
    if (panelSides == 0) return false;
    if (beyond is not { } outside) return true;
    CountSides(map, ref faces, outside, normal, out var panelsOutside, out var crossedOutside);
    return panelsOutside == 0 && (panelSides >= 2 || crossedOutside == 0);
  }

  #endregion

  #region Sides

  /// <summary>The axis across a side: U for sides 0 and 1, V for 2 and 3.</summary>
  private static EnDimension AxisOf(EnDimension normal, int side) => side < 2 ? normal.GetU() : normal.GetV();

  /// <summary>The position across a side: −U, +U, −V, +V.</summary>
  private static LilPoint Across(LilPoint position, EnDimension normal, int side) =>
    position.Move(AxisOf(normal, side), side % 2 == 0 ? -1 : 1);

  /// <summary>What lies along a side of a position, with the panel's face across and half its thickness (else default, 0).</summary>
  private static EnSide SideOf(LilMap map, ref SpaceAccessor faces, LilPoint position, EnDimension normal, int side, out LilFace panel, out float half)
  {
    var across = Across(position, normal, side);
    half = GapFaces.Half(map, ref faces, across, normal, out panel);
    if (half > 0) return EnSide.Panel;
    panel = default;
    // The crossing faces belong to the cells on the plus side of the border, on both sides of the plane.
    var border = side % 2 == 0 ? position : across;
    var isCrossed = GapFaces.Crossing(map, ref faces, border, normal, AxisOf(normal, side), out _) > 0;
    return isCrossed ? EnSide.Crossed : EnSide.Open;
  }

  /// <summary>Count the panel and crossed sides of a position.</summary>
  private static void CountSides(LilMap map, ref SpaceAccessor faces, LilPoint position, EnDimension normal, out int panels, out int crossed)
  {
    (panels, crossed) = (0, 0);
    for (var side = 0; side < SideCount; side++)
    {
      var kind = SideOf(map, ref faces, position, normal, side, out _, out _);
      if (kind == EnSide.Panel) panels++;
      else if (kind == EnSide.Crossed) crossed++;
    }
  }

  #endregion
}
