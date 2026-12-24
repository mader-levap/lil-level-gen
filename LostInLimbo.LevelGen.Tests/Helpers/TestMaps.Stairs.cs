using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>The storey of the staircase tests.</summary>
internal static partial class TestMaps
{
  /// <summary>
  /// A storey for staircases: space 1, area Hall owning (−2..9, −2..9, 0..2 × height − 1), 0.25 m slabs on plane Z = 0
  /// and on plane Z = height over the whole hall (so floors lie 0.125 m above both planes and the rise is the storey's
  /// height). Staircases are added by the tests.
  /// </summary>
  public static class Stairs
  {
    /// <summary>World seed of the editor.</summary>
    public const long WorldSeed = 31;

    /// <summary>The space and the area.</summary>
    public const int Space = 1, Hall = 1;

    /// <summary>Slab thickness, meters.</summary>
    public const float SlabThickness = 0.25f;

    /// <summary>Boundary type index of the slab.</summary>
    public const ushort Slab = 1;

    /// <summary>The hall's first cell on X and Y, and its size on each.</summary>
    public const int HallMin = -2, HallSize = 12;

    /// <summary>Storey height of <see cref="Create"/>, cells.</summary>
    public const int DefaultHeight = 3;

    /// <summary>Create the map with a storey of the default height.</summary>
    public static LilMap Create() => CreateEditor(DefaultHeight).Map;

    /// <summary>Create an editor over a storey of a height (cells).</summary>
    public static LevelMapEditor CreateEditor(int height)
    {
      var editor = new LevelMapEditor(new LilMap(), WorldSeed);
      editor.AddSpace();
      editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "slab", Kind = EnBoundaryKind.Slab, Flags = SolidMountable, Thickness = SlabThickness });
      editor.AddArea(new LilAreaSpec { SpaceId = Space });
      editor.FillOwners(Space, new LilBox(new LilPoint(HallMin, HallMin, 0), new LilPoint(HallSize, HallSize, 2 * height)), Hall);
      foreach (var plane in new[] { 0, height })
        editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, plane, HallMin, HallMin, HallSize, HallSize), new LilFace(Slab, 0, 0, 0));
      return editor;
    }

    /// <summary>A staircase spec in the hall.</summary>
    public static LilFeatureSpec Spec(EnFeatureShape shape, LilBox box, EnDir direction) =>
      new() { SpaceId = Space, Kind = EnFeatureKind.Stairs, Box = box, Direction = direction, Shape = shape };
  }
}
