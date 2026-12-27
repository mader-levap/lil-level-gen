using System.Numerics;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.Pieces;

/// <summary>Tests of <see cref="OpeningParts"/>: which asset stands in for a chosen one in a joined row or a mirrored opening.</summary>
public sealed class OpeningPartsTests
{
  /// <summary>
  /// A window "w" with parts "l", "m" and "r" and the twin "w2". Each part has a twin of its own, named with a 2, except the
  /// ones left out.
  /// </summary>
  private static Dictionary<string, ThmAsset> Assets(string withoutTwin = "", string missing = "")
  {
    var assets = new Dictionary<string, ThmAsset>
    {
      ["w"] = new() { Mirror = "w2", Parts = new ThmOpeningParts { Left = "l", Middle = "m", Right = "r" } }, ["plain"] = new(),
    };
    foreach (var part in new[] { "l", "m", "r" })
      if (part != missing) assets.Add(part, new ThmAsset { Mirror = part == withoutTwin ? null : part + "2" });
    return assets;
  }

  [Theory]
  [InlineData(false, true, false, "l")]
  [InlineData(true, true, false, "m")]
  [InlineData(true, false, false, "r")]
  [InlineData(false, true, true, "r")]
  [InlineData(true, true, true, "m")]
  [InlineData(true, false, true, "l")]
  public void Standing_InARow_IsThePartAtThatEnd(bool joinedMin, bool joinedMax, bool isTurned, string expected)
  {
    // Act: The asset of an opening joined on the given sides.
    var key = OpeningParts.Standing(Assets(), "w", new JoinedSides(joinedMin, joinedMax), isTurned, isMirrored: false);

    // Assert: Left at the minimum end; turned round, the ends swap.
    Assert.True(key == expected, $"Got {key}, expected {expected}.");
  }

  [Theory]
  [InlineData(false, true, "r2")]
  [InlineData(true, true, "m2")]
  [InlineData(true, false, "l2")]
  public void Standing_InAMirroredRow_IsTheTwinOfTheOppositePart(bool joinedMin, bool joinedMax, string expected)
  {
    // Act: The same row, mirrored.
    var key = OpeningParts.Standing(Assets(), "w", new JoinedSides(joinedMin, joinedMax), isTurned: false, isMirrored: true);

    // Assert: The mirror image of the whole row.
    Assert.True(key == expected, $"Got {key}, expected {expected}.");
  }

  [Theory]
  [InlineData("l", "")]
  [InlineData("m", "")]
  [InlineData("r", "")]
  [InlineData("", "l")]
  [InlineData("", "m")]
  [InlineData("", "r")]
  public void Standing_InAMirroredRow_WithOnePartThatHasNoTwin_LeavesTheWholeRow(string withoutTwin, string missing)
  {
    // Arrange: One part without a twin, or missing from the table.
    var assets = Assets(withoutTwin, missing);

    // Act: Both ends and the middle.
    var keys = new[] { new JoinedSides(false, true), new JoinedSides(true, true), new JoinedSides(true, false) }
      .Select(joined => OpeningParts.Standing(assets, "w", joined, isTurned: false, isMirrored: true));

    // Assert: No part is mirrored on its own.
    Assert.Equal(["l", "m", "r"], keys);
  }

  [Theory]
  [InlineData("w", false, false, "w")]
  [InlineData("w", false, true, "w2")]
  [InlineData("plain", false, true, "plain")]
  [InlineData("plain", true, false, "plain")]
  [InlineData("unknown", true, true, "unknown")]
  public void Standing_AloneOrWithoutParts_IsTheAssetOrItsTwin(string chosen, bool isJoined, bool isMirrored, string expected)
  {
    // Act: The asset of an opening that is alone, or joined although its asset has no parts.
    var key = OpeningParts.Standing(Assets(), chosen, new JoinedSides(false, isJoined), isTurned: false, isMirrored);

    // Assert: Mirrored, its twin; without one, or unknown, itself.
    Assert.True(key == expected, $"{chosen}: got {key}, expected {expected}.");
  }

  [Theory]
  [InlineData(0.3f, 0.3f)]
  [InlineData(0f, 0f)]
  [InlineData(-0.1f, 0f)] // sunk into the wall
  [InlineData(null, 0f)]
  public void DressingDepth_IsHowFarTheBoxStandsOut(float? reach, float expected)
  {
    // Arrange: A dressing whose box reaches that far, or that has none.
    var dressing = new ThmAsset { BoxMin = reach is null ? null : new Vector3(0f, -1f, 0f), BoxMax = reach is { } y ? new Vector3(1f, y, 1f) : null };

    // Act/Assert: Never negative.
    Assert.Equal(expected, OpeningParts.DressingDepth(dressing));
  }

  [Theory]
  [InlineData(false, false, false, 0.1f)] // the left part
  [InlineData(true, false, false, 0.3f)]
  [InlineData(false, true, false, 0.3f)]  // on the back, seen the other way round
  [InlineData(true, true, false, 0.1f)]
  [InlineData(false, false, true, 0.2f)]  // the twin of the right part
  public void DressingDepth_OfAChosenDressing_IsThatOfThePartDrawn(bool isTurned, bool isBack, bool isMirrored, float expected)
  {
    // Arrange: Parts and twins of different depths, on an opening joined at its upper end.
    var depths = new Dictionary<string, float> { ["l"] = 0.1f, ["l2"] = 0.4f, ["r"] = 0.3f, ["r2"] = 0.2f };
    var assets = Assets();
    foreach (var (key, depth) in depths) assets[key] = assets.GetValueOrDefault(key, new ThmAsset()) with { BoxMin = Vector3.Zero, BoxMax = new Vector3(1f, depth, 1f) };

    // Act: Its depth.
    var actual = OpeningParts.DressingDepth(assets, "w", new JoinedSides(false, true), isTurned, isBack, isMirrored);

    // Assert: That of the part; an unknown dressing has none.
    Assert.True(actual == expected, $"Got {actual}, expected {expected}.");
    Assert.Equal(0f, OpeningParts.DressingDepth(assets, "unknown", default, isTurned, isBack, isMirrored));
  }

  [Fact]
  public void FrameInPlane_TurnedRound_SwapsOnlyLeftAndRight()
  {
    // Arrange: A frame of four widths.
    var frame = new LilInset(1f, 2f, 3f, 4f);

    // Act/Assert: Bottom and top stay.
    Assert.Equal(frame, OpeningParts.FrameInPlane(frame, isTurned: false));
    Assert.Equal(new LilInset(3f, 2f, 1f, 4f), OpeningParts.FrameInPlane(frame, isTurned: true));
  }
}
