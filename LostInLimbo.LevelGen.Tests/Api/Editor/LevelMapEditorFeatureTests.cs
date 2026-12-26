using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.RemovalHelpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.HallGarden;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests <see cref="LevelMapEditor.AddFeature"/>: what it writes, passage links, outer and inner boxes, climbing support,
/// shapes, every rule that rejects a spec without changing the map, and <see cref="LevelMapEditor.RemoveFeature"/>.
/// </summary>
public sealed class LevelMapEditorFeatureTests
{
  #region Helpers

  /// <summary>Editor over a fresh <see cref="TestMaps.HallGarden"/> map (layout: see there).</summary>
  private static LevelMapEditor NewEditor() => TestMaps.HallGarden.CreateEditor();

  /// <summary>A 1×2 doorway in <see cref="Wall"/> at Y = 1.</summary>
  private static readonly LilOpeningSpec Door = new() { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 4, 1, 0, 1, 2), Kind = EnOpeningKind.Doorway };

  #endregion

  /// <summary>Placing features.</summary>
  public sealed class FeatureTests
  {
    /// <summary>A staircase in the hall, (1, 1..2, 0..1), rising north, across the slab plane.</summary>
    private static readonly LilFeatureSpec Stairs = new()
    {
      SpaceId = 1, Kind = EnFeatureKind.Stairs, Box = Box(1, 1, 0, 1, 2, 1), Direction = EnDir.N, Shape = EnFeatureShape.Straight,
    };

    [Fact]
    public void AddFeature_WritesCellsAndClearsInnerFacesOnly()
    {
      // Arrange: Editor with the slab; a face inside the box along Y (plane Y = 2) set to glass.
      var editor = NewEditor();
      editor.SetFace(1, new LilFaceRef(new LilPoint(1, 2, 0), EnDimension.Y), new LilFace(Glass, 0, 0, 0));

      // Act: Place the staircase.
      var id = editor.AddFeature(Stairs);

      // Assert: Feature cells; the slab and glass inside are gone; the slab outside the box stays.
      var space = editor.Map.Spaces[0];
      Assert.Equal(LilCell.OfFeature(id), space.GetCell(new LilPoint(1, 2, 1)));
      Assert.Equal(default, space.GetFace(new LilFaceRef(new LilPoint(1, 1, 1), EnDimension.Z)));
      Assert.Equal(default, space.GetFace(new LilFaceRef(new LilPoint(1, 2, 1), EnDimension.Z)));
      Assert.Equal(default, space.GetFace(new LilFaceRef(new LilPoint(1, 2, 0), EnDimension.Y)));
      Assert.Equal(new LilFace(Slab, 0, 0, 0), space.GetFace(new LilFaceRef(new LilPoint(1, 3, 1), EnDimension.Z)));
      Assert.Equal(new LilFace(Slab, 0, 0, 0), space.GetFace(new LilFaceRef(new LilPoint(2, 1, 1), EnDimension.Z)));
      var feature = Assert.Single(editor.Map.Features);
      Assert.Equal((EnFeatureKind.Stairs, Stairs.Box, (EnDir?)EnDir.N, EnMount.None), (feature.Kind, feature.Box, feature.Direction, feature.Mount));
    }

    [Fact]
    public void AddFeature_OverNonEmptyCell_ThrowsAndChangesNothing()
    {
      // Arrange: A solid cell in the box; and an existing feature beside.
      var editor = NewEditor();
      editor.SetCell(1, new LilPoint(1, 2, 1), LilCell.Solid());
      editor.AddFeature(Stairs with { Box = Box(3, 0, 0, 3, 0, 1) });

      // Act/Assert: Over the solid, and over the other feature.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddFeature(Stairs));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddFeature(Stairs with { Box = Box(2, 0, 0, 3, 0, 1), Direction = EnDir.E }));
    }

    [Fact]
    public void FindFeatureConflicts_OverSeveralSolidCells_NamesTheFirstOnly()
    {
      // Arrange: Two solid cells in the box.
      var editor = NewEditor();
      editor.SetCell(1, new LilPoint(1, 1, 1), LilCell.Solid());
      editor.SetCell(1, new LilPoint(1, 2, 1), LilCell.Solid());

      // Act: Ask about the stairs.
      var issues = editor.FindFeatureConflicts(Stairs).Where(issue => issue.Code == EnIssueCode.MapFeatureBoxNotFilled).ToList();

      // Assert: One issue, at the first cell.
      Assert.Equal([LilIssueSubject.Cell(1, new LilPoint(1, 1, 1))], Assert.Single(issues).Subjects);
    }

    [Fact]
    public void AddFeature_OverPartOfOpening_Throws()
    {
      // Arrange: A 2×1 hatch in the slab whose second face lies inside the staircase box.
      var editor = NewEditor();
      editor.AddOpening(Door with { Kind = EnOpeningKind.Hatch, Rect = new LilFaceRect(EnDimension.Z, 1, 0, 1, 2, 1) });

      // Act/Assert: Rejected.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddFeature(Stairs));
    }

    [Fact]
    public void AddFeature_OpeningOnBoundaryFaceOfBox_IsAccepted()
    {
      // Arrange: A hatch above a ladder column ending under the slab (the attic ladder).
      var editor = NewEditor();
      editor.AddOpening(Door with { Kind = EnOpeningKind.Hatch, Rect = new LilFaceRect(EnDimension.Z, 1, 2, 2, 1, 1) });

      // Act: The ladder in (2, 2, 0), standing free.
      editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(2, 2, 0, 2, 2, 0) });

      // Assert: Added; the hatch is untouched.
      Assert.Single(editor.Map.Features);
      Assert.Equal(1, editor.Map.Spaces[0].GetFace(new LilFaceRef(new LilPoint(2, 2, 1), EnDimension.Z)).Opening);
    }

    [Fact]
    public void AddFeature_OutsideBounds_GrowsSpaceBounds_AndBlocksLaterCellWrites()
    {
      // Arrange: Editor whose space ends at X = 5.
      var editor = NewEditor();

      // Act: A ramp in unowned empty cells beyond.
      editor.AddFeature(Stairs with { Kind = EnFeatureKind.Ramp, Box = Box(8, 0, 0, 9, 0, 0), Direction = EnDir.E, Shape = EnFeatureShape.None });

      // Assert: Bounds grow to cover it; the feature cells can't be overwritten.
      Assert.Equal(Box(0, 0, 0, 9, 3, 1), editor.Map.Spaces[0].Bounds);
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.SetCell(1, new LilPoint(9, 0, 0), LilCell.Empty));
    }

    [Fact]
    public void AddFeature_WithPassage_AppendsId()
    {
      // Arrange: A stairs passage from the garden to the hall.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Garden, AreaB = Hall, Kind = EnPassageKind.Stairs });

      // Act: The staircase for it.
      var id = editor.AddFeature(Stairs with { PassageId = passage });

      // Assert: Listed.
      Assert.Equal([id], editor.Map.Passages[0].FeatureIds);
    }

    [Fact]
    public void AddFeature_InvalidInput_ThrowsArgumentException()
    {
      // Arrange: Editor with the hall.
      var editor = NewEditor();
      var ladder = new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(2, 2, 0, 2, 2, 0) };

      // Act/Assert: Each bad spec is rejected.
      EditorAssert.Rejected<ArgumentNullException>(editor, () => editor.AddFeature(null!));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { SpaceId = 4 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { Box = new LilBox(default, new LilPoint(1, 0, 1)) }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { Kind = (EnFeatureKind)20 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { Direction = null }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { Direction = EnDir.NE }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { Direction = (EnDir)20 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { Mount = EnMount.XPlus }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(ladder with { Direction = EnDir.N }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(ladder with { Mount = EnMount.Ceiling }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(ladder with { Mount = (EnMount)20 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(ladder with { Kind = EnFeatureKind.Rope, Mount = EnMount.XPlus }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(ladder with { PassageId = 1 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { InnerMin = new Vector3(float.NaN, 0f, 0f) }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with
      {
        InnerMin = new Vector3(0.9f, 0f, 0f), InnerMax = new Vector3(0.1f, 2f, 2f),
      }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { InnerMin = new Vector3(-0.1f, 0f, 0f) }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(Stairs with { InnerMax = new Vector3(1.1f, 2f, 2f) }));
    }

    [Fact]
    public void AddFeature_InnerBox_StoredAsGivenOrTheWholeBox()
    {
      // Arrange: Editor with the hall.
      var editor = NewEditor();
      var innerMin = new Vector3(0.1f, 0f, 0f);
      var innerMax = new Vector3(0.9f, 2f, 2f);

      // Act: The staircase without an inner box, then a ramp with one.
      var whole = editor.AddFeature(Stairs);
      var given = editor.AddFeature(Stairs with
      {
        Kind = EnFeatureKind.Ramp, Box = Box(3, 1, 0, 3, 2, 1), Shape = EnFeatureShape.None, InnerMin = innerMin, InnerMax = innerMax,
      });

      // Assert: Omitted means [0, box size]; given is stored.
      var first = editor.Map.Features[whole - 1];
      var second = editor.Map.Features[given - 1];
      Assert.True(first.InnerMin == Vector3.Zero && first.InnerMax == new Vector3(1f, 2f, 2f), $"Default inner {first.InnerMin}..{first.InnerMax}.");
      Assert.True(second.InnerMin == innerMin && second.InnerMax == innerMax, $"Given inner {second.InnerMin}..{second.InnerMax}.");
    }
  }

  /// <summary>Outer boxes: what is stored, and what is refused.</summary>
  public sealed class OuterBoxTests
  {
    /// <summary>A staircase in the hall, (1, 1..2, 0..1), rising north, across the slab plane.</summary>
    private static readonly LilFeatureSpec Stairs = new()
    {
      SpaceId = 1, Kind = EnFeatureKind.Stairs, Box = Box(1, 1, 0, 1, 2, 1), Direction = EnDir.N, Shape = EnFeatureShape.Straight,
    };

    /// <summary>A free-standing two-cell ladder.</summary>
    private static readonly LilFeatureSpec Ladder = new() { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(2, 2, 0, 2, 2, 1) };

    [Fact]
    public void AddFeature_OuterBox_StoredAsGivenOrTheWholeBox_AndTheInnerBoxFollowsIt()
    {
      // Arrange: Editor with the hall.
      var editor = NewEditor();
      var (min, max) = (new Vector3(0.1f, 0f, 0f), new Vector3(0.8f, 2f, 2f));

      // Act: The staircase without an outer box, then a narrowed ramp without an inner box.
      var whole = editor.AddFeature(Stairs);
      var given = editor.AddFeature(Stairs with
      {
        Kind = EnFeatureKind.Ramp, Box = Box(3, 1, 0, 3, 2, 1), Shape = EnFeatureShape.None, OuterMin = min, OuterMax = max,
      });

      // Assert: Omitted means the whole box; given is stored, and the inner box is the same.
      var (first, second) = (editor.Map.Features[whole - 1], editor.Map.Features[given - 1]);
      Assert.True(first.OuterMin == Vector3.Zero && first.OuterMax == new Vector3(1f, 2f, 2f), $"Default outer {first.OuterMin}..{first.OuterMax}.");
      Assert.True(second.OuterMin == min && second.OuterMax == max, $"Given outer {second.OuterMin}..{second.OuterMax}.");
      Assert.True(second.InnerMin == min && second.InnerMax == max, $"Inner {second.InnerMin}..{second.InnerMax}: without one, nothing may clip.");
    }

    [Theory]
    [InlineData(float.NaN, 0f, 0f, 1f, 2f, 2f)] // not finite
    [InlineData(-0.1f, 0f, 0f, 1f, 2f, 2f)] // below the box
    [InlineData(0f, 0f, 0f, 1.1f, 2f, 2f)] // past the box
    [InlineData(0.5f, 0f, 0f, 0.5f, 2f, 2f)] // no width
    [InlineData(0.8f, 0f, 0f, 0.2f, 2f, 2f)] // inverted
    [InlineData(0f, 0.1f, 0f, 1f, 2f, 2f)] // starts late along the climb
    [InlineData(0f, 0f, 0f, 1f, 1.9f, 2f)] // ends early along the climb
    [InlineData(0f, 0f, 0.1f, 1f, 2f, 2f)] // starts above its floor
    [InlineData(0f, 0f, 0f, 1f, 2f, 1.9f)] // lower than its box
    public void AddFeature_BadOuterBoxOfStairs_IsRefused(float minX, float minY, float minZ, float maxX, float maxY, float maxZ)
    {
      // Arrange: Stairs heading N in a 1 × 2 × 2 box.
      var editor = NewEditor();
      var spec = Stairs with { OuterMin = new Vector3(minX, minY, minZ), OuterMax = new Vector3(maxX, maxY, maxZ) };

      // Act/Assert: Refused, whichever rule its outer box breaks.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(spec));
    }

    [Theory]
    [InlineData(0.1f, 2f)]
    [InlineData(0f, 1.9f)]
    public void AddFeature_OuterBoxOfASpiral_MustFillItsBox(float minX, float maxX)
    {
      // Arrange: A 2 × 2 spiral, narrower than its box across its direction.
      var editor = NewEditor();
      var spec = Stairs with { Box = Box(2, 1, 0, 3, 2, 1), Shape = EnFeatureShape.Spiral };

      // Act/Assert: Refused; the same spiral filling its box is accepted.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(spec with
      {
        OuterMin = new Vector3(minX, 0f, 0f), OuterMax = new Vector3(maxX, 2f, 2f),
      }));
      var error = Record.Exception(() => editor.AddFeature(spec));
      Assert.True(error is null, $"Whole spiral refused: {error?.Message}");
    }

    [Theory]
    [InlineData(EnMount.XMinus)]
    [InlineData(EnMount.XPlus)]
    [InlineData(EnMount.YMinus)]
    [InlineData(EnMount.YPlus)]
    public void IsValidFeatureOuter_WallLadder_MustTouchItsMountsSide(EnMount mount)
    {
      // Arrange: Ladders hung on a side, 0.4 × 0.4 m, touching one side of their cell at a time.
      foreach (var side in new[] { EnMount.XMinus, EnMount.XPlus, EnMount.YMinus, EnMount.YPlus })
      {
        var min = new Vector3(
          side == EnMount.XMinus ? 0f : side == EnMount.XPlus ? 0.6f : 0.3f,
          side == EnMount.YMinus ? 0f : side == EnMount.YPlus ? 0.6f : 0.3f, 0f);
        var feature = new LilFeature
        {
          Id = 1, SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Ladder.Box, Mount = mount, OuterMin = min, OuterMax = min + new Vector3(0.4f, 0.4f, 2f),
        };

        // Act/Assert: Valid only when it touches its own mount's side.
        Assert.True(MapRules.IsValidFeatureOuter(feature) == (side == mount), $"Mount {mount}, touching {side}.");
      }
    }

    [Fact]
    public void AddFeature_FreeStandingLadder_MayBeAnywhereInItsBox()
    {
      // Arrange: A thin ladder in the middle of its cell.
      var editor = NewEditor();

      // Act: Try to add it.
      var error = Record.Exception(() => editor.AddFeature(Ladder with { OuterMin = new Vector3(0.3f, 0.4f, 0f), OuterMax = new Vector3(0.7f, 0.5f, 2f) }));

      // Assert: Accepted.
      Assert.True(error is null, $"Refused: {error?.Message}");
    }

    [Fact]
    public void AddFeature_InnerBoxOutsideTheOuterBox_IsRefused()
    {
      // Arrange: Stairs 0.8 m wide, whose inner box reaches past them.
      var editor = NewEditor();
      var spec = Stairs with { OuterMin = new Vector3(0.1f, 0f, 0f), OuterMax = new Vector3(0.9f, 2f, 2f) };

      // Act/Assert: Refused on either side.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(spec with { InnerMin = Vector3.Zero }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(spec with { InnerMax = new Vector3(1f, 2f, 2f) }));
    }
  }

  /// <summary>Support of mounted ladders and ropes.</summary>
  public sealed class ClimbingSupportTests
  {
    /// <summary>A two-cell ladder column at (2, 2, 0..1), hung on its +X faces (plane X = 3).</summary>
    private static readonly LilFeatureSpec Ladder = new() { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(2, 2, 0, 2, 2, 1), Mount = EnMount.XPlus };

    /// <summary>Editor with brick on the +X face of the ladder column at the given levels.</summary>
    private static LevelMapEditor WithBrickBehind(params int[] levels)
    {
      var editor = NewEditor();
      foreach (var z in levels) editor.SetFace(1, new LilFaceRef(new LilPoint(3, 2, z), EnDimension.X), new LilFace(Brick, 0, 0, 0));
      return editor;
    }

    [Fact]
    public void AddFeature_LadderOnBrickAtEveryCell_IsAccepted()
    {
      // Arrange: Brick behind both cells.
      var editor = WithBrickBehind(0, 1);

      // Act: Hang the ladder.
      editor.AddFeature(Ladder);

      // Assert: Added.
      Assert.Equal(EnMount.XPlus, Assert.Single(editor.Map.Features).Mount);
    }

    [Fact]
    public void AddFeature_LadderMissingSupportAtOneCell_Throws()
    {
      // Arrange: Brick behind the lower cell only; glass (not mountable) behind the upper.
      var editor = WithBrickBehind(0);
      editor.SetFace(1, new LilFaceRef(new LilPoint(3, 2, 1), EnDimension.X), new LilFace(Glass, 0, 0, 0));

      // Act/Assert: Rejected.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddFeature(Ladder));
    }

    [Fact]
    public void AddFeature_LadderAgainstSolidCells_IsAccepted()
    {
      // Arrange: Solid cells behind both ladder cells, no boundary faces.
      var editor = NewEditor();
      editor.FillCells(1, Box(3, 2, 0, 3, 2, 1), LilCell.Solid());

      // Act: Hang the ladder.
      editor.AddFeature(Ladder);

      // Assert: Added.
      Assert.Single(editor.Map.Features);
    }

    [Fact]
    public void AddFeature_FreeStandingLadder_NeedsNoSupport()
    {
      // Arrange: Nothing around the column.
      var editor = NewEditor();

      // Act: A free-standing ladder.
      editor.AddFeature(Ladder with { Mount = EnMount.None });

      // Assert: Added.
      Assert.Single(editor.Map.Features);
    }

    [Fact]
    public void AddFeature_RopeTiedToCeiling_NeedsMountableFaceAboveTopCell()
    {
      // Arrange: A rope column (1, 1, 0..1) under plane Z = 2; one editor with nothing above, one with brick.
      var rope = new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Rope, Box = Box(1, 1, 0, 1, 1, 1), Mount = EnMount.Ceiling };
      var bare = NewEditor();
      var tied = NewEditor();
      tied.SetFace(1, new LilFaceRef(new LilPoint(1, 1, 2), EnDimension.Z), new LilFace(Brick, 0, 0, 0));

      // Act: Tie the rope to the brick.
      tied.AddFeature(rope);

      // Assert: Accepted with brick above; rejected with nothing above (the slab inside the box doesn't count).
      Assert.Single(tied.Map.Features);
      EditorAssert.Rejected<InvalidOperationException>(bare, () => bare.AddFeature(rope));
    }
  }

  /// <summary>The shape of a feature against its kind and box.</summary>
  public sealed class ShapeTests
  {
    /// <summary>Specs whose shape doesn't suit the kind or the box, in the 3 m stairs storey.</summary>
    public static TheoryData<string, LilFeatureSpec> UnsuitedShapes => new()
    {
      { "stairs without shape", TestMaps.Stairs.Spec(EnFeatureShape.None, Box(2, 2, 0, 2, 6, 3), EnDir.N) },
      { "ladder with a shape", new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(2, 2, 0, 2, 2, 2), Shape = EnFeatureShape.Straight } },
      { "direction across", TestMaps.Stairs.Spec(EnFeatureShape.Straight, Box(2, 2, 0, 6, 2, 3), EnDir.N) },
      { "odd U-turn", TestMaps.Stairs.Spec(EnFeatureShape.UTurn, Box(2, 2, 0, 4, 5, 2), EnDir.N) },
      { "3 × 2 spiral", TestMaps.Stairs.Spec(EnFeatureShape.Spiral, Box(2, 2, 0, 4, 3, 2), EnDir.E) },
      { "undefined shape", TestMaps.Stairs.Spec((EnFeatureShape)9, Box(2, 2, 0, 2, 6, 3), EnDir.N) },
    };

    [Theory]
    [MemberData(nameof(UnsuitedShapes))]
    public void AddFeature_UnsuitedShape_ThrowsAndChangesNothing(string name, LilFeatureSpec spec)
    {
      // Arrange: The 3 m stairs storey.
      var editor = TestMaps.Stairs.CreateEditor(3);

      // Act/Assert: Refused before anything is written.
      var exception = EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddFeature(spec));
      Assert.True(exception.ParamName == "spec", $"{name}: parameter {exception.ParamName}.");
    }

    [Theory]
    [InlineData(EnFeatureShape.Straight, 1, 5, 4)]
    [InlineData(EnFeatureShape.UTurn, 2, 4, 3)]
    [InlineData(EnFeatureShape.Spiral, 2, 2, 3)]
    public void AddFeature_DesignedBoxBetweenSlabs_IsAccepted_AndKeepsItsShape(EnFeatureShape shape, int width, int length, int height)
    {
      // Arrange: The 3 m stairs storey (0.25 m slabs).
      var editor = TestMaps.Stairs.CreateEditor(3);

      // Act: The staircase climbing north from (2, 2, 0).
      var id = editor.AddFeature(TestMaps.Stairs.Spec(shape, new LilBox(new LilPoint(2, 2, 0), new LilPoint(width, length, height)), EnDir.N));

      // Assert: Stored with its shape.
      Assert.True(editor.Map.Features[id - 1].Shape == shape, $"Stored shape {editor.Map.Features[id - 1].Shape}.");
    }
  }

  /// <summary>Removing features.</summary>
  public sealed class RemoveFeatureTests
  {
    /// <summary>Editor over a fresh <see cref="TestMaps.TwoSpaceHouse"/> map (layout: see there).</summary>
    private static LevelMapEditor NewHouseEditor() => TestMaps.TwoSpaceHouse.CreateEditor();

    [Fact]
    public void RemoveFeature_DropsItFromThePassageListingIt_NotFromTheFirstOne()
    {
      // Arrange: Two stairs passages; only the second has a staircase and is realized.
      var editor = NewHouseEditor();
      var spec = new LilPassageSpec { AreaA = TestMaps.TwoSpaceHouse.Hall, AreaB = TestMaps.TwoSpaceHouse.Garden, Kind = EnPassageKind.Stairs };
      editor.AddPassage(spec);
      var second = editor.AddPassage(spec);
      var stairs = editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = 1, Kind = EnFeatureKind.Stairs, Box = Box(8, 0, 0, 8, 0, 1), Direction = EnDir.N, Shape = EnFeatureShape.Straight, PassageId = second,
      });
      editor.MarkPassageRealized(second);

      // Act: Remove the staircase.
      editor.RemoveFeature(stairs);

      // Assert: The second passage lost it and is planned again.
      Assert.Empty(editor.Map.Passages[second - 1].FeatureIds);
      Assert.Equal(EnPassageState.Planned, editor.Map.Passages[second - 1].State);
    }

    [Fact]
    public void RemoveFeature_LeavesEmptyCellsAndEmptyInnerFaces_ShrinksBounds()
    {
      // Arrange: A staircase (8, 0, 0..1) outside the owned cells, linked to a realized stairs passage; a piece of it.
      var editor = NewHouseEditor();
      var passage = editor.AddPassage(new LilPassageSpec
      {
        AreaA = TestMaps.TwoSpaceHouse.Hall, AreaB = TestMaps.TwoSpaceHouse.Garden, Kind = EnPassageKind.Stairs,
      });
      var stairs = editor.AddFeature(new LilFeatureSpec
      {
        SpaceId = 1, Kind = EnFeatureKind.Stairs, Box = Box(8, 0, 0, 8, 0, 1), Direction = EnDir.N, Shape = EnFeatureShape.Straight, PassageId = passage,
      });
      editor.MarkPassageRealized(passage);
      AddPiece(editor, EnPieceSource.Feature, stairs, "stairs");
      var boundsWithStairs = editor.Map.Spaces[0].Bounds;

      // Act: Remove it.
      editor.RemoveFeature(stairs);

      // Assert: Empty cells and inner face; bounds back to the owned cells; passage planned and empty; piece gone.
      var space = editor.Map.Spaces[0];
      Assert.Equal(LilCell.Empty, space.GetCell(new LilPoint(8, 0, 0)));
      Assert.Equal(LilCell.Empty, space.GetCell(new LilPoint(8, 0, 1)));
      Assert.True(space.GetFace(new LilFaceRef(new LilPoint(8, 0, 1), EnDimension.Z)).IsEmpty, "Inner face should be empty after the removal.");
      Assert.Equal(Box(0, 0, -1, 8, 3, 1), boundsWithStairs);
      Assert.Equal(Box(0, 0, -1, 5, 3, 1), space.Bounds);
      Assert.Empty(editor.Map.Passages[passage - 1].FeatureIds);
      Assert.Equal(EnPassageState.Planned, editor.Map.Passages[passage - 1].State);
      Assert.Empty(editor.Map.Pieces);
      Assert.True(editor.Map.Features[0].Removed, "Feature should be removed.");
      AssertNoDanglingReferences(editor, TestMaps.TwoSpaceHouse.WorldSeed);
    }

    [Fact]
    public void RemoveFeature_CellsCanBeWrittenAgain()
    {
      // Arrange: A ladder in the cellar, removed.
      var editor = NewHouseEditor();
      editor.RemoveFeature(editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(1, 1, -1, 1, 1, -1) }));

      // Act: Fill its cell with solid.
      editor.SetCell(1, new LilPoint(1, 1, -1), LilCell.Solid());

      // Assert: Written.
      Assert.Equal(LilCell.Solid(), editor.Map.Spaces[0].GetCell(new LilPoint(1, 1, -1)));
    }

    [Fact]
    public void RemoveFeature_UnknownZeroOrRemovedId_ThrowsArgumentExceptionAndChangesNothing()
    {
      // Arrange: A ladder, removed.
      var editor = NewHouseEditor();
      editor.RemoveFeature(editor.AddFeature(new LilFeatureSpec { SpaceId = 1, Kind = EnFeatureKind.Ladder, Box = Box(1, 1, -1, 1, 1, -1) }));

      // Act/Assert: Removed, zero and unknown ids are rejected.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemoveFeature(1));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemoveFeature(0));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemoveFeature(7));
    }
  }
}
