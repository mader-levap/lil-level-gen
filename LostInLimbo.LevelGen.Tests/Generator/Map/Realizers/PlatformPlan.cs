using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>
/// A platform on the plane Z = 0 with walls, built from a drawn plan. Lines alternate between wall lines and cell lines,
/// and so do the characters in a line: cell (x, y) is at line 2y + 1, character 2x + 1; a <c>-</c> or <c>|</c> between two
/// cells is a wall, anything else none. Cells: <c>#</c> slab, <c>t</c> thin slab, <c>x</c> missing and expected to stand
/// in for a slab, <c>.</c> missing and expected not to, a space missing and outside the platform.
/// </summary>
internal sealed class PlatformPlan
{
  /// <summary>Thicknesses, metres: walls, slabs, thin slabs.</summary>
  public const float Wall = 0.5f, Slab = 0.4f, ThinSlab = 0.2f;

  /// <summary>The editor; space 1 owns 40×40×16 cells around the platform.</summary>
  public LevelMapEditor Editor { get; } = new(new LilMap(), 1);

  /// <summary>The map.</summary>
  public LilMap Map => Editor.Map;

  /// <summary>The space.</summary>
  public LilSpace Space => Map.Spaces[0];

  /// <summary>The wall type.</summary>
  public ushort WallType { get; }

  /// <summary>The slab type.</summary>
  public ushort SlabType { get; }

  /// <summary>The thin slab type.</summary>
  public ushort ThinType { get; }

  /// <summary>Finish of both wall sides.</summary>
  public ushort WallFinish { get; }

  /// <summary>Bottom finish of slabs.</summary>
  public ushort Bottom { get; }

  /// <summary>Top finish of slabs.</summary>
  public ushort Top { get; }

  /// <summary>Bottom finish of thin slabs.</summary>
  public ushort ThinBottom { get; }

  /// <summary>Top finish of thin slabs.</summary>
  public ushort ThinTop { get; }

  /// <summary>Positions drawn as <c>x</c>, placed.</summary>
  public HashSet<LilPoint> Gaps { get; } = [];

  /// <summary>Every position of the plan with a margin of 3 around it, placed.</summary>
  public List<LilPoint> Positions { get; } = [];

  /// <summary>Quarter turns of the placement.</summary>
  private readonly int _turns;

  /// <summary>Added to turned positions.</summary>
  private readonly LilPoint _origin;

  /// <summary>Build a plan.</summary>
  /// <param name="lines">The drawn lines.</param>
  /// <param name="turns">Quarter turns about the origin.</param>
  /// <param name="holes">Whether cells drawn as missing are slab cut by a 1×1 hole instead of open.</param>
  /// <param name="standing">Whether walls stand on the platform instead of hanging under it.</param>
  /// <param name="origin">Added to every turned position (Z 0).</param>
  public PlatformPlan(string[] lines, int turns = 0, bool holes = false, bool standing = false, LilPoint origin = default)
  {
    (_turns, _origin) = (turns, origin);
    var area = Editor.AddArea(new LilAreaSpec { SpaceId = Editor.AddSpace(), Tags = ["s.room"] });
    Editor.FillOwners(1, new LilBox(new LilPoint(origin.X - 20, origin.Y - 20, -8), new LilPoint(40, 40, 16)), area);
    (WallType, SlabType, ThinType) =
      (Type("wall", EnBoundaryKind.Wall, Wall), Type("slab", EnBoundaryKind.Slab, Slab), Type("slab.thin", EnBoundaryKind.Slab, ThinSlab));
    (WallFinish, Bottom, Top) = (Editor.AddFinish("wall"), Editor.AddFinish("bottom"), Editor.AddFinish("top"));
    (ThinBottom, ThinTop) = (Editor.AddFinish("thin.bottom"), Editor.AddFinish("thin.top"));
    var (width, height) = ((lines.Max(line => line.Length) - 1) / 2, (lines.Length - 1) / 2);
    for (var y = -3; y < height + 3; y++)
    for (var x = -3; x < width + 3; x++)
    {
      var position = At(x, y);
      Positions.Add(position);
      var cell = CharAt(lines, 2 * x + 1, 2 * y + 1);
      var isHole = holes && (cell is 'x' or '.');
      if (cell == 'x') Gaps.Add(position);
      if (cell == '#' || isHole) SetSlab(position, SlabType);
      if (cell == 't') SetSlab(position, ThinType);
      if (isHole) CutHole(position);
      if (CharAt(lines, 2 * x, 2 * y + 1) == '|') AddWall(At(x - 1, y), position, standing);
      if (CharAt(lines, 2 * x + 1, 2 * y) == '-') AddWall(At(x, y - 1), position, standing);
    }
  }

  /// <summary>Where a cell of the plan is placed.</summary>
  public LilPoint At(int x, int y)
  {
    for (var turn = 0; turn < _turns; turn++) (x, y) = (-y - 1, x);
    return new LilPoint(_origin.X + x, _origin.Y + y, 0);
  }

  /// <summary>Set the platform's face at a placed position (type 0 clears it).</summary>
  public void SetSlab(LilPoint position, ushort type) => Editor.SetFace(1, new LilFaceRef(position, EnDimension.Z),
    type == 0 ? default : type == ThinType ? new LilFace(type, ThinBottom, ThinTop, 0) : new LilFace(type, Bottom, Top, 0));

  /// <summary>Cut a 1×1 hole into the platform at a placed position; returns its id.</summary>
  public int CutHole(LilPoint position) => Editor.AddOpening(new LilOpeningSpec
  {
    SpaceId = 1, Rect = LilFaceRect.FromFace(new LilFaceRef(position, EnDimension.Z)), Kind = EnOpeningKind.Hole,
  });

  /// <summary>Add a wall face, one storey high, between two neighbouring placed positions.</summary>
  public void AddWall(LilPoint a, LilPoint b, bool standing, ushort? type = null) =>
    Editor.SetFace(1, new LilFaceRef(new LilPoint(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), standing ? 0 : -1),
      a.X != b.X ? EnDimension.X : EnDimension.Y), new LilFace(type ?? WallType, WallFinish, WallFinish, 0));

  /// <summary>Add a boundary type.</summary>
  public ushort Type(string key, EnBoundaryKind kind, float thickness) => Editor.AddBoundaryType(new LilBoundaryTypeSpec
  {
    Key = key, Kind = kind, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = thickness,
  });

  /// <summary>A random square platform: slabs (some thin) with missing positions, and walls on random cell borders.</summary>
  /// <param name="random">The random source.</param>
  /// <param name="size">Cells along X and Y.</param>
  /// <param name="origin">Added to every position.</param>
  /// <param name="wallsInTen">Walls on ten cell borders, on average.</param>
  public static PlatformPlan Random(Random random, int size, LilPoint origin = default, int wallsInTen = 5)
  {
    var lines = new string[2 * size + 1];
    for (var line = 0; line < lines.Length; line++)
    {
      var chars = new char[2 * size + 1];
      for (var column = 0; column < chars.Length; column++)
      {
        chars[column] = (line % 2, column % 2) switch
        {
          (1, 1) => random.Next(10) switch { < 5 => '#', < 7 => 't', _ => ' ' },
          (0, 1) => random.Next(10) < wallsInTen ? '-' : ' ',
          (1, 0) => random.Next(10) < wallsInTen ? '|' : ' ',
          _ => '+',
        };
      }
      lines[line] = new string(chars);
    }
    return new PlatformPlan(lines, origin: origin);
  }

  /// <summary>A character of the plan; a space outside it.</summary>
  private static char CharAt(string[] lines, int column, int line) =>
    line >= 0 && line < lines.Length && column >= 0 && column < lines[line].Length ? lines[line][column] : ' ';
}
