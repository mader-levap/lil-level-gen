using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// A fully populated map for serialization, copy and comparison tests: every field of every map type
/// is non-default at least once (type-only records included), every nullable field is both set and
/// unset, every object list holds a removed object, coordinates go negative, and the grids span several
/// chunks in two live spaces. <c>MapFixtureTests</c> guards it: a new field fails that test until it is
/// set here too.
/// </summary>
/// <remarks>
/// Built through list appends and the internal raw writes, without the map editor. It is not required to
/// be structurally valid (links are plausible, but the validator may still report issues).
/// </remarks>
internal static class MapFixture
{
  /// <summary>Graph node realized by the root area.</summary>
  public static readonly Guid NodeId = new("00000000-0000-0000-0000-00000000a001");

  /// <summary>Graph edge realized by the live passage.</summary>
  public static readonly Guid EdgeId = new("00000000-0000-0000-0000-00000000e001");

  /// <summary>Graph POI realized by the live entity and required by the opening's lock.</summary>
  public static readonly Guid PoiId = new("00000000-0000-0000-0000-00000000c001");

  /// <summary>Create a new fully populated map (a fresh instance on every call).</summary>
  /// <returns>The map.</returns>
  public static LilMap CreateFullyPopulated()
  {
    var map = new LilMap();
    // String ids:            1                2                3               4       5       6          7         8         9           10                    11
    map.Strings.AddRange(["wall.interior", "slab.concrete", "plaster.white", "home", "flat", "kitchen", "simple", "storey", "prop.bed", "home.wall.straight", "railing.metal"]);

    map.BoundaryTypes.Add(new LilBoundaryType
    {
      Id = 1, Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable,
      Thickness = 0.2f, Key = 1,
    });
    map.BoundaryTypes.Add(new LilBoundaryType { Id = 2, Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = 0.3f, Key = 2 });
    map.BoundaryTypes.Add(new LilBoundaryType { Id = 3, Kind = EnBoundaryKind.Railing, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.05f, Key = 11 });
    map.Finishes.Add(new LilFinish { Id = 1, Key = 3 });

    AddSpaces(map);
    AddAreas(map);
    AddObjects(map);
    AddPieces(map);
    return map;
  }

  /// <summary>Space 1 (several chunks, negative coordinates), removed space 2, small space 3.</summary>
  private static void AddSpaces(LilMap map)
  {
    var block = new LilBox(new LilPoint(-18, -2, -3), new LilPoint(20, 4, 5));
    var main = new LilSpace { Id = 1, Bounds = block };
    main.FillCells(block, LilCell.Solid(1));
    main.WriteCell(new LilPoint(5, 5, 0), LilCell.OfFeature(1));
    main.FillFaces(new LilFaceRect(EnDimension.Z, 2, -18, -2, 20, 4), new LilFace(2, 0, 1, 0));
    main.WriteFace(new LilFaceRef(new LilPoint(3, 0, 0), EnDimension.X), new LilFace(1, 1, 1, 1));
    main.FillOwners(block, 2);
    main.WriteOwner(new LilPoint(5, 5, 0), 2);

    var removed = new LilSpace { Id = 2, Removed = true };

    var small = new LilSpace { Id = 3, Bounds = LilBox.FromCell(new LilPoint(100, 100, 10)) };
    small.WriteCell(new LilPoint(100, 100, 10), LilCell.Solid());
    small.WriteOwner(new LilPoint(100, 100, 10), 2);

    map.Spaces.AddRange([main, removed, small]);
  }

  /// <summary>Root (expanded), reserved finalized child, removed planned child.</summary>
  private static void AddAreas(LilMap map)
  {
    map.Areas.Add(new LilMapArea
    {
      Id = 1, SpaceId = 1, Bounds = new LilBox(new LilPoint(-18, -2, -3), new LilPoint(24, 8, 5)),
      Theme = 4, Subtheme = 5, Builder = 7, Seed = 123, Tags = [8], GraphNodeIds = [NodeId], ChildIds = [2, 3],
      State = EnAreaState.Expanded,
    });
    map.Areas.Add(new LilMapArea
    {
      Id = 2, ParentId = 1, Depth = 1, Priority = 2, SpaceId = 1, Role = EnAreaRole.Reserved, Zone = 6, Builder = 7, Seed = -5,
      State = EnAreaState.Finalized,
    });
    map.Areas.Add(new LilMapArea { Id = 3, Removed = true, ParentId = 1, Depth = 1, SpaceId = 1 });
  }

  /// <summary>One live and one removed object of each kind.</summary>
  private static void AddObjects(LilMap map)
  {
    var doorRect = new LilFaceRect(EnDimension.X, 3, 0, 0, 1, 2);
    map.Openings.Add(new LilOpening
    {
      Id = 1, SpaceId = 1, Rect = doorRect, Kind = EnOpeningKind.Doorway, Inset = new LilInset(0.1f, 0.05f, 0.1f, 0.2f),
      PassageId = 1, Locks = [new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = PoiId }], Secret = true,
      PassableFrom = EnOpeningPass.FromSideA,
    });
    map.Openings.Add(new LilOpening { Id = 2, Removed = true, SpaceId = 1, Rect = new LilFaceRect(EnDimension.Z, 2, -1, -1, 2, 2), Kind = EnOpeningKind.Hatch });

    map.Features.Add(new LilFeature { Id = 1, SpaceId = 1, Kind = EnFeatureKind.Stairs, Box = LilBox.FromCell(new LilPoint(5, 5, 0)), Direction = EnDir.E });
    map.Features.Add(new LilFeature
    {
      Id = 2, Removed = true, SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = new LilBox(new LilPoint(-6, -1, -3), new LilPoint(1, 1, 3)), Mount = EnMount.YPlus,
    });

    map.Passages.Add(new LilPassage
    {
      Id = 1, AreaA = 1, AreaB = 2, Region = new LilFaceRect(EnDimension.Y, -1, -4, 0, 3, 2), Kind = EnPassageKind.Portal,
      Direction = EnPassageDirection.OneWay, Required = true, Secret = true, GraphEdgeId = EdgeId, State = EnPassageState.Realized,
      OpeningIds = [1], FeatureIds = [1], PortalIds = [1],
    });
    map.Passages.Add(new LilPassage { Id = 2, Removed = true, AreaA = 1, AreaB = 2, Kind = EnPassageKind.Stairs });

    map.Portals.Add(new LilPortal
    {
      Id = 1, From = new LilPortalEnd(1, doorRect, EnFaceSide.A), To = new LilPortalEnd(3, new LilFaceRect(EnDimension.Y, 100, 100, 10, 2, 1), EnFaceSide.B),
      Turn = EnQuarterTurn.R90, Direction = EnPassageDirection.OneWay,
    });
    map.Portals.Add(new LilPortal { Id = 2, Removed = true, From = new LilPortalEnd(1, doorRect, EnFaceSide.B), To = new LilPortalEnd(1, doorRect, EnFaceSide.A) });

    map.Entities.Add(new LilEntity
    {
      Id = 1, Kind = EnEntityKind.Poi, Key = 9, SpaceId = 1, Position = new Vector3(1.5f, -0.5f, 0f),
      Rotation = new Quaternion(0f, 0f, 0.70710677f, 0.70710677f), Anchor = new LilPoint(1, -1, 0), Mount = EnMount.Floor, PoiId = PoiId,
    });
    map.Entities.Add(new LilEntity { Id = 2, Removed = true, Kind = EnEntityKind.Prop, Key = 9, SpaceId = 1, Anchor = new LilPoint(-2, -1, 0) });
  }

  /// <summary>Pieces covering every source shape.</summary>
  private static void AddPieces(LilMap map)
  {
    map.Pieces.Add(new LilPiece
    {
      AssetKey = 10, Variant = 2, SpaceId = 1, Position = new Vector3(-3f, -1f, 0f), Rotation = new Quaternion(0f, 0f, 1f, 0f),
      Scale = new Vector3(1f, 2f, 1f), Source = new LilPieceSource(EnPieceSource.Cells, new LilBox(new LilPoint(-3, -1, 0), new LilPoint(1, 1, 3)), null, 0),
    });
    map.Pieces.Add(new LilPiece { AssetKey = 10, SpaceId = 1, Source = new LilPieceSource(EnPieceSource.Faces, null, new LilFaceRect(EnDimension.Z, 2, 0, 0, 3, 1), 0) });
    map.Pieces.Add(new LilPiece { AssetKey = 10, SpaceId = 1, Source = new LilPieceSource(EnPieceSource.Opening, null, null, 1) });
  }
}
