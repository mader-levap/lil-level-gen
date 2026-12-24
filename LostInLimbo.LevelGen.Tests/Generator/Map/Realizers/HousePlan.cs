using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>
/// A small house of wall and slab faces with some of them missing, placed in quarter turns. Faces are given in the
/// house's own frame; every method taking or returning placed addresses says so. A horizontal edge is named like the wall
/// face that would stand on it, a vertical edge by its lower vertex.
/// </summary>
internal sealed class HousePlan
{
  /// <summary>Thicknesses, meters: walls, thin walls, slabs, thin slabs.</summary>
  public const float Wall = 0.5f, ThinWall = 0.2f, Slab = 0.4f, ThinSlab = 0.2f;

  /// <summary>The editor; space 1 owns 40×40×24 cells around the house.</summary>
  public LevelMapEditor Editor { get; } = new(new LilMap(), 1);

  /// <summary>The map.</summary>
  public LilMap Map => Editor.Map;

  /// <summary>The space.</summary>
  public LilSpace Space => Map.Spaces[0];

  /// <summary>The wall, thin wall, slab and thin slab types.</summary>
  public ushort WallType { get; }

  /// <inheritdoc cref="WallType"/>
  public ushort ThinType { get; }

  /// <inheritdoc cref="WallType"/>
  public ushort SlabType { get; }

  /// <inheritdoc cref="WallType"/>
  public ushort ThinSlabType { get; }

  /// <summary>Finish of both sides of walls, and of thin walls.</summary>
  public ushort WallFinish { get; }

  /// <inheritdoc cref="WallFinish"/>
  public ushort ThinFinish { get; }

  /// <summary>Bottom finish of slabs.</summary>
  public ushort Bottom { get; }

  /// <summary>Top finish of slabs.</summary>
  public ushort Top { get; }

  /// <summary>Quarter turns of the placement.</summary>
  private readonly int _turns;

  /// <summary>Added to turned cells.</summary>
  private readonly LilPoint _origin;

  /// <summary>Build a house.</summary>
  /// <param name="whole">Every face of the whole house.</param>
  /// <param name="gaps">Those that are missing.</param>
  /// <param name="turns">Quarter turns about the origin.</param>
  /// <param name="holes">Whether missing faces are there but cut by a 1×1 hole, instead of open.</param>
  /// <param name="origin">Added to every turned cell.</param>
  public HousePlan(IEnumerable<LilFaceRef> whole, IEnumerable<LilFaceRef> gaps, int turns = 0, bool holes = false, LilPoint origin = default)
  {
    (_turns, _origin) = (turns, origin);
    var area = Editor.AddArea(new LilAreaSpec { SpaceId = Editor.AddSpace(), Tags = ["s.room"] });
    Editor.FillOwners(1, new LilBox(new LilPoint(origin.X - 20, origin.Y - 20, origin.Z - 12), new LilPoint(40, 40, 24)), area);
    (WallType, ThinType, SlabType) =
      (Type("wall", EnBoundaryKind.Wall, Wall), Type("wall.thin", EnBoundaryKind.Wall, ThinWall), Type("slab", EnBoundaryKind.Slab, Slab));
    ThinSlabType = Type("slab.thin", EnBoundaryKind.Slab, ThinSlab);
    (WallFinish, ThinFinish) = (Editor.AddFinish("wall"), Editor.AddFinish("wall.thin"));
    (Bottom, Top) = (Editor.AddFinish("bottom"), Editor.AddFinish("top"));
    var missing = gaps.ToHashSet();
    foreach (var face in whole)
    {
      if (missing.Contains(face) && !holes) continue;
      Set(At(face));
      if (missing.Contains(face)) CutHole(At(face));
    }
  }

  #region House frame

  /// <summary>A face ⊥X or ⊥Y (the cell on its plus side), or the horizontal edge at its foot.</summary>
  public static LilFaceRef X(int x, int y, int z) => new(new LilPoint(x, y, z), EnDimension.X);

  /// <inheritdoc cref="X"/>
  public static LilFaceRef Y(int x, int y, int z) => new(new LilPoint(x, y, z), EnDimension.Y);

  /// <summary>A slab face under a cell.</summary>
  public static LilFaceRef Z(int x, int y, int z) => new(new LilPoint(x, y, z), EnDimension.Z);

  /// <summary>The outer walls of a house of cells (0.., 0..) on the given layers.</summary>
  public static IEnumerable<LilFaceRef> Walls(int minZ, int sizeZ, int sizeX = 3, int sizeY = 3)
  {
    for (var z = minZ; z < minZ + sizeZ; z++)
    {
      for (var y = 0; y < sizeY; y++)
      {
        yield return X(0, y, z);
        yield return X(sizeX, y, z);
      }
      for (var x = 0; x < sizeX; x++)
      {
        yield return Y(x, 0, z);
        yield return Y(x, sizeY, z);
      }
    }
  }

  /// <summary>A slab of cells (0.., 0..) on a plane.</summary>
  public static IEnumerable<LilFaceRef> SlabOn(int z, int sizeX = 3, int sizeY = 3) =>
    from y in Enumerable.Range(0, sizeY) from x in Enumerable.Range(0, sizeX) select Z(x, y, z);

  /// <summary>
  /// A wall on x = 3, 5 high, with a hole from y = 2 and z = -4; behind it, against the hole's lower corner, a floor beside
  /// the hole and a wall below it meet, so each is in line with one side of the hole.
  /// </summary>
  public static HousePlan WallHole(int sizeY, int sizeZ, bool isThin = false, LilPoint origin = default)
  {
    var facade = from y in Enumerable.Range(0, sizeY + 3) from z in Enumerable.Range(-5, 5) select X(3, y, z);
    var floor = from x in Enumerable.Range(0, 3) from y in Enumerable.Range(0, 2) select Z(x, y, -4);
    var wall = Enumerable.Range(0, 3).Select(x => Y(x, 2, -5)).ToList();
    var hole = from y in Enumerable.Range(2, sizeY) from z in Enumerable.Range(-4, sizeZ) select X(3, y, z);
    var plan = new HousePlan(facade.Concat(floor).Concat(wall), hole, origin: origin);
    if (isThin) foreach (var face in wall) plan.Set(plan.At(face), thin: true);
    return plan;
  }

  /// <summary>A whole house: floor, walls of a height, and a roof on Z = 0.</summary>
  public static IEnumerable<LilFaceRef> House(int sizeX = 3, int sizeY = 3, int height = 2) =>
    Walls(-height, height, sizeX, sizeY).Concat(SlabOn(-height, sizeX, sizeY)).Concat(SlabOn(0, sizeX, sizeY));

  #endregion

  #region Placement

  /// <summary>Where a cell is placed.</summary>
  private LilPoint Cell(LilPoint cell)
  {
    var (x, y) = (cell.X, cell.Y);
    for (var turn = 0; turn < _turns; turn++) (x, y) = (-y - 1, x);
    return new LilPoint(_origin.X + x, _origin.Y + y, _origin.Z + cell.Z);
  }

  /// <summary>Where a face, or the edge at its foot, is placed.</summary>
  public LilFaceRef At(LilFaceRef face)
  {
    var above = Cell(face.Cell);
    if (face.Axis == EnDimension.Z) return new LilFaceRef(above, EnDimension.Z);
    var below = Cell(face.Cell.Move(face.Axis, -1));
    return new LilFaceRef(new LilPoint(Math.Max(above.X, below.X), Math.Max(above.Y, below.Y), above.Z), above.X != below.X ? EnDimension.X : EnDimension.Y);
  }

  /// <summary>Where a vertex is placed.</summary>
  public LilPoint Vertex(LilPoint vertex)
  {
    var (x, y) = (vertex.X, vertex.Y);
    for (var turn = 0; turn < _turns; turn++) (x, y) = (-y, x);
    return new LilPoint(_origin.X + x, _origin.Y + y, _origin.Z + vertex.Z);
  }

  #endregion

  #region Editing (placed addresses)

  /// <summary>Set a placed face: a wall or a slab, thin when asked.</summary>
  public void Set(LilFaceRef face, bool thin = false) => Editor.SetFace(1, face, face.Axis == EnDimension.Z
    ? new LilFace(thin ? ThinSlabType : SlabType, Bottom, Top, 0)
    : thin ? new LilFace(ThinType, ThinFinish, ThinFinish, 0) : new LilFace(WallType, WallFinish, WallFinish, 0));

  /// <summary>Clear a placed face.</summary>
  public void Clear(LilFaceRef face) => Editor.SetFace(1, face, default);

  /// <summary>Whether a placed face has a boundary.</summary>
  public bool IsSet(LilFaceRef face) => Space.GetFace(face).BoundaryType != 0;

  /// <summary>Cut a 1×1 hole into a placed face; returns its id.</summary>
  public int CutHole(LilFaceRef face) => Editor.AddOpening(new LilOpeningSpec
  {
    SpaceId = 1, Rect = LilFaceRect.FromFace(face), Kind = EnOpeningKind.Hole,
  });

  /// <summary>Add a boundary type.</summary>
  private ushort Type(string key, EnBoundaryKind kind, float thickness) => Editor.AddBoundaryType(new LilBoundaryTypeSpec
  {
    Key = key, Kind = kind, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = thickness,
  });

  #endregion

  /// <summary>A random face of a 5×5 house of a height, in the house's frame: mostly of its outer walls, else a partition's or a slab's.</summary>
  public static LilFaceRef RandomFace(Random random, int height)
  {
    const int size = 5;
    var z = random.Next(-height, 0);
    return random.Next(10) switch
    {
      < 6 => Outer(random.Next(4), random.Next(size), z),
      6 => X(random.Next(1, size), random.Next(size), z),
      7 => Y(random.Next(size), random.Next(1, size), z),
      _ => Z(random.Next(size), random.Next(size), random.Next(2) == 0 ? 0 : -height),
    };
  }

  /// <summary>A face of the outer walls of a 5×5 house, by side (min X, max X, min Y, max Y).</summary>
  private static LilFaceRef Outer(int side, int along, int z) => side switch
  {
    0 => X(0, along, z), 1 => X(5, along, z), 2 => Y(along, 0, z), _ => Y(along, 5, z),
  };

  /// <summary>
  /// A random house of 5×5 cells with partitions: outer walls mostly there, some thin, with gaps,
  /// slabs with a few blocks missing, and sometimes blocks of slab outside.
  /// </summary>
  /// <param name="random">The random source.</param>
  /// <param name="height">Layers.</param>
  /// <param name="origin">Added to every cell.</param>
  /// <param name="thinSlabs">Whether some blocks of slab are thin, and some single blocks of wall missing halfway up.</param>
  public static HousePlan Random(Random random, int height, LilPoint origin = default, bool thinSlabs = false)
  {
    const int size = 5;
    var plan = new HousePlan(House(size, size, height), [], origin: origin);
    for (var count = random.Next(2, 7); count > 0; count--)
    {
      // A gap in an outer wall: some blocks in a row, over some layers.
      var (side, first, length) = (random.Next(4), random.Next(size), random.Next(1, 4));
      var (low, high) = (random.Next(3) == 0 ? random.Next(-height, 0) : -height, random.Next(4) == 0 ? random.Next(-height + 1, 1) : 0);
      for (var along = first; along < Math.Min(first + length, size); along++)
        for (var z = low; z < high; z++) plan.Clear(plan.At(Outer(side, along, z)));
    }
    for (var count = random.Next(6); count > 0; count--)
    {
      var partition = random.Next(2) == 0 ? X(random.Next(1, size), random.Next(size), 0) : Y(random.Next(size), random.Next(1, size), 0);
      for (var z = -height; z < 0; z++) plan.Set(plan.At(new LilFaceRef(partition.Cell.Move(EnDimension.Z, z), partition.Axis)), random.Next(3) == 0);
    }
    for (var count = random.Next(8); count > 0; count--)
    {
      var wall = plan.At(Outer(random.Next(4), random.Next(size), random.Next(-height, 1)));
      if (plan.IsSet(wall)) plan.Set(wall, thin: true);
    }
    for (var count = random.Next(4); count > 0; count--)
      plan.Clear(plan.At(Z(random.Next(size), random.Next(size), random.Next(2) == 0 ? 0 : -height)));
    for (var count = random.Next(3); count > 0; count--)
      plan.Set(plan.At(Z(random.Next(-1, size + 1), random.Next(-1, size + 1), random.Next(2) == 0 ? 0 : -height)));
    if (!thinSlabs) return plan;
    for (var count = random.Next(2, 12); count > 0; count--)
    {
      var slab = plan.At(Z(random.Next(size), random.Next(size), random.Next(3) > 0 ? 0 : -height));
      if (plan.IsSet(slab)) plan.Set(slab, thin: true);
    }
    for (var count = random.Next(1, 5); count > 0; count--) plan.Clear(plan.At(Outer(random.Next(4), random.Next(size), random.Next(-height, 0))));
    return plan;
  }
}
