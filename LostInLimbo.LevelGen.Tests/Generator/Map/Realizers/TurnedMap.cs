using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>
/// A map whose faces are given in a scene's own frame and placed in any of the 48 orientations of a cube (axes swapped,
/// then mirrored), to check that a rule doesn't depend on the axes. Faces placed on a Z plane become slabs, others walls.
/// </summary>
internal sealed class TurnedMap
{
  /// <summary>Number of orientations.</summary>
  public const int Orientations = 48;

  /// <summary>Axes a scene's X, Y and Z are placed on.</summary>
  private static readonly EnDimension[][] Swaps =
  [
    [EnDimension.X, EnDimension.Y, EnDimension.Z], [EnDimension.Y, EnDimension.X, EnDimension.Z], [EnDimension.X, EnDimension.Z, EnDimension.Y],
    [EnDimension.Z, EnDimension.X, EnDimension.Y], [EnDimension.Y, EnDimension.Z, EnDimension.X], [EnDimension.Z, EnDimension.Y, EnDimension.X],
  ];

  /// <summary>Boundary types by thickness and kind.</summary>
  private readonly Dictionary<(float, EnBoundaryKind), ushort> _types = [];

  /// <summary>Index of the orientation.</summary>
  private readonly int _orientation;

  /// <summary>The editor; space 1 owns 32×32×32 cells around the origin.</summary>
  public LevelMapEditor Editor { get; } = new(new LilMap(), 1);

  /// <summary>The map.</summary>
  public LilMap Map => Editor.Map;

  /// <summary>The space.</summary>
  public LilSpace Space => Map.Spaces[0];

  /// <summary>Create an empty map in an orientation, 0 to <see cref="Orientations"/> − 1; 0 keeps the scene's frame.</summary>
  public TurnedMap(int orientation)
  {
    _orientation = orientation;
    var area = Editor.AddArea(new LilAreaSpec { SpaceId = Editor.AddSpace(), Tags = ["s.room"] });
    Editor.FillOwners(1, new LilBox(new LilPoint(-16, -16, -16), new LilPoint(32, 32, 32)), area);
  }

  /// <summary>Where an axis is placed.</summary>
  public EnDimension Axis(EnDimension axis) => Swaps[_orientation / 8][(int)axis];

  /// <summary>Sign of an axis where it is placed: −1 when mirrored.</summary>
  public int Sign(EnDimension axis) => IsMirrored(axis) ? -1 : 1;

  /// <summary>Whether an axis is mirrored.</summary>
  private bool IsMirrored(EnDimension axis) => (_orientation >> (int)axis & 1) != 0;

  /// <summary>Place an address: on some axes it names a grid plane, on the others the unit from there.</summary>
  private LilPoint Place(LilPoint address, Func<EnDimension, bool> isPlane)
  {
    var placed = default(LilPoint);
    foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
    {
      var value = address.Get(axis);
      placed = placed.Move(Axis(axis), !IsMirrored(axis) ? value : isPlane(axis) ? -value : -value - 1);
    }
    return placed;
  }

  /// <summary>Where a face is placed.</summary>
  public LilFaceRef Face(LilFaceRef face) => new(Place(face.Cell, axis => axis == face.Axis), Axis(face.Axis));

  /// <summary>Minimum end of a unit edge where it is placed; its direction is <see cref="Axis"/> of <paramref name="axis"/>.</summary>
  public LilPoint Edge(LilPoint start, EnDimension axis) => Place(start, other => other != axis);

  /// <summary>Where a point is placed.</summary>
  public Vector3 Point(Vector3 point)
  {
    Span<float> placed = stackalloc float[3];
    foreach (var (axis, value) in new[] { (EnDimension.X, point.X), (EnDimension.Y, point.Y), (EnDimension.Z, point.Z) })
      placed[(int)Axis(axis)] = IsMirrored(axis) ? -value : value;
    return new Vector3(placed[0], placed[1], placed[2]);
  }

  /// <summary>Set a face of the scene to a panel of a thickness.</summary>
  public void Set(LilFaceRef face, float thickness)
  {
    var placed = Face(face);
    var kind = placed.Axis == EnDimension.Z ? EnBoundaryKind.Slab : EnBoundaryKind.Wall;
    if (!_types.TryGetValue((thickness, kind), out var type))
    {
      type = Editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = $"{kind}.{_types.Count}", Kind = kind, Flags = EnBoundaryFlags.BlocksMovement, Thickness = thickness,
      });
      _types.Add((thickness, kind), type);
    }
    Editor.SetFace(1, placed, new LilFace(type, 0, 0, 0));
  }

  /// <summary>Cut a 1×1 hole into a face of the scene.</summary>
  public void CutHole(LilFaceRef face) =>
    Editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = LilFaceRect.FromFace(Face(face)), Kind = EnOpeningKind.Hole });

  /// <summary>Set faces of a thickness; those missing are left open, or set and cut by holes.</summary>
  public void Build(IEnumerable<LilFaceRef> faces, IReadOnlySet<LilFaceRef> missing, bool holes, float thickness)
  {
    foreach (var face in faces)
    {
      if (missing.Contains(face) && !holes) continue;
      Set(face, thickness);
      if (missing.Contains(face)) CutHole(face);
    }
  }
}
