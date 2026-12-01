using System.Numerics;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Validator;

/// <summary>
/// Shared helpers of the stage 3 map validator tests: a valid editor-built map, validation with default
/// options and issue assertions.
/// </summary>
internal static class MapValidatorFixtures
{

  /// <summary>Boundary type indices of <see cref="CreateValidMap"/>.</summary>
  internal const ushort Wall = 1, Slab = 2;

  /// <summary>The doorway rect in the house's east wall (plane X = 4, Y 1, Z 0..1).</summary>
  internal static readonly LilFaceRect DoorRect = new(EnDimension.X, 4, 1, 0, 1, 2);

  /// <summary>
  /// A valid map built through the editor. Space 1: area House owning (0..3, 0..3, 0..1); a solid pillar at
  /// (0, 0, 0..1) with finish 1; an east wall on plane X = 4 (finish 1 inside); a slab on plane Z = 1;
  /// a free-standing ladder at (3, 3, 0..1); a doorway in the wall holding a portal to space 2, where area
  /// Annex owns (0..1, 0..1, 0..1); a prop at (1, 1, 0) with a piece.
  /// </summary>
  internal static LilMap CreateValidMap()
  {
    var editor = new LevelMapEditor(new LilMap(), 1);
    editor.AddSpace();
    editor.AddSpace();
    editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable, Thickness = 0.2f });
    editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = 0.2f });
    editor.AddFinish("plaster");
    var house = editor.AddArea(new LilAreaSpec { SpaceId = 1 });
    var annex = editor.AddArea(new LilAreaSpec { SpaceId = 2 });
    editor.FillOwners(1, Box(0, 0, 0, 3, 3, 1), house);
    editor.FillOwners(2, Box(0, 0, 0, 1, 1, 1), annex);
    editor.FillCells(1, Box(0, 0, 0, 0, 0, 1), LilCell.Solid(1));
    editor.FillFaces(1, new LilFaceRect(EnDimension.X, 4, 0, 0, 4, 2), new LilFace(Wall, 1, 0, 0));
    editor.FillFaces(1, new LilFaceRect(EnDimension.Z, 1, 1, 0, 3, 4), new LilFace(Slab, 0, 0, 0));
    editor.FillFaces(1, new LilFaceRect(EnDimension.Z, 1, 0, 1, 1, 3), new LilFace(Slab, 0, 0, 0));
    editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(3, 3, 0, 3, 3, 1) });
    editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = DoorRect, Kind = EnOpeningKind.Doorway });
    editor.AddPortal(new LilPortalSpec
    {
      From = new LilPortalEnd(1, DoorRect, EnFaceSide.A),
      To = new LilPortalEnd(2, new LilFaceRect(EnDimension.Y, 1, 0, 0, 1, 2), EnFaceSide.B),
    });
    var prop = editor.AddEntity(new LilEntitySpec { Kind = EnEntityKind.Prop, Key = "prop.chair", SpaceId = 1, Anchor = new LilPoint(1, 1, 0), Position = new Vector3(1.5f, 1.5f, 0.5f) });
    editor.Map.Pieces.Add(new LilPiece { AssetKey = editor.Intern("mesh.chair"), SpaceId = 1, Position = new Vector3(1.5f, 1.5f, 0.5f), Source = new LilPieceSource(EnPieceSource.Entity, null, null, prop) });
    return editor.Map;
  }

  /// <summary>Box from min and max corner (both inclusive).</summary>
  internal static LilBox Box(int x0, int y0, int z0, int x1, int y1, int z1) =>
    new(new LilPoint(x0, y0, z0), new LilPoint(x1 - x0 + 1, y1 - y0 + 1, z1 - z0 + 1));

  /// <summary>Validates with the default options (cap 20).</summary>
  internal static LilResult Validate(LilMap map) => new MapValidator(map, CnfValidMapOpt.Default).Validate();

  /// <summary>Asserts the result failed with exactly one issue, of the given code and subjects.</summary>
  internal static void AssertSingleIssue(LilResult result, EnIssueCode code, params LilIssueSubject[] subjects)
  {
    Assert.False(result.Success);
    var issue = Assert.Single(result.Issues);
    Assert.Equal(code, issue.Code);
    Assert.Equal(subjects, issue.Subjects);
  }

  /// <summary>Asserts there are exactly <paramref name="count"/> issues, all of the given code.</summary>
  internal static void AssertOnlyCode(LilResult result, EnIssueCode code, int count)
  {
    Assert.Equal(count, result.Issues.Count);
    Assert.All(result.Issues, issue => Assert.Equal(code, issue.Code));
  }
}
