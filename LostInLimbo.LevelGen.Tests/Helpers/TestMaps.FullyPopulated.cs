using System.Numerics;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>The fully populated map of the serialization, copy and comparison tests.</summary>
internal static partial class TestMaps
{
  /// <summary>
  /// A valid map in which every field of every map type is non-default at least once, every nullable field
  /// is both set and unset, every object list holds a removed object, coordinates go negative, and the grids
  /// of space 1 span several chunks. <c>TestMapsTests</c> guards it: a new field fails that test until it is
  /// set here too.
  /// </summary>
  /// <remarks>
  /// <para>
  /// Space 1 (a flat): root Flat (1, theme "home", subtheme "flat", builder "simple", tag "s.storey", expanded)
  /// with children Kitchen (2, zone "kitchen", priority 2, own degeneration, planned) owning (−18..−1, −2..1, 0..1), Hall (3,
  /// planned) owning (0..3, −2..1, 0..1), Duct (4, reserved) owning the rock below both, (−18..3, −2..1, −3..−1),
  /// a removed child (5), and Annex (6, building at stage 2) in space 3 owning (100..101, 100..101, 10).
  /// </para>
  /// <para>
  /// Geometry: solid rock (material 1) under the flat, capped by a plastered slab on plane Z = 0; a wall on
  /// plane X = 0 between kitchen and hall with a secret, locked, one-way doorway (<see cref="DoorRect"/>)
  /// realizing Door passage 1 (Kitchen → Hall); the kitchen's south wall (plane Y = −2, dominant side B) with an inset, dressed window
  /// and its north wall (plane Y = 2), a facade of the flat, holding a ladder (mount YPlus) and a doorway nobody can pass; stairs in the hall linked to the planned
  /// Stairs passage 2; a two-face portal from the hall's east edge to the annex (quarter turn) realizing Portal
  /// passage 3. Entities: a floor-mounted, rotated POI chest in the kitchen and a bed, bound (link 1); a rotated cup on
  /// the bed's top surface (entity 3).
  /// Revisions: areas at 0, geometry at 1, objects and tombstones at 2, pieces at 3, so chunk stamps differ.
  /// Pieces from cells, faces and an opening.
  /// </para>
  /// <para>
  /// Tombstones come from the editor's removal helpers. Space 2 is removed. The removed portal is given a
  /// one-way direction after removal, since removed objects are not validated.
  /// </para>
  /// </remarks>
  public static class FullyPopulated
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 123;

    /// <summary>Graph nodes realized by Kitchen, Hall and Annex.</summary>
    public static readonly Guid KitchenNode = new("00000000-0000-0000-0000-00000000a001"),
      HallNode = new("00000000-0000-0000-0000-00000000a002"),
      AnnexNode = new("00000000-0000-0000-0000-00000000a003");

    /// <summary>Graph edge realized by the door passage.</summary>
    public static readonly Guid EdgeId = new("00000000-0000-0000-0000-00000000e001");

    /// <summary>Graph POI realized by the chest and required by the doorway's lock.</summary>
    public static readonly Guid PoiId = new("00000000-0000-0000-0000-00000000c001");

    /// <summary>Area ids.</summary>
    public const int Flat = 1, Kitchen = 2, Hall = 3, Duct = 4, RemovedArea = 5, Annex = 6;

    /// <summary>Space ids (space 2 is removed).</summary>
    public const int MainSpace = 1, RemovedSpace = 2, AnnexSpace = 3;

    /// <summary>The doorway between kitchen and hall (plane X = 0, y −1, z 0..1).</summary>
    public static readonly LilFaceRect DoorRect = new(EnDimension.X, 0, -1, 0, 1, 2);

    /// <summary>The window in the kitchen's south wall (plane Y = −2, x −12..−11, z 1).</summary>
    public static readonly LilFaceRect WindowRect = new(EnDimension.Y, -2, -12, 1, 2, 1);

    /// <summary>The kitchen's north wall, a facade of the flat facing north (plane Y = 2, x −18..−1, z 0..1).</summary>
    public static readonly LilFaceRect FacadeRect = new(EnDimension.Y, 2, -18, 0, 18, 2);

    /// <summary>Create the map.</summary>
    public static LilMap Create() => CreateEditor().Map;

    /// <summary>Create an editor over a fresh map.</summary>
    public static LevelMapEditor CreateEditor()
    {
      var editor = new LevelMapEditor(new LilMap { Degeneration = 0.5f, Wear = 0.75f }, WorldSeed);
      AddSpacesAndAreas(editor);
      editor.BeginRevision();
      AddGeometry(editor);
      editor.BeginRevision();
      AddObjects(editor);
      AddTombstones(editor);
      editor.BeginRevision();
      AddPieces(editor);
      editor.MarkRealized();
      return editor;
    }

    /// <summary>Spaces 1–3 (2 removed later), the area tree and its ownership.</summary>
    private static void AddSpacesAndAreas(LevelMapEditor editor)
    {
      editor.AddSpace();
      editor.AddSpace();
      editor.AddSpace();
      editor.AddArea(new LilAreaSpec
      {
        SpaceId = MainSpace, Theme = "home", Subtheme = "flat", Builder = "simple", Tags = ["s.storey"], GraphNodeIds = [KitchenNode, HallNode, AnnexNode], PoiIds = [PoiId],
      });
      editor.AddArea(new LilAreaSpec { SpaceId = MainSpace, ParentId = Flat, Priority = 2, Zone = "kitchen", Degeneration = 0.25f, Wear = 0.125f, GraphNodeIds = [KitchenNode], PoiIds = [PoiId] });
      editor.AddArea(new LilAreaSpec { SpaceId = MainSpace, ParentId = Flat, GraphNodeIds = [HallNode] });
      editor.AddArea(new LilAreaSpec { SpaceId = MainSpace, ParentId = Flat, Role = EnAreaRole.Reserved });
      editor.AddArea(new LilAreaSpec { SpaceId = MainSpace, ParentId = Flat });
      editor.AddArea(new LilAreaSpec { SpaceId = AnnexSpace, ParentId = Flat, GraphNodeIds = [AnnexNode] });
      editor.FillOwners(MainSpace, Box(-18, -2, 0, -1, 1, 1), Kitchen);
      editor.FillOwners(MainSpace, Box(0, -2, 0, 3, 1, 1), Hall);
      editor.FillOwners(MainSpace, Box(-18, -2, -3, 3, 1, -1), Duct);
      editor.FillOwners(AnnexSpace, Box(100, 100, 10, 101, 101, 10), Annex);
      editor.AdvanceArea(Annex);
      editor.AdvanceArea(Annex);
    }

    /// <summary>Rock, slab and walls of space 1.</summary>
    private static void AddGeometry(LevelMapEditor editor)
    {
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "wall.interior", Kind = EnBoundaryKind.Wall, Flags = SolidMountable, Thickness = 0.2f,
      });
      var slab = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab.concrete", Kind = EnBoundaryKind.Slab, Flags = Solid, Thickness = 0.3f });
      var plaster = editor.AddFinish("plaster.white");
      // A flat surface-only entity type with an asymmetric box, so the table carries every field kind.
      editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "decal.stain", Box = new(new Vector3(-0.5f, -0.25f, 0f), new Vector3(0.5f, 0.75f, 0f)), Occupancy = EnOccupancy.Surface,
      });
      editor.FillCells(MainSpace, Box(-18, -2, -3, 3, 1, -1), LilCell.Solid(1));
      editor.FillFaces(MainSpace, new LilFaceRect(EnDimension.Z, 0, -18, -2, 22, 4), new LilFace(slab, 0, plaster, 0));
      // The landing the stairs (x 1..2, rising east) arrive on: one storey up, beyond their far end.
      editor.FillFaces(MainSpace, new LilFaceRect(EnDimension.Z, 1, 3, 0, 1, 1), new LilFace(slab, 0, plaster, 0));
      editor.FillFaces(MainSpace, new LilFaceRect(EnDimension.X, 0, -2, 0, 4, 2), new LilFace(wall, plaster, plaster, 0));
      editor.FillFaces(MainSpace, new LilFaceRect(EnDimension.Y, -2, -18, 0, 18, 2), new LilFace(wall, 0, plaster, 0) { Dominant = EnFaceSide.B });
      editor.FillFaces(MainSpace, FacadeRect, new LilFace(wall, plaster, 0, 0));
      editor.SetFacades(Flat, [new LilFacade { Rect = FacadeRect, Front = EnFaceSide.B, Bays = [3, 3, 3, 3, 2, 2, 2] }]);
    }

    /// <summary>Passages, openings, features, the portal and entities, all live.</summary>
    private static void AddObjects(LevelMapEditor editor)
    {
      var door = editor.AddPassage(new LilPassageSpec
      {
        AreaA = Kitchen, AreaB = Hall, Region = DoorRect, Kind = EnPassageKind.Door, Direction = EnPassageDirection.OneWay,
        Required = true, Secret = true, GraphEdgeId = EdgeId,
      });
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = MainSpace, Rect = DoorRect, Kind = EnOpeningKind.Doorway, PassageId = door, Secret = true, PassableFrom = EnOpeningPass.FromSideA,
        Locks = [new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = PoiId }],
      });
      editor.MarkPassageRealized(door);
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = MainSpace, Rect = WindowRect, Kind = EnOpeningKind.Window, Inset = new LilInset(0.1f, 0.05f, 0.2f, 0.1f),
        Frame = new LilInset(0.05f, 0.03f, 0.06f, 0.04f), FrameProtrusion = 0.03f,
        Asset = "home.window", Front = EnFaceSide.B, Mirrored = true, DressingFront = "home.curtain", DressingBack = "home.shutter",
        DressingFrontDepth = 0.04f, DressingBackDepth = 0.05f,
      });
      editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = MainSpace, Rect = new LilFaceRect(EnDimension.Y, 2, -8, 0, 1, 2), Kind = EnOpeningKind.Doorway, PassableFrom = EnOpeningPass.None,
      });

      var stairs = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Kitchen, Kind = EnPassageKind.Stairs });
      editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = MainSpace, Kind = EnFeatureKind.Stairs, Box = Box(1, 0, 0, 2, 0, 1), Direction = EnDir.E, Shape = EnFeatureShape.Straight, PassageId = stairs,
        OuterMin = new Vector3(0f, 0.05f, 0f), OuterMax = new Vector3(2f, 0.95f, 2f),
        InnerMin = new Vector3(0f, 0.1f, 0f), InnerMax = new Vector3(2f, 0.9f, 2f),
      });
      editor.AddFeature(new LilFeatureSpec { SpaceId = MainSpace, Kind = EnFeatureKind.Ladder, Box = Box(-10, 1, 0, -10, 1, 1), Mount = EnMount.YPlus });

      var portalPassage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Annex, Kind = EnPassageKind.Portal });
      editor.AddPortal(new LilPortalSpec
      {
        From = new LilPortalEnd(MainSpace, new LilFaceRect(EnDimension.X, 4, -1, 0, 1, 2), EnFaceSide.A),
        To = new LilPortalEnd(AnnexSpace, new LilFaceRect(EnDimension.Y, 100, 100, 10, 2, 1), EnFaceSide.B),
        Turn = EnQuarterTurn.R90,
        PassageId = portalPassage,
      });
      editor.MarkPassageRealized(portalPassage);

      editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Poi, Type = EntityType(editor, "poi.chest"), SpaceId = MainSpace, Anchor = new LilPoint(-5, -1, 0), Mount = EnMount.Floor,
        Position = new Vector3(-4.5f, -0.5f, 0f), Rotation = new Quaternion(0f, 0f, 0.70710677f, 0.70710677f), PoiId = PoiId,
      });
      var bed = editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = BedType(editor), SpaceId = MainSpace, Anchor = new LilPoint(-3, 0, 0), Position = new Vector3(-2.5f, 0.5f, 0.5f),
        Variant = 1,
      });
      editor.AddLink(new LilObjectLinkSpec { Kind = EnObjectLinkKind.Bound, A = LilMapObjectRef.Entity(1), B = LilMapObjectRef.Entity(bed) });
      var cup = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "prop.cup", Box = new(new Vector3(-0.05f, -0.05f, 0f), new Vector3(0.05f, 0.05f, 0.1f)), Occupancy = EnOccupancy.Body,
        InnerBox = new(new Vector3(-0.04f, -0.04f, 0f), new Vector3(0.04f, 0.04f, 0.1f)),
        MapCollisions = [new(new Vector3(-0.05f, -0.06f, 0f), new Vector3(0.07f, 0.05f, 0.15f)), new(new Vector3(0f, 0f, 0.2f), new Vector3(0.05f, 0.05f, 0.3f), true)],
        RestFaces = EnRestFaces.Bottom | EnRestFaces.Top,
      });
      editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = cup, SpaceId = MainSpace, Anchor = new LilPoint(-3, 0, 0), Position = new Vector3(-2.5f, 0.5f, 1f),
        Rotation = new Quaternion(0f, 0f, 0.70710677f, 0.70710677f), Support = bed,
      });
      editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = cup, SpaceId = MainSpace, Anchor = new LilPoint(-3, 0, 0), Position = new Vector3(-2.5f, 0.5f, 0.5f) + BedHold, Support = bed, Hold = 1,
      });
    }

    /// <summary>The second of the two places at which the bed holds something.</summary>
    private static readonly Vector3 BedHold = new(0.15f, 0.1f, 0.2f);

    /// <summary>The bed's type: the default entity box with its whole top as an open surface, and two holds.</summary>
    private static ushort BedType(LevelMapEditor editor) =>
      editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "prop.bed", Box = new(DefaultEntityBox.Min, DefaultEntityBox.Max), Occupancy = EnOccupancy.Body,
        Surfaces = [new LilEntitySurface(new Vector3(-0.25f, -0.25f, 0.5f), new Vector3(0.25f, 0.25f, 0.5f))],
        Holds = [Vector3.Zero, BedHold],
      });

    /// <summary>One removed object of every kind, made by the removal helpers.</summary>
    private static void AddTombstones(LevelMapEditor editor)
    {
      editor.RemoveSpace(RemovedSpace);
      editor.RemoveArea(RemovedArea);
      editor.RemoveOpening(editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = MainSpace, Rect = new LilFaceRect(EnDimension.Y, -2, -6, 1, 1, 1), Kind = EnOpeningKind.Window,
      }));
      editor.RemoveFeature(editor.AddFeature(new LilFeatureSpec { SpaceId = MainSpace, Kind = EnFeatureKind.Ladder, Box = Box(0, 1, 0, 0, 1, 1) }));
      editor.RemovePassage(editor.AddPassage(new LilPassageSpec { AreaA = Kitchen, AreaB = Hall, Kind = EnPassageKind.Open }));
      var portal = editor.AddPortal(new LilPortalSpec
      {
        From = new LilPortalEnd(MainSpace, new LilFaceRect(EnDimension.X, 4, 1, 0, 1, 2), EnFaceSide.A),
        To = new LilPortalEnd(AnnexSpace, new LilFaceRect(EnDimension.Y, 102, 100, 10, 2, 1), EnFaceSide.A),
        Turn = EnQuarterTurn.R90,
      });
      editor.RemovePortal(portal);
      editor.Map.Portals[portal - 1].Direction = EnPassageDirection.OneWay;
      var removedEntity = editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = BedType(editor), SpaceId = MainSpace, Anchor = new LilPoint(-2, -1, 0), Position = new Vector3(-1.5f, -0.5f, 0.5f),
      });
      // Unlinked first, so removing the entity does not take the bound chest and bed with it.
      editor.RemoveLink(editor.AddLink(new LilObjectLinkSpec
      {
        Kind = EnObjectLinkKind.Bound, A = LilMapObjectRef.Entity(removedEntity), B = LilMapObjectRef.Entity(2),
      }));
      editor.RemoveEntity(removedEntity);
    }

    /// <summary>Pieces from cells, faces and the doorway; one with every placement field set. The map is then marked realized.</summary>
    private static void AddPieces(LevelMapEditor editor)
    {
      const string asset = "home.wall.straight";
      var plasterFinish = editor.AddFinish("plaster.white"); // Already in the table: returns its index.
      editor.AddPiece(new LilPieceSpec
      {
        Key = asset, Variant = 2, SpaceId = MainSpace, Position = new Vector3(-3f, -1f, 0f), Rotation = new Quaternion(0f, 0f, 1f, 0f),
        Scale = new Vector3(1f, 2f, 1f), Source = new LilPieceSource(EnPieceSource.Cells, Box(-3, -1, 0, -3, -1, 1), null, 0),
        Materials = new LilPieceMaterials(plasterFinish, plasterFinish, plasterFinish), ColorSeed = -123456789,
        HiddenSides = EnPieceSides.MinX | EnPieceSides.MaxZ,
      });
      editor.AddPiece(new LilPieceSpec { Key = asset, SpaceId = MainSpace, Source = new LilPieceSource(EnPieceSource.Faces, null, WindowRect, 0) });
      editor.AddPiece(new LilPieceSpec { Key = asset, SpaceId = MainSpace, Source = new LilPieceSource(EnPieceSource.Opening, null, null, 1) });
    }
  }
}
