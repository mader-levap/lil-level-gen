using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>Tests of <see cref="StackingRules"/>: type data, support rules, the pose test and the exact box overlap.</summary>
public sealed class StackingRulesTests
{
  #region Helpers

  /// <summary>A crate type: 1 × 1 × 0.5 m, its top open at 0.5 m.</summary>
  private static readonly LilEntityType CrateType = new()
  {
    Id = 1, Key = 1, BoxMin = new Vector3(-0.5f, -0.5f, 0f), BoxMax = new Vector3(0.5f, 0.5f, 0.5f), Occupancy = EnOccupancy.Body,
    Surfaces = [new LilEntitySurface(new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f))], RestFaces = EnRestFaces.Bottom,
  };

  /// <summary>A brick type: 0.2 × 0.1 × 0.05 m, pivot at its bottom center, resting on any face.</summary>
  private static readonly LilEntityType BrickType = new()
  {
    Id = 2, Key = 2, BoxMin = new Vector3(-0.1f, -0.05f, 0f), BoxMax = new Vector3(0.1f, 0.05f, 0.05f), Occupancy = EnOccupancy.Body,
    RestFaces = EnRestFaces.Bottom | EnRestFaces.Top | EnRestFaces.XMinus | EnRestFaces.XPlus | EnRestFaces.YMinus | EnRestFaces.YPlus,
  };

  /// <summary>An entity of a type at a position and rotation.</summary>
  private static LilEntity Entity(int id, ushort type, Vector3 position, Quaternion rotation, int support = 0) =>
    new()
    {
      Id = id, Kind = EnEntityKind.Prop, Type = type, SpaceId = 1, Position = position, Rotation = rotation, Anchor = new LilPoint(0, 0, 0), Support = support,
    };

  /// <summary>A brick placed on the crate's top in the crate's frame: turned by a rotation, its lowest corner on the top.</summary>
  private static LilEntity BrickOnCrate(LilEntity crate, Quaternion relative, Vector3 offset)
  {
    var rotation = Quaternion.Normalize(Quaternion.Concatenate(relative, crate.Rotation)); // relative first, then the crate's
    // Lowest point of the turned brick in the crate's frame, so its bottom lands on the surface.
    var lowest = float.PositiveInfinity;
    for (var corner = 0; corner < 8; corner++)
    {
      var local = new Vector3((corner & 1) == 0 ? BrickType.BoxMin.X : BrickType.BoxMax.X, (corner & 2) == 0 ? BrickType.BoxMin.Y : BrickType.BoxMax.Y,
        (corner & 4) == 0 ? BrickType.BoxMin.Z : BrickType.BoxMax.Z);
      lowest = MathF.Min(lowest, Vector3.Transform(local, relative).Z);
    }
    var inCrate = new Vector3(offset.X, offset.Y, 0.5f - lowest);
    return Entity(2, 2, crate.Position + Vector3.Transform(inCrate, crate.Rotation), rotation, support: 1);
  }

  /// <summary>Rotations that put each face of the brick down: Bottom, Top, XMinus, XPlus, YMinus, YPlus.</summary>
  public static TheoryData<string, Quaternion> FaceDownRotations => new()
  {
    { "Bottom", Quaternion.Identity },
    { "Top", Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI) },
    { "XMinus", Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2) },
    { "XPlus", Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2) },
    { "YMinus", Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2) },
    { "YPlus", Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2) },
  };

  /// <summary>Support rotations: upright, turned about Z, upside down on a ceiling.</summary>
  public static TheoryData<string> SupportPoses => new() { "upright", "turned", "ceiling" };

  /// <summary>The crate in one of <see cref="SupportPoses"/>.</summary>
  private static LilEntity Crate(string pose) => Entity(1, 1, new Vector3(5f, 5f, pose == "ceiling" ? 2f : 0f), pose switch
  {
    "turned" => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.7f),
    "ceiling" => Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI),
    _ => Quaternion.Identity,
  });

  #endregion

  /// <summary>The pose test.</summary>
  public sealed class PoseTests
  {
    [Theory]
    [MemberData(nameof(FaceDownRotations), MemberType = typeof(StackingRulesTests))]
    public void PoseProblem_EachRestFaceDown_OnEverySupportPose_IsNull(string face, Quaternion relative)
    {
      foreach (var pose in new[] { "upright", "turned", "ceiling" })
      {
        // Arrange: The brick with the face down on the crate's top, turned a quarter about the vertical too.
        var crate = Crate(pose);
        var brick = BrickOnCrate(crate, Quaternion.Concatenate(relative, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2)),
          new Vector3(0.1f, -0.1f, 0f));

        // Act: Test the pose.
        var problem = StackingRules.PoseProblem(new LilMap(), brick, BrickType, crate, CrateType);

        // Assert: It rests on the crate.
        Assert.True(problem is null, $"{face} down on a {pose} crate should rest: {problem}");
      }
    }

    [Theory]
    [MemberData(nameof(FaceDownRotations), MemberType = typeof(StackingRulesTests))]
    public void PoseProblem_FaceDownThatIsNoRestFace_IsReported(string face, Quaternion relative)
    {
      // Arrange: A brick type resting on every face except the one turned down.
      var downFace = Enum.Parse<EnRestFaces>(face);
      var type = BrickType with { RestFaces = BrickType.RestFaces & ~downFace };
      var crate = Crate("upright");
      var brick = BrickOnCrate(crate, relative, Vector3.Zero);

      // Act: Test the pose.
      var problem = StackingRules.PoseProblem(new LilMap(), brick, type, crate, CrateType);

      // Assert: No rest face is down.
      Assert.True(problem is not null && problem.Contains("rest face"), $"{face} down should be refused: {problem}");
    }

    [Theory]
    [MemberData(nameof(SupportPoses), MemberType = typeof(StackingRulesTests))]
    public void PoseProblem_FloatingOrOutside_IsReported(string pose)
    {
      // Arrange: A brick 5 cm above the top, and one hanging over the edge.
      var crate = Crate(pose);
      var floating = BrickOnCrate(crate, Quaternion.Identity, Vector3.Zero);
      floating.Position += Vector3.Transform(new Vector3(0f, 0f, 0.05f), crate.Rotation);
      var outside = BrickOnCrate(crate, Quaternion.Identity, new Vector3(0.45f, 0f, 0f));

      // Act: Test both.
      var floatingProblem = StackingRules.PoseProblem(new LilMap(), floating, BrickType, crate, CrateType);
      var outsideProblem = StackingRules.PoseProblem(new LilMap(), outside, BrickType, crate, CrateType);

      // Assert: Both are refused, each for its reason.
      Assert.True(floatingProblem is not null && floatingProblem.Contains("no surface"), $"Floating: {floatingProblem}");
      Assert.True(outsideProblem is not null && outsideProblem.Contains("rests less than"), $"Outside: {outsideProblem}");
    }
  }

  /// <summary>Overhang over an open surface: allowed while the face in contact lies on it by the minimum share.</summary>
  public sealed class OverhangPoseTests
  {
    [Theory]
    [MemberData(nameof(SupportPoses), MemberType = typeof(StackingRulesTests))]
    public void PoseProblem_OverhangBelowTheLimit_IsNull_AboveIt_IsReported(string pose)
    {
      // Arrange: A brick 0.2 m long over the crate's edge (x = 0.5): 15% out (0.43), then 25% out (0.45).
      var crate = Crate(pose);
      var allowed = BrickOnCrate(crate, Quaternion.Identity, new Vector3(0.43f, 0f, 0f));
      var refused = BrickOnCrate(crate, Quaternion.Identity, new Vector3(0.45f, 0f, 0f));

      // Act: Test both.
      var allowedProblem = StackingRules.PoseProblem(new LilMap(), allowed, BrickType, crate, CrateType);
      var refusedProblem = StackingRules.PoseProblem(new LilMap(), refused, BrickType, crate, CrateType);

      // Assert: 85% on the top rests; 75% does not.
      Assert.True(allowedProblem is null, $"15% overhang on a {pose} crate should rest: {allowedProblem}");
      Assert.True(refusedProblem is not null && refusedProblem.Contains("rests less than"), $"25% overhang: {refusedProblem}");
    }

    [Fact]
    public void PoseProblem_OverhangOnItsSide_CountsTheFaceThatIsDown()
    {
      // Arrange: The brick standing on its XMinus face (0.05 m along X × 0.1 m in plan, spanning x = offset − 0.05 .. offset),
      // past the crate's edge (x = 0.5): 10% out, then 40% out.
      var crate = Crate("upright");
      var onSide = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2);
      var allowed = BrickOnCrate(crate, onSide, new Vector3(0.505f, 0f, 0f));
      var refused = BrickOnCrate(crate, onSide, new Vector3(0.52f, 0f, 0f));

      // Act: Test both.
      var allowedProblem = StackingRules.PoseProblem(new LilMap(), allowed, BrickType, crate, CrateType);
      var refusedProblem = StackingRules.PoseProblem(new LilMap(), refused, BrickType, crate, CrateType);

      // Assert: 10% out rests; 40% out does not (the down face, not the long side, is measured).
      Assert.True(allowedProblem is null, $"10% out should rest: {allowedProblem}");
      Assert.True(refusedProblem is not null && refusedProblem.Contains("rests less than"), $"40% out: {refusedProblem}");
    }

    [Fact]
    public void PoseProblem_AnyYawInsideTheSurface_IsNull()
    {
      // Arrange: The brick turned 37° about up, in the middle of the crate.
      var crate = Crate("turned");
      var brick = BrickOnCrate(crate, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 37f * MathF.PI / 180f), Vector3.Zero);

      // Act: Test the pose.
      var problem = StackingRules.PoseProblem(new LilMap(), brick, BrickType, crate, CrateType);

      // Assert: It rests.
      Assert.True(problem is null, $"A turned brick inside the top should rest: {problem}");
    }
  }

  /// <summary>The share of a polygon inside a rectangle.</summary>
  public sealed class ContactFractionTests
  {
    /// <summary>Tolerance of the computed shares.</summary>
    private const float Tolerance = 1e-4f;

    /// <summary>The rectangle of a book's cover, 0.25 × 0.18 m about the origin.</summary>
    private static readonly (Vector2 Min, Vector2 Max) Cover = (new Vector2(-0.125f, -0.09f), new Vector2(0.125f, 0.09f));

    /// <summary>The cover's corners turned by an angle about the origin and moved, counter-clockwise.</summary>
    private static Vector2[] TurnedCover(float degrees, Vector2 offset)
    {
      var rotation = Matrix3x2.CreateRotation(degrees * MathF.PI / 180f);
      return
      [
        Vector2.Transform(new Vector2(-0.125f, -0.09f), rotation) + offset, Vector2.Transform(new Vector2(0.125f, -0.09f), rotation) + offset,
        Vector2.Transform(new Vector2(0.125f, 0.09f), rotation) + offset, Vector2.Transform(new Vector2(-0.125f, 0.09f), rotation) + offset,
      ];
    }

    [Theory]
    [InlineData(0f, 0f, 0f, 1f)]
    [InlineData(0f, 0.05f, 0f, 0.8f)]
    [InlineData(0f, -0.07f, 0f, 0.72f)]
    [InlineData(0f, 0.04f, 0.018f, 0.84f * 0.9f)]
    [InlineData(0f, 0.3f, 0f, 0f)]
    [InlineData(90f, 0f, 0f, 0.72f)]
    [InlineData(10f, 0f, 0f, 0.92175f)]
    public void ContactFraction_OfTheCoverOnItself_IsTheSharedArea(float degrees, float x, float y, float expected)
    {
      // Arrange: The cover turned and moved over itself.
      var polygon = TurnedCover(degrees, new Vector2(x, y));

      // Act: Measure the share.
      var fraction = StackingRules.ContactFraction(polygon, Cover.Min, Cover.Max);

      // Assert: Equal to the overlap of the two rectangles over one cover's area.
      Assert.True(MathF.Abs(fraction - expected) < Tolerance, $"{degrees}° moved ({x}, {y}): expected {expected}, got {fraction}.");
    }

    [Fact]
    public void ContactFraction_SmallItemTurnedInside_IsOne_EitherWinding()
    {
      // Arrange: A square with 4 cm diagonals, turned 45°, in the cover's middle, in both windings.
      var square = new[] { new Vector2(0.02f, 0f), new Vector2(0f, 0.02f), new Vector2(-0.02f, 0f), new Vector2(0f, -0.02f) };
      var reversed = square.Reverse().ToArray();

      // Act: Measure both.
      var counter = StackingRules.ContactFraction(square, Cover.Min, Cover.Max);
      var clockwise = StackingRules.ContactFraction(reversed, Cover.Min, Cover.Max);

      // Assert: Wholly on it.
      Assert.True(MathF.Abs(counter - 1f) < Tolerance && MathF.Abs(clockwise - 1f) < Tolerance, $"Shares {counter}, {clockwise}.");
    }

    [Fact]
    public void ContactFraction_OverSeveralRectangles_AddsTheirShares()
    {
      // Arrange: A 1 × 1 square over the join of two unit cells (x 0..1 and 1..2), half on each; a third cell elsewhere.
      var square = new[] { new Vector2(0.5f, 0f), new Vector2(1.5f, 0f), new Vector2(1.5f, 1f), new Vector2(0.5f, 1f) };
      var left = (new Vector2(0f, 0f), new Vector2(1f, 1f));
      var right = (new Vector2(1f, 0f), new Vector2(2f, 1f));
      var far = (new Vector2(5f, 0f), new Vector2(6f, 1f));

      // Act: Measure over each set.
      var both = StackingRules.ContactFraction(square, [left, right]);
      var one = StackingRules.ContactFraction(square, [left, far]);
      var none = StackingRules.ContactFraction(square, []);

      // Assert: The shares add up.
      Assert.True(MathF.Abs(both - 1f) < Tolerance && MathF.Abs(one - 0.5f) < Tolerance && none == 0f, $"Both {both}, one {one}, none {none}.");
    }

    [Fact]
    public void ContactFraction_DegenerateFace_CountsItsCenter()
    {
      // Arrange: A face with no area (a line), its center on the cover, then off it.
      var inside = new[] { new Vector2(-0.05f, 0f), new Vector2(0.05f, 0f), new Vector2(0.05f, 0f), new Vector2(-0.05f, 0f) };
      var outside = inside.Select(corner => corner + new Vector2(0.2f, 0f)).ToArray();

      // Act: Measure both.
      var on = StackingRules.ContactFraction(inside, Cover.Min, Cover.Max);
      var off = StackingRules.ContactFraction(outside, Cover.Min, Cover.Max);

      // Assert: All or nothing by its center.
      Assert.True(on == 1f && off == 0f, $"Center on: {on}; center off: {off}.");
    }
  }

  /// <summary>Rest rotations, rest-face sets and turned bounds.</summary>
  public sealed class RestPoseTests
  {
    /// <summary>Outward normal of each single face in the local frame.</summary>
    private static Vector3 Normal(EnRestFaces face) => face switch
    {
      EnRestFaces.Bottom => -Vector3.UnitZ,
      EnRestFaces.Top => Vector3.UnitZ,
      EnRestFaces.XMinus => -Vector3.UnitX,
      EnRestFaces.XPlus => Vector3.UnitX,
      EnRestFaces.YMinus => -Vector3.UnitY,
      _ => Vector3.UnitY,
    };

    [Theory]
    [InlineData(EnRestFaces.Bottom)]
    [InlineData(EnRestFaces.Top)]
    [InlineData(EnRestFaces.XMinus)]
    [InlineData(EnRestFaces.XPlus)]
    [InlineData(EnRestFaces.YMinus)]
    [InlineData(EnRestFaces.YPlus)]
    public void RestRotation_TurnsTheFaceDown_AndIsAValidPose(EnRestFaces face)
    {
      // Act: The rotation, and the face's normal turned by it.
      var rotation = StackingRules.RestRotation(face);
      var down = Vector3.Transform(Normal(face), rotation);

      // Assert: The face points straight down.
      Assert.True(Vector3.Distance(down, -Vector3.UnitZ) <= 1e-5f, $"{face}: normal turned to {down}.");

      // Assert: A brick put down by it on an upright crate rests there.
      var crate = Crate("upright");
      var problem = StackingRules.PoseProblem(new LilMap(), BrickOnCrate(crate, rotation, Vector3.Zero), BrickType, crate, CrateType);
      Assert.True(problem is null, $"{face}: {problem}");
    }

    [Theory]
    [InlineData(EnRestFaces.None)]
    [InlineData(EnRestFaces.Bottom | EnRestFaces.Top)]
    public void RestRotation_NotASingleFace_Throws(EnRestFaces faces)
    {
      // Act/Assert: Only one face can be put down.
      Assert.Throws<ArgumentOutOfRangeException>(() => StackingRules.RestRotation(faces));
    }

    [Fact]
    public void Faces_ListsSingleFlagsInFlagOrder()
    {
      // Act/Assert: Each face once, lowest flag first; none for an empty set.
      Assert.Equal([EnRestFaces.Bottom, EnRestFaces.XMinus, EnRestFaces.YPlus],
        StackingRules.Faces(EnRestFaces.YPlus | EnRestFaces.Bottom | EnRestFaces.XMinus));
      Assert.Empty(StackingRules.Faces(EnRestFaces.None));
    }

    [Fact]
    public void TurnedBounds_OnItsEdge_IsTheBoxTurned()
    {
      // Act: The brick upright, and with −X down.
      var upright = StackingRules.TurnedBounds(BrickType, Quaternion.Identity);
      var onEdge = StackingRules.TurnedBounds(BrickType, StackingRules.RestRotation(EnRestFaces.XMinus));

      // Assert: Upright it is its box; on −X its 0.2 m length stands up and its 0.05 m height lies along X.
      Assert.True(upright == (BrickType.BoxMin, BrickType.BoxMax), $"Upright {upright}.");
      var size = onEdge.Max - onEdge.Min;
      Assert.True(Vector3.Distance(size, new Vector3(0.05f, 0.1f, 0.2f)) <= 1e-5f, $"On its edge: {onEdge.Min}..{onEdge.Max}.");
    }
  }

  /// <summary>The exact overlap test.</summary>
  public sealed class OverlapTests
  {
    /// <summary>A unit cube type centered on its pivot.</summary>
    private static readonly LilEntityType Cube = new()
    {
      Id = 1, Key = 1, BoxMin = new Vector3(-0.5f), BoxMax = new Vector3(0.5f), Occupancy = EnOccupancy.Body,
    };

    [Theory]
    [InlineData(0.9f, true)]   // overlapping by 0.1
    [InlineData(1.0f, false)]  // touching
    [InlineData(1.005f, false)] // within the epsilon of touching
    [InlineData(1.2f, false)]  // apart
    public void BoxesOverlap_AxisAlignedCubes_DecidedByGap(float distance, bool expected)
    {
      // Arrange: Two cubes along X.
      var first = Entity(1, 1, Vector3.Zero, Quaternion.Identity);
      var second = Entity(2, 1, new Vector3(distance, 0f, 0f), Quaternion.Identity);

      // Act/Assert: Overlap only when they really intersect.
      Assert.True(StackingRules.BoxesOverlap(first, Cube, second, Cube) == expected, $"Distance {distance}: overlap should be {expected}.");
    }

    [Fact]
    public void BoxesOverlap_RotatedCubesWithOverlappingBounds_AreApart()
    {
      // Arrange: Two cubes turned 45° about Z, 1.3 m apart diagonally: their axis-aligned bounds overlap, the boxes don't.
      var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4);
      var first = Entity(1, 1, Vector3.Zero, turn);
      var second = Entity(2, 1, new Vector3(0.92f, 0.92f, 0f), turn);

      // Act/Assert: The separating axis is a face normal of the turned cubes.
      Assert.False(StackingRules.BoxesOverlap(first, Cube, second, Cube), "Turned cubes side by side don't overlap.");
    }

    [Theory]
    [InlineData(1.36f, true)]
    [InlineData(1.37f, false)]
    public void BoxesOverlap_CornerPointingAtAFace_DecidedByTheFace(float distance, bool expected)
    {
      // Arrange: Unit cubes side by side along X, one turned so that its space diagonal lies along X. Its corner
      // reaches sqrt(3)/2 toward the other's face, 0.5 off its center.
      var diagonal = Vector3.Normalize(Vector3.One);
      var turn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(diagonal, Vector3.UnitX)), MathF.Acos(diagonal.X));
      var still = OrientedBox.AxisAligned(new Vector3(-0.5f), new Vector3(0.5f));
      var turned = Turned(new Vector3(distance, 0f, 0f), new Vector3(0.5f), turn);

      // Act/Assert: Only the still cube's face tells them apart, whichever box comes first.
      Assert.True(StackingRules.BoxesOverlap(still, turned) == expected, $"Distance {distance}: overlap should be {expected}.");
      Assert.True(StackingRules.BoxesOverlap(turned, still) == expected, $"Distance {distance}, swapped: overlap should be {expected}.");
    }

    [Theory]
    [InlineData(0.28f, true)]
    [InlineData(0.285f, false)]
    public void BoxesOverlap_CrossedBars_DecidedByTheirEdges(float distance, bool expected)
    {
      // Arrange: Two long bars 0.2 m thick, one along X and one along Y above it, each turned 45 degrees about its length,
      // so an edge of one points at an edge of the other, 0.1 * sqrt(2) off each center.
      var lower = Turned(Vector3.Zero, new Vector3(2f, 0.1f, 0.1f), Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 4));
      var upper = Turned(new Vector3(0f, 0f, distance), new Vector3(0.1f, 2f, 0.1f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4));

      // Act/Assert: No face of either tells them apart, only the direction across both edges.
      Assert.True(StackingRules.BoxesOverlap(lower, upper) == expected, $"Distance {distance}: overlap should be {expected}.");
      Assert.True(StackingRules.BoxesOverlap(upper, lower) == expected, $"Distance {distance}, swapped: overlap should be {expected}.");
    }

    /// <summary>A box turned about its center.</summary>
    /// <param name="center">Center, meters.</param>
    /// <param name="half">Half extents along its own axes, meters.</param>
    /// <param name="rotation">Rotation.</param>
    /// <returns>The box.</returns>
    private static OrientedBox Turned(Vector3 center, Vector3 half, Quaternion rotation) => new(center,
      [Vector3.Transform(Vector3.UnitX, rotation), Vector3.Transform(Vector3.UnitY, rotation), Vector3.Transform(Vector3.UnitZ, rotation)], half);

    [Fact]
    public void BoxesOverlap_CornerIntoFace_Overlaps()
    {
      // Arrange: A cube turned 45° pushing a corner 0.1 m into an upright cube's face.
      var first = Entity(1, 1, Vector3.Zero, Quaternion.Identity);
      var second = Entity(2, 1, new Vector3(0.5f + MathF.Sqrt(0.5f) - 0.1f, 0f, 0f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 4));

      // Act/Assert: Overlapping.
      Assert.True(StackingRules.BoxesOverlap(first, Cube, second, Cube), "The corner reaches into the face.");
    }
  }

  /// <summary>Type data and support rules.</summary>
  public sealed class TypeAndSupportTests
  {
    [Theory]
    [InlineData(EnRestFaces.Bottom, 2)]
    [InlineData(EnRestFaces.Top, 2)]
    [InlineData(EnRestFaces.XMinus, 0)]
    [InlineData(EnRestFaces.XPlus, 0)]
    [InlineData(EnRestFaces.YMinus, 1)]
    [InlineData(EnRestFaces.YPlus, 1)]
    public void TypeProblem_SurfaceMayBeFlatOnlyAlongItsFacesNormal(EnRestFaces face, int normal)
    {
      // Arrange: A unit cube centered on its pivot, and a surface through its middle, flat along each axis in turn.
      var half = new Vector3(0.5f);
      Vector3[] flat = [new(0f, 1f, 1f), new(1f, 0f, 1f), new(1f, 1f, 0f)];
      for (var axis = 0; axis < flat.Length; axis++)
      {
        // Act: The type's problem.
        var surface = new LilEntitySurface(-half * flat[axis], half * flat[axis], face);
        var problem = StackingRules.TypeProblem(-half, half, EnOccupancy.Body, [surface], EnRestFaces.Bottom, isEntryZero: false);

        // Assert: Flat along the normal is an open surface; flat across it leaves nothing to stand on.
        if (axis == normal) Assert.True(problem is null, $"{face}, flat along axis {axis}: {problem}");
        else Assert.True(problem is not null && problem.Contains("empty standing area"), $"{face}, flat along axis {axis}: {problem}");
      }
    }

    [Fact]
    public void TypeProblem_EntryZeroWithRestFaces_IsReported()
    {
      // Act/Assert: Entry 0 carries nothing and is never carried; a valid type has no problem.
      Assert.True(StackingRules.TypeProblem(Vector3.Zero, Vector3.Zero, EnOccupancy.None, [], EnRestFaces.Bottom, isEntryZero: true) is not null,
        "Entry 0 with rest faces.");
      Assert.True(StackingRules.TypeProblem(Vector3.Zero, Vector3.Zero, EnOccupancy.None, [], EnRestFaces.None, isEntryZero: true) is null, "A bare entry 0.");
      Assert.True(StackingRules.TypeProblem(CrateType.BoxMin, CrateType.BoxMax, CrateType.Occupancy, CrateType.Surfaces, CrateType.RestFaces,
        isEntryZero: false) is null, "The crate.");
    }

    /// <summary>A map with the crate (entity 1) and the brick on it (entity 2), as entities and types.</summary>
    private static LilMap Map()
    {
      var crate = Crate("upright");
      var brick = BrickOnCrate(crate, Quaternion.Identity, Vector3.Zero);
      var map = new LilMap();
      map.EntityTypes.Add(CrateType);
      map.EntityTypes.Add(BrickType);
      map.Entities.Add(crate);
      map.Entities.Add(brick);
      crate.Anchor = brick.Anchor = new LilPoint(5, 5, 0);
      return map;
    }

    [Fact]
    public void SupportProblem_ValidStack_IsNull()
    {
      // Arrange: The brick on the crate.
      var map = Map();

      // Act/Assert: The crate may carry the brick.
      Assert.True(StackingRules.SupportProblem(map, map.Entities[1], BrickType) is null, "The crate is a fit support.");
    }

    [Theory]
    [InlineData("mount", "mount")]
    [InlineData("space", "space")]
    [InlineData("reserve", "Reserve")]
    [InlineData("anchor", "outside the footprint")]
    public void SupportProblem_EachBreak_IsReported(string change, string expected)
    {
      // Arrange: The stack, broken one way.
      var map = Map();
      var (crate, brick) = (map.Entities[0], map.Entities[1]);
      switch (change)
      {
        case "mount": brick.Mount = EnMount.Floor; break;
        case "space": crate.SpaceId = 2; break;
        case "reserve": crate.Kind = EnEntityKind.Reserve; break;
        case "anchor": brick.Anchor = new LilPoint(7, 5, 0); break;
      }

      // Act: Test the support.
      var problem = StackingRules.SupportProblem(map, brick, BrickType);

      // Assert: Named.
      Assert.True(problem is not null && problem.Contains(expected), $"{change}: {problem}");
    }

    [Fact]
    public void SupportProblem_SupportWithHigherId_IsReported()
    {
      // Arrange: The brick (entity 1) names the crate as entity 2.
      var map = Map();
      var (crate, brick) = (map.Entities[0], map.Entities[1]);
      (crate.Id, brick.Id, brick.Support) = (2, 1, 2);
      map.Entities.Reverse();

      // Act/Assert: Supports come first.
      var problem = StackingRules.SupportProblem(map, brick, BrickType);
      Assert.True(problem is not null && problem.Contains("not lower"), $"Problem: {problem}");
    }

    [Fact]
    public void RootOf_WalksDownToTheGrid_AndStopsOnBrokenChains()
    {
      // Arrange: The stack, and a copy whose support id is not lower.
      var map = Map();
      var looped = map.Entities[1] with { Support = 2 };

      // Act/Assert: The crate is the brick's root; a chain that doesn't descend has none.
      Assert.True(ReferenceEquals(StackingRules.RootOf(map, map.Entities[1]), map.Entities[0]), "The crate is the root.");
      Assert.True(ReferenceEquals(StackingRules.RootOf(map, map.Entities[0]), map.Entities[0]), "An entity on the grid is its own root.");
      Assert.True(StackingRules.RootOf(map, looped) is null, "A chain that doesn't descend has no root.");
    }

    [Theory]
    [InlineData("none", true)]
    [InlineData("chain", false)]
    [InlineData("space", false)]
    [InlineData("type 0", false)]
    [InlineData("type out of range", false)]
    [InlineData("position", false)]
    [InlineData("rotation", false)]
    [InlineData("box", false)]
    public void SoundRootOf_EachFaultOfTheRoot_GivesNone(string fault, bool isSound)
    {
      // Arrange: The stack, with a root broken one way.
      var map = Map();
      var (crate, brick) = (map.Entities[0], map.Entities[1]);
      switch (fault)
      {
        case "chain": brick.Support = brick.Id; break;
        case "space": crate.SpaceId = 2; break;
        case "type 0": crate.Type = 0; break;
        case "type out of range": crate.Type = 99; break;
        case "position": crate.Position = new Vector3(float.NaN); break;
        case "rotation": crate.Rotation = new Quaternion(0f, 0f, 0f, float.NaN); break;
        case "box":
          map.EntityTypes[crate.Type] = new LilEntityType { Id = 1, Key = 1, BoxMin = Vector3.One, BoxMax = Vector3.Zero, Occupancy = EnOccupancy.Body };
          break;
      }

      // Act: Find the root.
      var root = StackingRules.SoundRootOf(map, brick);

      // Assert: The crate only when nothing is wrong.
      Assert.True(ReferenceEquals(root, isSound ? crate : null), $"{fault}: root {root?.Id.ToString() ?? "none"}.");
    }

    [Fact]
    public void SoundRootOf_RemovedSupport_CountsOnlyWhenAllowed()
    {
      // Arrange: The stack with its crate removed.
      var map = Map();
      map.Entities[0].Removed = true;

      // Act/Assert: Walked over only while a group is being removed.
      Assert.True(StackingRules.SoundRootOf(map, map.Entities[1]) is null, "A removed support breaks the chain.");
      Assert.True(ReferenceEquals(StackingRules.SoundRootOf(map, map.Entities[1], allowRemoved: true), map.Entities[0]), "Allowed, it is the root.");
    }
  }
}
