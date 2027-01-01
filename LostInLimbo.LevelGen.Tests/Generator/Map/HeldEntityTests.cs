using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Validator.MapValidatorFixtures;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Stacking;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>
/// Tests of entities that another one holds (<see cref="LilEntity.Hold"/>), in the room of <see cref="TestMaps.Stacking"/> with walls all around. Editor and
/// validator have to agree, so each pose is put to both.
/// </summary>
public sealed class HeldEntityTests
{
  /// <summary>Where a rail holds things, in its frame.</summary>
  private static readonly Vector3[] RailHolds = [new(-0.1f, 0.06f, 0f), new(0.1f, 0.06f, 0f)];

  /// <summary>A rail in the middle of the south wall of cell (2, 0, 0), and where it is.</summary>
  private static readonly LilEntitySpec SouthRail = Grid(0, new Vector3(2.5f, 0f, 0.75f), new LilPoint(2, 0, 0), EnMount.YMinus);

  /// <summary>The room with its walls and types.</summary>
  private sealed class Room
  {
    /// <summary>Create it.</summary>
    public Room()
    {
      Editor = CreateEditor();
      var wall = Editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "tile", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.Mountable, Thickness = 0.2f,
      });
      foreach (var (axis, plane) in new[] { (EnDimension.X, 0), (EnDimension.X, 4), (EnDimension.Y, 4) })
        Editor.FillFaces(Space, new LilFaceRect(axis, plane, 0, 0, 4, 2), new LilFace(wall, 0, 0, 0));
      Rail = Editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "held.rail", Box = new(new Vector3(-0.15f, 0f, -0.02f), new Vector3(0.15f, 0.08f, 0.02f)), Occupancy = EnOccupancy.Surface, Holds = RailHolds,
      });
      Towel = Editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "held.towel", Box = new(new Vector3(-0.08f, -0.02f, -0.3f), new Vector3(0.08f, 0.02f, 0.02f)), Occupancy = EnOccupancy.Body, RestFaces = EnRestFaces.None,
        Holds = [new Vector3(0f, 0.02f, -0.1f)], Surfaces = [new LilEntitySurface(new Vector3(-0.08f, -0.02f, 0.02f), new Vector3(0.08f, 0.02f, 0.02f))],
      });
      Stand = Editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "held.stand", Box = new(new Vector3(-0.05f, -0.05f, 0f), new Vector3(0.05f, 0.05f, 0.3f)), Occupancy = EnOccupancy.Body, RestFaces = EnRestFaces.Bottom,
        Holds = [new Vector3(0f, 0f, 0.3f)],
      });
      Ring = Editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "held.ring", Box = new(new Vector3(-0.05f, -0.05f, -0.02f), new Vector3(0.05f, 0.05f, 0.02f)), Occupancy = EnOccupancy.Body, RestFaces = EnRestFaces.None,
      });
    }

    /// <summary>Editor of the map.</summary>
    public LevelMapEditor Editor { get; }

    /// <summary>Types: a rail on a wall without a body, with two holds; a towel; a stand that stands on furniture, with a hold on top; and a ring for it.</summary>
    public ushort Rail { get; }

    /// <inheritdoc cref="Rail"/>
    public ushort Towel { get; }

    /// <inheritdoc cref="Rail"/>
    public ushort Stand { get; }

    /// <inheritdoc cref="Rail"/>
    public ushort Ring { get; }

    /// <summary>Something where an entity holds it.</summary>
    public LilEntitySpec In(int support, ushort type, int hold)
    {
      var holder = Editor.Map.Entities[support - 1];
      var place = StackingRules.HoldPosition(holder, Editor.Map.EntityTypes[holder.Type].Holds[hold]);
      return On(support, type, place, holder.Anchor, holder.Rotation) with { Hold = hold };
    }

    /// <summary>Ask the editor about a spec, put it into the map behind its back, and ask the validator: both have to report the same codes.</summary>
    /// <returns>The codes.</returns>
    public IReadOnlyList<EnIssueCode> Codes(LilEntitySpec spec)
    {
      var refused = Editor.FindEntityConflicts(spec).Select(issue => issue.Code).ToList();
      var map = Editor.Map;
      map.Entities.Add(new LilEntity
      {
        Id = map.Entities.Count + 1, Kind = spec.Kind, Type = spec.Type, SpaceId = spec.SpaceId, Position = spec.Position, Rotation = spec.Rotation, Anchor = spec.Anchor,
        Mount = spec.Mount, Support = spec.Support, Hold = spec.Hold,
      });
      var found = Validate(map).Issues;
      Assert.True(refused.SequenceEqual(found.Select(issue => issue.Code)), $"Editor: {string.Join(", ", refused)}; validator: {string.Join("; ", found.Select(issue => issue.Message))}");
      Assert.All(found, issue => Assert.Contains(LilIssueSubject.Entity(map.Entities.Count), issue.Subjects));
      return refused;
    }
  }

  [Theory]
  [InlineData(EnMount.YMinus, 2.5f, 0f, 2, 0, 0)]
  [InlineData(EnMount.XPlus, 4f, 2.5f, 3, 2, 90)]
  [InlineData(EnMount.YPlus, 2.5f, 4f, 2, 3, 180)]
  [InlineData(EnMount.XMinus, 0f, 2.5f, 0, 2, 270)]
  public void FlatThingOnAnyWall_HoldsOneAtEachHold_AndNoneClaimsTheFloor(EnMount wall, float x, float y, int cellX, int cellY, int degrees)
  {
    // Arrange: A rail on the wall, its back to it.
    var room = new Room();
    var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI * degrees / 180);
    var cell = new LilPoint(cellX, cellY, 0);
    var rail = room.Editor.AddEntity(Grid(room.Rail, new Vector3(x, y, 0.6f), cell, wall, rotation));

    // Act: A towel at each of its holds.
    var first = room.Editor.AddEntity(room.In(rail, room.Towel, 0));
    var codes = room.Codes(room.In(rail, room.Towel, 1));

    // Assert: Both are fine, turned with the rail, and the cell before the wall stays free.
    Assert.Empty(codes);
    Assert.Equal(0, room.Editor.Map.Entities[first - 1].Hold);
    Assert.Equal(0.06f, Vector3.Dot(room.Editor.Map.Entities[first - 1].Position - new Vector3(x, y, 0.6f), Vector3.Transform(Vector3.UnitY, rotation)), 1e-4f);
    Assert.False(room.Editor.IsVolumeHeld(Space, cell), "The towels hold the floor cell.");
  }

  [Theory]
  [InlineData(0.01f, 0, EnIssueCode.MapEntityHoldInvalid)] // beside the hold
  [InlineData(0.0005f, 0, null)] // within rounding
  [InlineData(0f, 90, EnIssueCode.MapEntityHoldInvalid)] // turned another way
  [InlineData(0f, 360, null)] // the same turn, as the negated quaternion
  public void PoseOffTheHold_IsRefused(float off, int degrees, EnIssueCode? code)
  {
    // Arrange: A stand on the table that holds a ring, which may be turned without leaving its place.
    var room = new Room();
    var table = room.Editor.AddEntity(Grid(Table, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0)));
    var stand = room.Editor.AddEntity(On(table, room.Stand, new Vector3(1.5f, 1.5f, TableTop), new LilPoint(1, 1, 0)));
    var spec = room.In(stand, room.Ring, 0);

    // Act: The ring a little off.
    var codes = room.Codes(spec with { Position = spec.Position + off * Vector3.UnitX, Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI * degrees / 180) });

    // Assert: It is exactly where it is held, or refused. What holds it may itself stand on something.
    Assert.Equal(code is { } expected ? [expected] : [], codes);
  }

  [Theory]
  [InlineData(2)]
  [InlineData(-1)]
  public void UnknownHold_IsRefused(int hold)
  {
    // Arrange: A rail with two holds.
    var room = new Room();
    var rail = room.Editor.AddEntity(SouthRail with { Type = room.Rail });
    var spec = room.In(rail, room.Towel, 0) with { Hold = hold };

    // Act/Assert: There is no such hold; a negative one is no valid input at all.
    if (hold < 0) Assert.Throws<ArgumentException>("spec", () => room.Editor.AddEntity(spec));
    else Assert.Equal([EnIssueCode.MapEntitySupportInvalid], room.Codes(spec));
  }

  [Fact]
  public void HoldWithoutASupport_IsRefused()
  {
    // Arrange: A lamp on the floor that says something holds it.
    var room = new Room();
    var spec = Grid(Lamp, new Vector3(2.5f, 2.5f, 0f), new LilPoint(2, 2, 0));
    var lamp = room.Editor.AddEntity(spec);

    // Act/Assert: The editor doesn't take it, and the validator reports it.
    Assert.Throws<ArgumentException>("spec", () => room.Editor.FindEntityConflicts(spec with { Hold = 0 }));
    room.Editor.Map.Entities[lamp - 1].Hold = 0;
    IssueAssert.SingleIssue(Validate(room.Editor.Map), EnIssueCode.MapEntityHoldInvalid, LilIssueSubject.Entity(lamp));
  }

  [Fact]
  public void SecondThingAtAHold_IsRefused()
  {
    // Arrange: A rail with a towel.
    var room = new Room();
    var rail = room.Editor.AddEntity(SouthRail with { Type = room.Rail });
    var towel = room.Editor.AddEntity(room.In(rail, room.Towel, 0));

    // Act: Another one there. It overlaps the first as well.
    var issues = room.Editor.FindEntityConflicts(room.In(rail, room.Towel, 0));
    var codes = room.Codes(room.In(rail, room.Towel, 0));

    // Assert: The editor names both.
    Assert.Equal([EnIssueCode.MapEntityHoldInvalid, EnIssueCode.MapEntityStackOverlap], codes);
    Assert.Equal([LilIssueSubject.Entity(rail), LilIssueSubject.Entity(towel)], issues[0].Subjects);

    // Act/Assert: Once the first one is gone, there is room again.
    var fresh = new Room();
    fresh.Editor.AddEntity(SouthRail with { Type = fresh.Rail });
    fresh.Editor.RemoveEntity(fresh.Editor.AddEntity(fresh.In(rail, fresh.Towel, 0)));
    Assert.Empty(fresh.Codes(fresh.In(rail, fresh.Towel, 0)));
  }

  [Fact]
  public void StandingOn_IsNotBeingHeld()
  {
    // Arrange: A rail with a towel that has a surface on top, and a stand on the table.
    var room = new Room();
    var rail = room.Editor.AddEntity(SouthRail with { Type = room.Rail });
    var towel = room.Editor.AddEntity(room.In(rail, room.Towel, 0));

    // Act/Assert: Nothing stands on a rail, which has no surface, nor on what is held.
    Assert.Equal([EnIssueCode.MapEntitySupportInvalid], room.Editor.FindEntityConflicts(room.In(rail, room.Towel, 1) with { Hold = null }).Select(issue => issue.Code));
    var onTowel = On(towel, Keys, room.Editor.Map.Entities[towel - 1].Position + new Vector3(0f, 0f, 0.02f), new LilPoint(2, 0, 0));
    Assert.Equal([EnIssueCode.MapEntityNotOnSurface], room.Codes(onTowel));
  }

  [Fact]
  public void HeldThing_MayHoldAnother()
  {
    // Arrange: A rail with a towel.
    var room = new Room();
    var rail = room.Editor.AddEntity(SouthRail with { Type = room.Rail });
    var towel = room.Editor.AddEntity(room.In(rail, room.Towel, 0));

    // Act/Assert: A ring pinned to the towel.
    Assert.Empty(room.Codes(room.In(towel, room.Ring, 0)));
  }

  [Fact]
  public void HeldThing_CollidesWithItsNeighbours()
  {
    // Arrange: A rail, and a nightstand below it that leaves the rail alone, but not what hangs there.
    var room = new Room();
    room.Editor.AddEntity(Grid(Nightstand, new Vector3(2.5f, 0.35f, 0f), new LilPoint(2, 0, 0)));
    var rail = room.Editor.AddEntity(SouthRail with { Type = room.Rail });

    // Act/Assert: The towel would hang into it.
    Assert.Equal([EnIssueCode.MapEntityOverlap], room.Codes(room.In(rail, room.Towel, 0)));
  }

  [Fact]
  public void Removal_TakesWhatIsHeldAlong_ButNotTheHolder()
  {
    // Arrange: A rail with two towels.
    var room = new Room();
    var rail = room.Editor.AddEntity(SouthRail with { Type = room.Rail });
    var (first, second) = (room.Editor.AddEntity(room.In(rail, room.Towel, 0)), room.Editor.AddEntity(room.In(rail, room.Towel, 1)));
    var entities = room.Editor.Map.Entities;

    // Act/Assert: Without a towel, the rest stays.
    room.Editor.RemoveEntity(first);
    Assert.Equal([false, true, false], new[] { rail, first, second }.Select(id => entities[id - 1].Removed));

    // Act/Assert: Without the rail, the other one goes too.
    room.Editor.RemoveEntity(rail);
    Assert.True(entities[second - 1].Removed);
    IssueAssert.Clean(Validate(room.Editor.Map));
  }
}
