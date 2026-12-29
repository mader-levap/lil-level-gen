using System.Numerics;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests;

/// <summary>Tests that the library writes numbers in one format, whatever the system's culture is.</summary>
public sealed class CultureTests
{
  #region Data types

  /// <summary>Values whose text goes into messages, with that text.</summary>
  public static TheoryData<object, string> Values => new()
  {
    { new LilPoint(-1, 2, -3), "LilPoint { X = -1, Y = 2, Z = -3 }" },
    {
      new LilBox(new LilPoint(-1, 2, 3), new LilPoint(4, 5, 6)),
      "LilBox { Min = LilPoint { X = -1, Y = 2, Z = 3 }, Size = LilPoint { X = 4, Y = 5, Z = 6 }, Max = LilPoint { X = 3, Y = 7, Z = 9 }, Volume = 120, "
        + "IsValid = True, IsWithinLimits = True }"
    },
    { new LilFaceRef(new LilPoint(-1, 2, 3), EnDimension.X), "LilFaceRef { Cell = LilPoint { X = -1, Y = 2, Z = 3 }, Axis = X, Plane = -1, IsWithinLimits = True }" },
    {
      new LilFaceRect(EnDimension.X, -1, -2, 3, 4, 5),
      "LilFaceRect { Axis = X, Plane = -1, MinU = -2, MinV = 3, SizeU = 4, SizeV = 5, MaxU = 2, MaxV = 8, Count = 20, IsValid = True, IsWithinLimits = True }"
    },
    { new LilInset(-0.5f, 0.25f, 0f, 1f), "LilInset { MinU = -0.5, MinV = 0.25, MaxU = 0, MaxV = 1 }" },
    { new LilCell(EnCellFill.Solid, EnCellShape.Full, 3, -4), "LilCell { Fill = Solid, Shape = Full, Material = 3, Feature = -4, IsCanonical = False }" },
    { new LilFace(1, 2, 3, -4) { Dominant = EnFaceSide.B }, "LilFace { BoundaryType = 1, FinishA = 2, FinishB = 3, Opening = -4, Dominant = B, IsEmpty = False }" },
    { new LilFace(1, 2, 3, 0), "LilFace { BoundaryType = 1, FinishA = 2, FinishB = 3, Opening = 0, Dominant = , IsEmpty = False }" },
  };

  [Theory]
  [MemberData(nameof(Values))]
  public void ToString_OfAValueNamedInMessages_IsTheSameInEveryCulture(object value, string expected)
  {
    // Act: Write it under a culture with other signs.
    var text = ForeignCulture.Run(value.ToString);

    // Assert: English signs.
    Assert.Equal(expected, text);
  }

  #endregion

  #region Issues

  /// <summary>Ways to break the fully populated map, each named by what the issue then says a number about.</summary>
  private static readonly Dictionary<string, Action<LilMap>> Breaks = new()
  {
    ["boundary thickness"] = map => map.BoundaryTypes[1].Thickness = 1.5f,
    ["entity type box"] = map => map.EntityTypes[1].Box = map.EntityTypes[1].Box with { Min = new Vector3(5.5f, 0f, 0f) },
    ["entity type inner box"] = map => map.EntityTypes[1].InnerBox = map.EntityTypes[1].Box with { Min = new Vector3(-5.5f, 0f, 0f) },
    ["entity type map collision box"] = map => map.EntityTypes[1].MapCollisions = [new(new Vector3(-5.5f, 0f, 0f), map.EntityTypes[1].Box.Max)],
    ["inset"] = map => map.Openings.First(opening => !opening.Removed).Inset = new LilInset(-0.5f, 0f, 0f, 0f),
    ["frame protrusion"] = map => map.Openings.First(opening => !opening.Removed).FrameProtrusion = 5.5f,
    ["dressing depth"] = map => map.Openings.First(opening => !opening.Removed && opening.DressingFront != 0).DressingFrontDepth = 5.5f,
    ["position"] = map => map.Entities[0].Position -= new Vector3(3.25f, 0f, 0f),
    ["rotation"] = map => map.Entities[0].Rotation = new Quaternion(-0.5f, 0f, 0f, 0.25f),
    ["infinite rotation"] = map => map.Entities[0].Rotation = new Quaternion(float.PositiveInfinity, -0.5f, 0f, 0f),
    ["piece scale"] = map => map.Pieces[0].Scale = new Vector3(-0.5f, 1f, 1f),
    ["map degeneration"] = map => map.Degeneration = -0.5f,
    ["map wear"] = map => map.Wear = -0.5f,
    ["area wear"] = map => map.Areas[1].Wear = 1.5f,
    ["feature inner box"] = map => map.Features.First(feature => !feature.Removed).InnerMin = new Vector3(-0.5f, 0f, 0f),
    ["area bounds"] = map => map.Areas[1].Bounds = new LilBox(new LilPoint(-30, -30, 0), new LilPoint(1, 1, 1)),
    ["anchor"] = map => map.Entities[0].Anchor = new LilPoint(-30, -30, -1),
    ["parent id"] = map => map.Areas[1].ParentId = -7,
  };

  /// <summary>Names of <see cref="Breaks"/>.</summary>
  public static TheoryData<string> BreakNames => new(Breaks.Keys);

  [Theory]
  [MemberData(nameof(BreakNames))]
  public void Validate_ABrokenMap_GivesEqualResultsInEveryCulture(string what)
  {
    // Arrange: A map with one broken value.
    var map = TestMaps.FullyPopulated.Create();
    Breaks[what](map);
    LilResult Validate() => new MapValidator(map, CnfValidMapOpt.Default with { Enabled = true }).Validate();

    // Act: Validate it under two cultures.
    var expected = ForeignCulture.RunInvariant(Validate);
    var actual = ForeignCulture.Run(Validate);

    // Assert: The same issues, messages included; one of them writes a fraction or a negative number.
    Assert.True(expected.Issues.Any(issue => issue.Message.Any(char.IsDigit) && (issue.Message.Contains('.') || issue.Message.Contains('-'))),
      $"No number to compare: {string.Join(" | ", expected.Issues.Select(issue => issue.Message))}.");
    Assert.Equal(expected.Issues.Select(issue => issue.Message), actual.Issues.Select(issue => issue.Message));
    Assert.True(expected == actual, $"{what}: the results differ.");
  }

  [Fact]
  public void FindEntityConflicts_GivesEqualIssuesInEveryCulture()
  {
    // Arrange: A 1 m deep body half over a missing floor at negative coordinates, and a book pushed into a thick wall.
    var editor = TestMaps.Thickness.CreateEditor(3);
    editor.FillFaces(TestMaps.Thickness.Space, new LilFaceRect(EnDimension.Z, 0, 1, 1, 1, 1), new LilFace(0, 0, 0, 0));
    var wide = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "test.wide", Box = new(new Vector3(-0.59f, -0.3f, 0f), new Vector3(0.59f, 0.3f, 0.5f)), Occupancy = EnOccupancy.Body,
    });
    var specs = new[]
    {
      TestMaps.Thickness.Grid(wide, new Vector3(2.41f, 1.5f, 0f), new LilPoint(2, 1, 0), EnMount.Floor), // low contact, in percent
      TestMaps.Thickness.Grid(wide, new Vector3(-0.5f, -0.5f, 0f), new LilPoint(-1, -1, 0), EnMount.Floor), // unowned cells
    };
    List<string> Messages() => specs.SelectMany(spec => editor.FindEntityConflicts(spec)).Select(issue => issue.Message).ToList();

    // Act: Ask under two cultures.
    var expected = ForeignCulture.RunInvariant(Messages);
    var actual = ForeignCulture.Run(Messages);

    // Assert: The same messages.
    Assert.True(expected.Any(message => message.Contains('%')) && expected.Any(message => message.Contains('-')), string.Join(" | ", expected));
    Assert.Equal(expected, actual);
  }

  #endregion

  #region Exceptions

  /// <summary>Calls of the editor with a wrong number, each named by that number.</summary>
  private static readonly Dictionary<string, Action> BadCalls = new()
  {
    ["boundary thickness"] = () => TestMaps.Thickness.CreateEditor(3).AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = "test.thick", Kind = EnBoundaryKind.Wall, Thickness = -1.5f,
    }),
    ["entity type box"] = () => TestMaps.Thickness.CreateEditor(3).AddEntityType(new LilEntityTypeSpec
    {
      Key = "test.box", Box = new(new Vector3(0.5f), new Vector3(-0.5f)), Occupancy = EnOccupancy.Body,
    }),
    ["position"] = () => TestMaps.Thickness.CreateEditor(3).AddEntity(
      TestMaps.Thickness.Grid(TestMaps.Thickness.Dresser, new Vector3(-1.5f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor)),
    ["rotation"] = () => TestMaps.Thickness.CreateEditor(3).AddEntity(
      TestMaps.Thickness.Grid(TestMaps.Thickness.Dresser, new Vector3(1.5f, 1.5f, 0f), new LilPoint(1, 1, 0), EnMount.Floor, new Quaternion(-0.5f, 0f, 0f, 0.25f))),
    ["inset"] = () => TestMaps.Thickness.CreateEditor(3).AddOpening(new LilOpeningSpec
    {
      SpaceId = TestMaps.Thickness.Space, Rect = new LilFaceRect(EnDimension.Y, 0, 1, 1, 1, 1), Kind = EnOpeningKind.Window, Inset = new LilInset(-0.5f, 0f, 0f, 0f),
    }),
  };

  /// <summary>Names of <see cref="BadCalls"/>.</summary>
  public static TheoryData<string> BadCallNames => new(BadCalls.Keys);

  [Theory]
  [MemberData(nameof(BadCallNames))]
  public void EditorException_HasTheSameMessageInEveryCulture(string what)
  {
    // Arrange: The call, keeping only the first line: .NET adds the actual value of an argument itself, in the culture.
    string Message() => Assert.ThrowsAny<ArgumentException>(BadCalls[what]).Message.Split('\n')[0];

    // Act: Make it under two cultures.
    var (expected, actual) = (ForeignCulture.RunInvariant(Message), ForeignCulture.Run(Message));

    // Assert: The same message, with a number in it.
    Assert.True(expected.Contains("-1.5", StringComparison.Ordinal) || expected.Contains("-0.5", StringComparison.Ordinal), expected);
    Assert.Equal(expected, actual);
  }

  #endregion
}
