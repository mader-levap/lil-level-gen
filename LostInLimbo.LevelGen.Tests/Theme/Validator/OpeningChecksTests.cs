using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Tests.Helpers;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Theme.Validator;

/// <summary>Tests the checks of openings, components, joined parts, mirrored twins and dressings.</summary>
public sealed class OpeningChecksTests
{
  /// <summary>Names of the broken rules.</summary>
  public static TheoryData<string> Names => CatalogCaseRunner.NamesOf(CatalogCases.Openings);

  [Theory]
  [MemberData(nameof(Names))]
  public void Check_WithOneThingBroken_ReportsOnlyThat(string name) => CatalogCaseRunner.Run(CatalogCases.Openings, name);

  [Fact]
  public void Check_WithValuesAtTheirLimits_FindsNothing()
  {
    // Arrange: Values that are only just allowed.
    var parts = new TestCatalogs.Valid();
    parts.Asset("window", asset => asset with { FrameProtrusion = 0.499f, OpeningClearance = new ThmOpeningClearance() });
    parts.Asset("sign", asset => asset with { Anchor = Vector2.One, Mirror = "sign.mirrored", Box = new(Vector3.Zero, new Vector3(1f, 0.499f, 1f)) });
    // A dressing has none of an opening's sizes, so its twin needs only the same kinds.
    parts.Assets["sign.mirrored"] = parts.Assets["sign"] with { Anchor = Vector2.UnitY, Mirror = "sign" };
    // Exactly the size to walk through, with a leaf that opens as far as one can, its hinge in front of the wall.
    parts.Asset("door.leaf", asset => asset with { Box = new(Vector3.Zero, Vector3.One) });
    parts.Asset("door.secret", asset => asset with
    {
      Clear = new ThmClear(0.6f, 1.7f),
      Components =
      [
        .. asset.Components.Select(part => part.Moves ? part with { Hinge = new ThmHinge { Offset = new Vector3(-1f, 1f, 0f), OpenAngle = -180f } } : part),
      ],
    });

    // Act/Assert: Nothing to report.
    IssueAssert.Clean(parts.Validate());
  }

  [Theory]
  [InlineData(0.9f, true)]
  [InlineData(0.95f, false)]
  public void CheckMinimumSize_OfDoorway_TakesCrawlingSizeOnlyWhenOutlineFitsOneRow(float height, bool isCrawlspace)
  {
    // Arrange: A low doorway, 0.5 m wide, with a frame of 0.1 m above it: 1 m in all, or just over.
    var parts = new TestCatalogs.Valid();
    parts.Asset("door.secret", asset => asset with { Clear = new ThmClear(0.5f, height), Frame = new LilInset(0f, 0f, 0f, 0.1f) });

    // Act: Check it.
    var result = parts.Validate();

    // Assert: In one row it is crawled through and large enough; over it, it must be walked through.
    if (isCrawlspace) IssueAssert.Clean(result);
    else IssueAssert.OnlyCode(result, EnIssueCode.CatalogOpeningTooSmall, 1);
  }

  [Fact]
  public void CheckMinimumSize_OfJoinedPart_IsSkipped()
  {
    // Arrange: A part too narrow on its own; only the whole row must be large enough.
    var parts = new TestCatalogs.Valid();
    parts.Asset("window.middle", asset => asset with { Clear = new ThmClear(0.05f, 0.9f) });

    // Act/Assert: Nothing to report.
    IssueAssert.Clean(parts.Validate());
  }

  [Fact]
  public void CheckDepth_OfComponentUsedOnlyThroughTheWall_IsNotRequired()
  {
    // Arrange: The lining has no depth in the sound catalog; use it as a back face as well.
    var parts = new TestCatalogs.Valid();
    parts.Asset("door.secret", asset => asset with { Components = [new ThmOpeningComponent { Asset = "door.lining", Place = EnOpeningPlace.Back }] });

    // Act: Check it.
    var result = parts.Validate();

    // Assert: Now it needs one.
    IssueAssert.SingleIssue(result, EnIssueCode.CatalogAssetFieldMissing, LilIssueSubject.Catalog("assets/door.lining"));
  }

  [Theory]
  [InlineData("same", false)]
  [InlineData("tags in another order", false)]
  [InlineData("none", true)]
  [InlineData("weight", true)]
  [InlineData("tag", true)]
  [InlineData("scope", true)]
  [InlineData("one more", true)]
  public void CheckMirror_WhenTwinsWouldDrawDifferentParts_ReportsBoth(string change, bool isWrong)
  {
    // Arrange: A door and its twin whose leaves have an alternative; one thing about that of the twin is changed.
    var parts = new TestCatalogs.Valid();
    parts.Assets["door.glass"] = parts.Assets["door.leaf"] with { Tags = ["c.old", "c.cheap"] };
    parts.Assets["door.glass.mirrored"] = parts.Assets["door.leaf"] with
    {
      Tags = change switch { "tag" => ["c.old"], "tags in another order" => ["c.cheap", "c.old"], _ => ["c.old", "c.cheap"] },
    };
    parts.Assets["door.third"] = parts.Assets["door.leaf"];
    var glass = new ThmAlternative { Asset = "door.glass", Weight = 0.5f };
    var twin = glass with { Asset = "door.glass.mirrored", Weight = change == "weight" ? 1f : 0.5f };
    void Leaf(string door, IReadOnlyList<ThmAlternative> alternatives, EnAlternativeScope scope) => parts.Asset(door, asset => asset with
    {
      Components = [.. asset.Components.Select(part => part.Moves ? part with { Alternatives = alternatives, AlternativeScope = scope } : part)],
    });
    Leaf("door", [glass], EnAlternativeScope.Opening);
    Leaf("door.mirrored", change switch { "none" => [], "one more" => [twin, new ThmAlternative { Asset = "door.third" }], _ => [twin] },
      change == "scope" ? EnAlternativeScope.Unit : EnAlternativeScope.Opening);

    // Act: Check it.
    var result = parts.Validate();

    // Assert: Each of the two names the other.
    if (isWrong) IssueAssert.OnlyCode(result, EnIssueCode.CatalogMirrorDiffers, 2);
    else IssueAssert.Clean(result);
  }

  [Fact]
  public void Check_SoundAlternatives_FindsNothing()
  {
    // Arrange: A door whose back face, lining and leaf each have another one.
    var parts = new TestCatalogs.Valid();
    foreach (var key in new[] { "door.back", "door.lining", "door.leaf" }) parts.Assets[key + ".other"] = parts.Assets[key];
    parts.Asset("door.secret", asset => asset with
    {
      Components = [.. asset.Components.Select(part => part with { Alternatives = [new ThmAlternative { Asset = part.Asset + ".other", Weight = 0.5f }] })],
    });

    // Act/Assert: Nothing to report, although two back faces are named.
    IssueAssert.Clean(parts.Validate());
  }
}
