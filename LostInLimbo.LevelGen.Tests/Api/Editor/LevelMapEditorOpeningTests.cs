using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.RemovalHelpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.HallGarden;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;
using LostInLimbo.LevelGen.Tests.Generator.Graph;

namespace LostInLimbo.LevelGen.Tests.Api.Editor;

/// <summary>
/// Tests <see cref="LevelMapEditor.AddOpening"/>: what it writes, passage links, locks, every rule that
/// rejects a spec without changing the map, and <see cref="LevelMapEditor.RemoveOpening"/>.
/// </summary>
public sealed class LevelMapEditorOpeningTests
{
  #region Helpers

  /// <summary>Editor over a fresh <see cref="TestMaps.HallGarden"/> map (layout: see there).</summary>
  private static LevelMapEditor NewEditor() => TestMaps.HallGarden.CreateEditor();

  /// <summary>A 1×2 doorway in <see cref="Wall"/> at Y = 1.</summary>
  private static readonly LilOpeningSpec Door = new() { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 4, 1, 0, 1, 2), Kind = EnOpeningKind.Doorway };

  #endregion

  /// <summary>Where openings may be cut.</summary>
  public sealed class OpeningPlacementTests
  {
    [Fact]
    public void AddOpening_StampsEveryFace_KeepingBoundaryAndFinishes()
    {
      // Arrange: Editor with the brick wall.
      var editor = NewEditor();
      var inset = new LilInset(0.1f, 0, 0.1f, 0.2f);

      // Act: Cut the doorway with an inset.
      var id = editor.AddOpening(Door with { Inset = inset });

      // Assert: Both faces carry the id, the boundary and finishes; the faces beside are untouched.
      var space = editor.Map.Spaces[0];
      Assert.Equal(new LilFace(Brick, 1, 1, id), space.GetFace(new LilFaceRef(new LilPoint(4, 1, 0), EnDimension.X)));
      Assert.Equal(new LilFace(Brick, 1, 1, id), space.GetFace(new LilFaceRef(new LilPoint(4, 1, 1), EnDimension.X)));
      Assert.Equal(new LilFace(Brick, 1, 1, 0), space.GetFace(new LilFaceRef(new LilPoint(4, 2, 0), EnDimension.X)));
      var opening = Assert.Single(editor.Map.Openings);
      Assert.Equal((1, Door.Rect, EnOpeningKind.Doorway, inset, 0), (opening.Id, opening.Rect, opening.Kind, opening.Inset, opening.PassageId));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.02f)]
    [InlineData(0.499f)]
    public void AddOpening_StoresItsFrameProtrusion_ZeroByDefault(float protrusion)
    {
      // Arrange: Two editors with the wall.
      var (given, plain) = (NewEditor(), NewEditor());

      // Act: A doorway whose frame stands out, and one that says nothing.
      given.AddOpening(Door with { FrameProtrusion = protrusion });
      plain.AddOpening(Door);

      // Assert: The given value is stored; without one it is 0.
      Assert.True(given.Map.Openings[0].FrameProtrusion == protrusion, $"Stored {given.Map.Openings[0].FrameProtrusion}.");
      Assert.True(plain.Map.Openings[0].FrameProtrusion == 0f, $"Default {plain.Map.Openings[0].FrameProtrusion}.");
    }

    [Theory]
    [InlineData(-0.01f)]
    [InlineData(0.5f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void AddOpening_WithAnInvalidFrameProtrusion_Throws(float protrusion)
    {
      // Arrange: Editor with the wall.
      var editor = NewEditor();

      // Act/Assert: Rejected, nothing changed.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { FrameProtrusion = protrusion }));
    }

    [Fact]
    public void AddOpening_StoresItsFrame()
    {
      // Arrange: Editor with the wall; a frame narrower than the inset.
      var editor = NewEditor();
      var frame = new LilInset(0.05f, 0f, 0.1f, 0.04f);

      // Act: A doorway with it.
      editor.AddOpening(Door with { Inset = new LilInset(0.1f, 0f, 0.1f, 0.1f), Frame = frame });

      // Assert: Stored.
      Assert.Equal(frame, editor.Map.Openings[0].Frame);
    }

    [Theory]
    [InlineData(0.11f)]
    [InlineData(-0.01f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void AddOpening_WithAnInvalidFrame_Throws(float width)
    {
      // Arrange: Editor with the wall.
      var editor = NewEditor();
      var spec = Door with { Inset = new LilInset(0.1f, 0.1f, 0.1f, 0.1f) };

      // Act/Assert: Rejected on every side, nothing changed.
      foreach (var frame in new LilInset[] { new(width, 0f, 0f, 0f), new(0f, width, 0f, 0f), new(0f, 0f, width, 0f), new(0f, 0f, 0f, width) })
        EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(spec with { Frame = frame }));
    }

    [Fact]
    public void AddOpening_StoresTheDressingOfEachSide()
    {
      // Arrange: A door with a different dressing on each side.
      var editor = NewEditor();

      // Act: Add it.
      var id = editor.AddOpening(Door with { DressingFront = "test.lock", DressingBack = "test.curtain" });

      // Assert: Neither is lost or swapped.
      var opening = editor.Map.Openings[id - 1];
      Assert.Equal("test.lock", editor.Map.Strings[opening.DressingFront]);
      Assert.Equal("test.curtain", editor.Map.Strings[opening.DressingBack]);
    }

    [Fact]
    public void AddOpening_StoresTheDepthOfEachDressing_ZeroByDefault()
    {
      // Arrange: A door with a dressing on each side.
      var (given, plain) = (NewEditor(), NewEditor());
      var dressed = Door with { DressingFront = "test.lock", DressingBack = "test.curtain" };

      // Act: Add it with a depth for each, and without any.
      given.AddOpening(dressed with { DressingFrontDepth = 0.1f, DressingBackDepth = 0.499f });
      plain.AddOpening(dressed);

      // Assert: Neither is lost or swapped; without one it is 0.
      Assert.Equal((0.1f, 0.499f), (given.Map.Openings[0].DressingFrontDepth, given.Map.Openings[0].DressingBackDepth));
      Assert.Equal((0f, 0f), (plain.Map.Openings[0].DressingFrontDepth, plain.Map.Openings[0].DressingBackDepth));
    }

    [Theory]
    [InlineData(-0.01f)]
    [InlineData(0.5f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void AddOpening_WithAnInvalidDressingDepth_Throws(float depth)
    {
      // Arrange: Editor with the wall, and a door dressed on both sides.
      var editor = NewEditor();
      var dressed = Door with { DressingFront = "test.lock", DressingBack = "test.curtain" };

      // Act/Assert: Rejected on either side, nothing changed.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(dressed with { DressingFrontDepth = depth }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(dressed with { DressingBackDepth = depth }));
    }

    [Fact]
    public void AddOpening_WithADepthButNoDressing_Throws()
    {
      // Arrange: Editor with the wall.
      var editor = NewEditor();

      // Act/Assert: The dressing of the other side doesn't count.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { DressingFrontDepth = 0.1f, DressingBack = "test.curtain" }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { DressingBackDepth = 0.1f, DressingFront = "test.lock" }));
    }

    [Theory]
    [InlineData("test.lock", null)]
    [InlineData(null, "test.curtain")]
    public void AddOpening_SecretWithADressing_Throws(string? front, string? back)
    {
      // Arrange: A secret door, which a dressing on either side would give away.
      var editor = NewEditor();
      var spec = Door with { Secret = true, DressingFront = front, DressingBack = back };

      // Act/Assert: Rejected; without a dressing the same door is fine.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(spec));
      editor.AddOpening(spec with { DressingFront = null, DressingBack = null });
    }

    [Fact]
    public void AddOpening_AcrossTwoBoundaryTypes_Throws()
    {
      // Arrange: One face of the wall is glass.
      var editor = NewEditor();
      editor.SetFace(1, new LilFaceRef(new LilPoint(4, 2, 0), EnDimension.X), new LilFace(Glass, 0, 0, 0));

      // Act/Assert: A 2-wide arch over brick and glass is rejected.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with
      {
        Kind = EnOpeningKind.Arch, Rect = new LilFaceRect(EnDimension.X, 4, 1, 0, 2, 1),
      }));
    }

    [Fact]
    public void AddOpening_OnOpenFaceOrCurtain_Throws()
    {
      // Arrange: A curtain on plane X = 2 at Y = 0; plane X = 1 is open.
      var editor = NewEditor();
      editor.SetFace(1, new LilFaceRef(new LilPoint(2, 0, 0), EnDimension.X), new LilFace(Curtain, 0, 0, 0));

      // Act/Assert: Neither can be cut.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Rect = new LilFaceRect(EnDimension.X, 2, 0, 0, 1, 1) }));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Rect = new LilFaceRect(EnDimension.X, 1, 0, 0, 1, 1) }));
    }

    [Fact]
    public void AddOpening_OverFaceAlreadyCut_Throws()
    {
      // Arrange: The doorway is cut.
      var editor = NewEditor();
      editor.AddOpening(Door);

      // Act/Assert: A window overlapping it is rejected.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with
      {
        Kind = EnOpeningKind.Window, Rect = new LilFaceRect(EnDimension.X, 4, 0, 1, 2, 1),
      }));
    }

    [Fact]
    public void AddOpening_OutsideSpaceBounds_Throws()
    {
      // Arrange: Brick faces written above the space's bounds (Z = 2) and on a space without bounds.
      var editor = NewEditor();
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 4, 0, 2, 4, 1), new LilFace(Brick, 0, 0, 0));
      var empty = editor.AddSpace();
      editor.SetFace(empty, new LilFaceRef(default, EnDimension.X), new LilFace(Brick, 0, 0, 0));

      // Act/Assert: A doorway reaching Z = 2, and any opening in the empty space, are rejected.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Rect = new LilFaceRect(EnDimension.X, 4, 1, 1, 1, 2) }));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with
      {
        SpaceId = empty, Rect = new LilFaceRect(EnDimension.X, 0, 0, 0, 1, 1),
      }));
    }

    [Fact]
    public void AddOpening_OnMaxEdgeOfBounds_IsAccepted()
    {
      // Arrange: An outer brick wall on the garden's east edge (plane X = 6 = bounds max).
      var editor = NewEditor();
      editor.FillFaces(1, new LilFaceRect(EnDimension.X, 6, 0, 0, 4, 2), new LilFace(Brick, 0, 0, 0));

      // Act: A window in it.
      editor.AddOpening(Door with { Kind = EnOpeningKind.Window, Rect = new LilFaceRect(EnDimension.X, 6, 1, 0, 2, 2) });

      // Assert: Added.
      Assert.Single(editor.Map.Openings);
    }

    [Fact]
    public void AddOpening_InvalidInput_ThrowsArgumentException()
    {
      // Arrange: Editor with the wall.
      var editor = NewEditor();

      // Act/Assert: Each bad spec is rejected.
      EditorAssert.Rejected<ArgumentNullException>(editor, () => editor.AddOpening(null!));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { SpaceId = 5 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Rect = new LilFaceRect(EnDimension.X, 4, 1, 0, 0, 2) }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Rect = new LilFaceRect((EnDimension)5, 4, 1, 0, 1, 2) }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Kind = (EnOpeningKind)40 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { PassableFrom = (EnOpeningPass)40 }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Inset = new LilInset(0.5f, 0, 0.5f, 0) }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Inset = new LilInset(-0.1f, 0, 0, 0) }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Inset = new LilInset(float.NaN, 0, 0, 0) }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { PassageId = 3 }));
    }

    [Fact]
    public void AddOpening_UndefinedFront_ThrowsArgumentException()
    {
      // Arrange: Editor with the wall.
      var editor = NewEditor();

      // Act/Assert: Rejected.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Front = (EnFaceSide)2 }));
    }

    [Theory]
    [InlineData("Asset")]
    [InlineData("DressingFront")]
    [InlineData("DressingBack")]
    public void AddOpening_BrokenAssetKey_ThrowsArgumentExceptionAndChangesNothing(string field)
    {
      // Arrange: A door with three keys the map doesn't have yet, one of them with broken Unicode.
      var editor = NewEditor();
      var spec = Door with { Asset = "door.new", DressingFront = "curtain.new", DressingBack = "shutter.new" };
      const string broken = "door.\uD800";
      spec = field switch
      {
        "Asset" => spec with { Asset = broken },
        "DressingFront" => spec with { DressingFront = broken },
        _ => spec with { DressingBack = broken },
      };

      // Act: Try to add it.
      var error = EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(spec));

      // Assert: The message names the field; the sound keys weren't added either.
      Assert.True(error.Message.StartsWith(field, StringComparison.Ordinal), $"Message: {error.Message}");
    }
  }

  /// <summary>Kinds on wall and slab faces.</summary>
  public sealed class OpeningKindTests
  {
    [Fact]
    public void AddOpening_DoorwayOnSlab_Throws()
    {
      // Arrange: Editor with the slab.
      var editor = NewEditor();

      // Act/Assert: Rejected.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Rect = new LilFaceRect(EnDimension.Z, 1, 1, 1, 1, 1) }));
    }

    [Fact]
    public void AddOpening_HatchOnWall_Throws()
    {
      // Arrange: Editor with the wall.
      var editor = NewEditor();

      // Act/Assert: Rejected.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Kind = EnOpeningKind.Hatch }));
    }

    [Fact]
    public void AddOpening_WindowOnSlabAndHatchOnSlab_AreAccepted()
    {
      // Arrange: Editor with the slab.
      var editor = NewEditor();

      // Act: A skylight and a trapdoor.
      editor.AddOpening(Door with
      {
        Kind = EnOpeningKind.Window, Rect = new LilFaceRect(EnDimension.Z, 1, 0, 0, 2, 2), Inset = new LilInset(0.1f, 0.1f, 0.1f, 0.1f),
      });
      editor.AddOpening(Door with { Kind = EnOpeningKind.Hatch, Rect = new LilFaceRect(EnDimension.Z, 1, 3, 3, 1, 1) });

      // Assert: Both added.
      Assert.Equal(2, editor.Map.Openings.Count);
    }
  }

  /// <summary>Openings realizing passages.</summary>
  public sealed class OpeningPassageTests
  {
    [Fact]
    public void AddOpening_WithPassage_AppendsIdAndSetsPassageId()
    {
      // Arrange: A door passage; an unrelated opening first.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Door });
      editor.AddOpening(Door with { Rect = new LilFaceRect(EnDimension.X, 4, 3, 0, 1, 1) });

      // Act: Two openings for the passage.
      var first = editor.AddOpening(Door with { PassageId = passage });
      var second = editor.AddOpening(Door with { Kind = EnOpeningKind.Window, Rect = new LilFaceRect(EnDimension.X, 4, 0, 1, 1, 1), PassageId = passage });

      // Assert: Ascending ids in the list; each opening names the passage.
      Assert.Equal([first, second], editor.Map.Passages[0].OpeningIds);
      Assert.Equal(passage, editor.Map.Openings[first - 1].PassageId);
      Assert.Equal(passage, editor.Map.Openings[second - 1].PassageId);
      Assert.Equal(0, editor.Map.Openings[0].PassageId);
    }

    [Fact]
    public void AddOpening_SecretPassage_NeedsSecretOpening()
    {
      // Arrange: A secret door passage.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Door, Secret = true });

      // Act/Assert: A plain opening is rejected; a secret one is accepted.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { PassageId = passage }));
      editor.AddOpening(Door with { PassageId = passage, Secret = true });
      Assert.True(Assert.Single(editor.Map.Openings).Secret, "Accepted opening should be secret.");
    }

    [Fact]
    public void AddOpening_OneWayDoor_PassableOnlyFromAreaASide()
    {
      // Arrange: A one-way door from the hall (side A of plane X = 4) to the garden.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Door, Direction = EnPassageDirection.OneWay });

      // Act/Assert: Both sides or the garden side are rejected; the hall side is accepted.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { PassageId = passage }));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with
      {
        PassageId = passage, PassableFrom = EnOpeningPass.FromSideB,
      }));
      editor.AddOpening(Door with { PassageId = passage, PassableFrom = EnOpeningPass.FromSideA });
      Assert.Equal(EnOpeningPass.FromSideA, Assert.Single(editor.Map.Openings).PassableFrom);
    }

    [Fact]
    public void AddOpening_OneWayVent_AreaASideUnderChildOfAreaA_IsAccepted()
    {
      // Arrange: The garden (AreaA) hands its cells to a child; a one-way vent from the garden to the hall.
      var editor = NewEditor();
      var shed = editor.AddArea(new LilAreaSpec { SpaceId = 1, ParentId = Garden });
      editor.FillChildren(Garden, [new LilOwnerClaim(shed, Box(4, 0, 0, 5, 3, 1))]);
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Garden, AreaB = Hall, Kind = EnPassageKind.Vent, Direction = EnPassageDirection.OneWay });

      // Act: A vent passable from side B (the shed's cells).
      editor.AddOpening(Door with { Kind = EnOpeningKind.Vent, PassageId = passage, PassableFrom = EnOpeningPass.FromSideB });

      // Assert: Added.
      Assert.Single(editor.Map.Openings);
    }

    [Fact]
    public void AddOpening_BidirectionalPassage_NeedsBothSides()
    {
      // Arrange: A bidirectional door passage.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec
      {
        AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Door, Direction = EnPassageDirection.Bidirectional,
      });

      // Act/Assert: A one-sided opening is rejected.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with
      {
        Kind = EnOpeningKind.Hole, PassageId = passage, PassableFrom = EnOpeningPass.FromSideA,
      }));
    }

    [Fact]
    public void AddOpening_OneWayDrop_PassableOnlyFromAreaASide()
    {
      // Arrange: A one-way drop from the hall (side A of plane X = 4) to the garden.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Drop, Direction = EnPassageDirection.OneWay });

      // Act/Assert: Both sides or the garden side are rejected; the hall side is accepted.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with { Kind = EnOpeningKind.Hole, PassageId = passage }));
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.AddOpening(Door with
      {
        Kind = EnOpeningKind.Hole, PassageId = passage, PassableFrom = EnOpeningPass.FromSideB,
      }));
      editor.AddOpening(Door with { Kind = EnOpeningKind.Hole, PassageId = passage, PassableFrom = EnOpeningPass.FromSideA });
      Assert.Equal(EnOpeningPass.FromSideA, Assert.Single(editor.Map.Openings).PassableFrom);
    }

    [Fact]
    public void AddOpening_RemovedPassage_ThrowsArgumentException()
    {
      // Arrange: A removed passage.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = EnPassageKind.Door });
      editor.Map.Passages[0].Removed = true;

      // Act/Assert: Rejected.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { PassageId = passage }));
    }
  }

  /// <summary>Openings nobody can pass, and arches, which nothing can close.</summary>
  public sealed class ClosedOpeningTests
  {
    /// <summary>A lock.</summary>
    private static readonly LilCondition Lock = new() { Type = EnConditionType.ReqSolution, RequiresPoi = GraphTestCreate.Id(1) };

    [Fact]
    public void AddOpening_NobodyCanPass_IsAcceptedWithoutLocks()
    {
      // Arrange: Editor with the wall.
      var editor = NewEditor();
      var closed = Door with { PassableFrom = EnOpeningPass.None };

      // Act/Assert: No key would help, so a lock is refused; without one the door is added.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(closed with { Locks = [Lock] }));
      editor.AddOpening(closed);
      Assert.Equal(EnOpeningPass.None, Assert.Single(editor.Map.Openings).PassableFrom);
    }

    [Theory]
    [InlineData(EnPassageKind.Door, EnPassageDirection.Bidirectional)]
    [InlineData(EnPassageKind.Door, EnPassageDirection.OneWay)]
    [InlineData(EnPassageKind.Portal, EnPassageDirection.Bidirectional)]
    [InlineData(EnPassageKind.Portal, EnPassageDirection.OneWay)]
    public void AddOpening_NobodyCanPass_IsRefusedForEveryPassage(EnPassageKind kind, EnPassageDirection direction)
    {
      // Arrange: A planned passage.
      var editor = NewEditor();
      var passage = editor.AddPassage(new LilPassageSpec { AreaA = Hall, AreaB = Garden, Kind = kind, Direction = direction });

      // Act/Assert: Such an opening leads nowhere.
      var exception = EditorAssert.Rejected<InvalidOperationException>(editor,
        () => editor.AddOpening(Door with { PassageId = passage, PassableFrom = EnOpeningPass.None }));
      Assert.Contains("nobody can pass", exception.Message);
    }

    [Fact]
    public void AddOpening_Arch_IsOpenFromBothSides()
    {
      // Arrange: An arch that is anything else.
      var editor = NewEditor();
      var arch = Door with { Kind = EnOpeningKind.Arch };

      // Act/Assert: Refused; a plain arch is fine.
      foreach (var pass in new[] { EnOpeningPass.FromSideA, EnOpeningPass.FromSideB, EnOpeningPass.None })
        EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(arch with { PassableFrom = pass }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(arch with { Locks = [Lock] }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(arch with { Secret = true }));
      editor.AddOpening(arch);
    }
  }

  /// <summary>Locks of openings.</summary>
  public sealed class LockTests
  {
    [Fact]
    public void AddOpening_Locks_StoredSortedAsOwnCopy()
    {
      // Arrange: Two locks out of order.
      var editor = NewEditor();
      var low = new Guid("00000000-0000-0000-0000-000000000001");
      var high = new Guid("00000000-0000-0000-0000-000000000002");
      LilCondition[] locks =
        [new() { Type = EnConditionType.ReqSolution, RequiresPoi = high }, new() { Type = EnConditionType.ReqSolution, RequiresPoi = low }];

      // Act: Cut a locked door.
      editor.AddOpening(Door with { Locks = locks });

      // Assert: Sorted by POI; not the caller's instances.
      var stored = editor.Map.Openings[0].Locks;
      Assert.Equal([low, high], stored.Select(condition => condition.RequiresPoi));
      Assert.DoesNotContain(stored, condition => locks.Any(given => ReferenceEquals(given, condition)));
    }

    [Fact]
    public void AddOpening_InvalidLocks_ThrowArgumentException()
    {
      // Arrange: Editor with the wall.
      var editor = NewEditor();
      var poi = GraphTestCreate.Id(1);
      var key = new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = poi };

      // Act/Assert: Null list, null entry, empty POI, undefined type, repeated lock.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Locks = null! }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Locks = [null!] }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Locks = [key with { RequiresPoi = Guid.Empty }] }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Locks = [key with { Type = (EnConditionType)99 }] }));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.AddOpening(Door with { Locks = [key, key with { }] }));
    }
  }

  /// <summary>Removing openings.</summary>
  public sealed class RemoveOpeningTests
  {
    /// <summary>Editor over a fresh <see cref="TestMaps.TwoSpaceHouse"/> map (layout: see there).</summary>
    private static LevelMapEditor NewHouseEditor() => TestMaps.TwoSpaceHouse.CreateEditor();

    [Fact]
    public void RemoveOpening_ClearsFacesKeepsWall_DropsFromPassageAndDeletesItsPieces()
    {
      // Arrange: A door passage realized by a doorway; pieces of the doorway and of something else.
      var editor = NewHouseEditor();
      var passage = editor.AddPassage(new LilPassageSpec
      {
        AreaA = TestMaps.TwoSpaceHouse.Hall, AreaB = TestMaps.TwoSpaceHouse.Garden, Kind = EnPassageKind.Door,
      });
      var door = editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = 1, Rect = TestMaps.TwoSpaceHouse.DoorRect, Kind = EnOpeningKind.Doorway, PassageId = passage,
      });
      editor.MarkPassageRealized(passage);
      var window = editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, 4, 3, 0, 1, 1), Kind = EnOpeningKind.Window });
      var lamp = editor.AddEntity(new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Type = TestMaps.EntityType(editor, "prop.lamp"), SpaceId = 1, Anchor = new LilPoint(1, 1, 0),
        Position = new Vector3(1.5f, 1.5f, 0.5f),
      });
      AddPiece(editor, EnPieceSource.Opening, door, "frame");
      AddPiece(editor, EnPieceSource.Entity, lamp, "lamp");
      AddPiece(editor, EnPieceSource.Opening, window, "other.frame");

      // Act: Remove the doorway.
      editor.RemoveOpening(door);

      // Assert: The wall closes up with its finishes; the passage drops it and is planned again; only its pieces are gone.
      var space = editor.Map.Spaces[0];
      Assert.All(TestMaps.TwoSpaceHouse.DoorRect.Faces(), face => Assert.Equal(new LilFace(TestMaps.TwoSpaceHouse.Brick, 1, 1, 0), space.GetFace(face)));
      Assert.True(editor.Map.Openings[door - 1].Removed, $"Opening {door} should be removed.");
      Assert.Empty(editor.Map.Passages[passage - 1].OpeningIds);
      Assert.Equal(EnPassageState.Planned, editor.Map.Passages[passage - 1].State);
      Assert.Equal(["lamp", "other.frame"], PieceAssets(editor));
      AssertNoDanglingReferences(editor, TestMaps.TwoSpaceHouse.WorldSeed);
    }

    [Theory]
    [InlineData(EnFaceSide.A)]
    [InlineData(EnFaceSide.B)]
    public void RemoveOpening_WithPortalInIt_ThrowsUntilPortalRemoved(EnFaceSide side)
    {
      // Arrange: A portal in the doorway, entered from the given side.
      var editor = NewHouseEditor();
      var door = editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = TestMaps.TwoSpaceHouse.DoorRect, Kind = EnOpeningKind.Doorway });
      var portal = editor.AddPortal(new LilPortalSpec
      {
        From = new LilPortalEnd(1, TestMaps.TwoSpaceHouse.DoorRect, side),
        To = new LilPortalEnd(2, new LilFaceRect(EnDimension.Y, 2, 1, 0, 1, 2), EnFaceSide.B),
      });

      // Act/Assert: Refused while the portal lies in it; also through a fresh editor.
      EditorAssert.Rejected<InvalidOperationException>(editor, () => editor.RemoveOpening(door));
      var fresh = new LevelMapEditor(editor.Map, TestMaps.TwoSpaceHouse.WorldSeed);
      EditorAssert.Rejected<InvalidOperationException>(fresh, () => fresh.RemoveOpening(door));

      // Act: Remove the portal, then the opening.
      fresh.RemovePortal(portal);
      fresh.RemoveOpening(door);

      // Assert: Both are tombstones.
      Assert.True(editor.Map.Portals[0].Removed, "Portal should be removed.");
      Assert.True(editor.Map.Openings[0].Removed, "Opening should be removed.");
      AssertNoDanglingReferences(editor, TestMaps.TwoSpaceHouse.WorldSeed);
    }

    [Fact]
    public void RemoveOpening_FacesCanBeCutAgain()
    {
      // Arrange: A doorway, removed.
      var editor = NewHouseEditor();
      editor.RemoveOpening(editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = TestMaps.TwoSpaceHouse.DoorRect, Kind = EnOpeningKind.Doorway }));

      // Act: An arch over the same faces.
      var arch = editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = TestMaps.TwoSpaceHouse.DoorRect, Kind = EnOpeningKind.Arch });

      // Assert: A new id (Count + 1), stamped.
      Assert.Equal(2, arch);
      Assert.Equal(arch, editor.Map.Spaces[0].GetFace(TestMaps.TwoSpaceHouse.DoorRect.GetFace(1, 0)).Opening);
    }

    [Fact]
    public void RemoveOpening_UnknownZeroOrRemovedId_ThrowsArgumentExceptionAndChangesNothing()
    {
      // Arrange: A doorway, removed.
      var editor = NewHouseEditor();
      editor.RemoveOpening(editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = TestMaps.TwoSpaceHouse.DoorRect, Kind = EnOpeningKind.Doorway }));

      // Act/Assert: Removed, zero and unknown ids are rejected.
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemoveOpening(1));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemoveOpening(0));
      EditorAssert.Rejected<ArgumentException>(editor, () => editor.RemoveOpening(7));
    }
  }
}
