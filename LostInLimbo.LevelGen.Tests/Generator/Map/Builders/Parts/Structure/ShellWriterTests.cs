using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;
using LostInLimbo.LevelGen.Support.Catalogs;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Structure;

/// <summary>Tests <see cref="ShellWriter"/> with home's boundary types.</summary>
public sealed class ShellWriterTests
{
  /// <summary>A map with one space, home's catalog and rooms of zones over boxes; ids in the given order.</summary>
  private static MapBuildContext Rooms(params (string? Zone, LilBox Box)[] rooms)
  {
    var context = new MapBuildContext(new LilMap(), CnfLevelGeneration.Default, new LilWorld().Stats, 1, HomeCatalog.Shared);
    context.Editor.AddSpace();
    foreach (var (zone, box) in rooms)
      context.Editor.FillOwners(1, box,
        context.Editor.AddArea(new LilAreaSpec { SpaceId = 1, Theme = zone is null ? null : HomeCatalog.ThemeKey, Zone = zone }));
    return context;
  }

  /// <summary>A box by its corner and size.</summary>
  private static LilBox Box(int x, int y, int z, int sizeX, int sizeY, int sizeZ) => new(new LilPoint(x, y, z), new LilPoint(sizeX, sizeY, sizeZ));

  /// <summary>Write all faces of the first room.</summary>
  private static AreaBrief WriteAll(MapBuildContext context, EnBoundaryRole? role = null)
  {
    var brief = AreaBriefs.Read(context, context.Map.Areas[0]);
    ShellWriter.Write(context, brief, brief.Envelope, role);
    return brief;
  }

  /// <summary>Key of the boundary type of a face; empty for none.</summary>
  private static string TypeAt(MapBuildContext context, EnDimension axis, int x, int y, int z)
  {
    var type = context.Map.Spaces[0].GetFace(new LilFaceRef(new LilPoint(x, y, z), axis)).BoundaryType;
    return type == 0 ? "" : context.Map.Strings[context.Map.BoundaryTypes[type].Key];
  }

  [Fact]
  public void Write_GivesEachFaceTheTypeOfItsRole()
  {
    // Arrange: A living room with a hall at +X, a balcony at +Y, a bedroom above half of it, and nothing on the other sides.
    var context = Rooms(("living", Box(0, 0, 0, 2, 2, 1)), ("hall", Box(2, 0, 0, 1, 2, 1)),
      ("balcony", Box(0, 2, 0, 2, 1, 1)), ("bedroom", Box(0, 0, 1, 1, 2, 1)));

    // Act: Write its shell.
    WriteAll(context);

    // Assert: Inner wall to the hall, outer walls to the open balcony and to nothing; a floor between storeys and a roof.
    Assert.Equal("wall.partition", TypeAt(context, EnDimension.X, 2, 1, 0));
    Assert.Equal("wall.exterior", TypeAt(context, EnDimension.Y, 1, 2, 0));
    Assert.Equal("wall.exterior", TypeAt(context, EnDimension.X, 0, 1, 0));
    Assert.Equal("wall.exterior", TypeAt(context, EnDimension.Y, 0, 0, 0));
    Assert.Equal("slab.floor", TypeAt(context, EnDimension.Z, 0, 0, 0));
    Assert.Equal("slab.floor", TypeAt(context, EnDimension.Z, 0, 1, 1));
    Assert.Equal("slab.roof", TypeAt(context, EnDimension.Z, 1, 1, 1));

    // Assert: Nothing within the room or away from it.
    Assert.Equal("", TypeAt(context, EnDimension.X, 1, 0, 0));
    Assert.Equal("", TypeAt(context, EnDimension.X, 3, 0, 0));
    Assert.Null(context.Failure);
  }

  [Fact]
  public void Write_AroundAnAreaOfAnyShape_ClosesIt()
  {
    // Arrange: An L-shaped area.
    var context = Rooms(("living", Box(0, 0, 0, 3, 1, 2)));
    context.Editor.FillOwners(1, Box(0, 1, 0, 1, 2, 2), 1);

    // Act: Write its shell.
    var brief = WriteAll(context);

    // Assert: Every outer face has a boundary, and only those.
    Assert.All(brief.Envelope, face => Assert.True(context.Map.Spaces[0].GetFace(face.Face).BoundaryType != 0, $"{face.Face} is open."));
    var written = 0;
    foreach (var cell in Box(-1, -1, -1, 6, 6, 5).Cells())
      foreach (var axis in Enum.GetValues<EnDimension>())
        if (context.Map.Spaces[0].GetFace(new LilFaceRef(cell, axis)).BoundaryType != 0) written++;
    Assert.Equal(brief.Envelope.Count, written);
  }

  [Fact]
  public void Write_LeavesFacesWithABoundaryAlone()
  {
    // Arrange: One face already has a wall of another kind, written after the brief was read.
    var context = Rooms(("living", Box(0, 0, 0, 2, 2, 2)));
    var brief = AreaBriefs.Read(context, context.Map.Areas[0]);
    var party = CatalogEntries.AddBoundaryType(context.Editor, context.Catalog, "wall.party");
    context.Editor.SetFace(1, new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.X), new LilFace(party, 0, 0, 0));

    // Act: Write the shell.
    ShellWriter.Write(context, brief, brief.Envelope);

    // Assert: That one stays, its neighbor is new.
    Assert.Equal("wall.party", TypeAt(context, EnDimension.X, 0, 0, 0));
    Assert.Equal("wall.exterior", TypeAt(context, EnDimension.X, 0, 1, 0));
  }

  [Fact]
  public void Write_WithARole_UsesItEverywhere()
  {
    // Arrange: A room alone.
    var context = Rooms(("living", Box(0, 0, 0, 2, 2, 2)));

    // Act: Write inner walls to nothing.
    WriteAll(context, EnBoundaryRole.InteriorWall);

    // Assert: They are what was asked for.
    Assert.Equal("wall.partition", TypeAt(context, EnDimension.X, 2, 1, 1));
  }

  [Fact]
  public void Write_BesideAnAreaWithATheme_TakesThatTheme()
  {
    // Arrange: An area without a theme, beside a room.
    var context = Rooms((null, Box(0, 0, 0, 1, 1, 1)), ("living", Box(1, 0, 0, 1, 1, 1)));
    var brief = AreaBriefs.Read(context, context.Map.Areas[0]);

    // Act: Write only the wall between them.
    ShellWriter.Write(context, brief, brief.Envelope.Where(face => face.AreaId == 2));

    // Assert: The room decides, on whichever side it is.
    Assert.Equal("wall.exterior", TypeAt(context, EnDimension.X, 1, 0, 0));
    Assert.Null(context.Failure);
  }

  [Fact]
  public void Write_WithoutABoundaryTypeForTheRole_FailsTheRun()
  {
    // Arrange: An area without a theme, alone.
    var context = Rooms((null, Box(0, 0, 0, 1, 1, 1)));

    // Act: Write its shell.
    WriteAll(context);

    // Assert: The faces stay open, and the run says why.
    Assert.Equal("", TypeAt(context, EnDimension.X, 0, 0, 0));
    Assert.Contains("no boundary type for", context.Failure);
  }
}
