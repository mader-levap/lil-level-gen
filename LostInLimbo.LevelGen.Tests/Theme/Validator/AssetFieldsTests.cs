using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Data.Theme.En.EnThmAssetKind;

namespace LostInLimbo.LevelGen.Tests.Theme.Validator;

/// <summary>Tests every field that not all kinds of asset use, on every kind.</summary>
public sealed class AssetFieldsTests
{
  /// <summary>Fields of an asset: how to set one, and the kinds that use it.</summary>
  private static readonly Dictionary<string, (Func<ThmAsset, ThmAsset> Set, EnThmAssetKind[] Kinds)> Fields = new()
  {
    ["Occupancy"] = (asset => asset with { Occupancy = EnOccupancy.Body }, [Entity]),
    ["MapCollisions"] = (asset => asset with { MapCollisions = [new(Vector3.Zero, Vector3.One)] }, [Entity]),
    ["InnerBox"] = (asset => asset with { InnerBox = new(Vector3.Zero, Vector3.One) }, [Entity]),
    ["Surfaces"] = (asset => asset with { Surfaces = [new ThmSurface { Max = Vector3.One }] }, [Entity]),
    ["Holds"] = (asset => asset with { Holds = [new ThmHold { Takes = "t.towel" }] }, [Entity]),
    ["RestFaces"] = (asset => asset with { RestFaces = EnRestFaces.Bottom }, [Entity]),
    ["Mount"] = (asset => asset with { Mount = EnThmMount.Floor }, [Entity]),
    ["Clearance"] = (asset => asset with { Clearance = [new ThmClearance { Box = new(Vector3.Zero, Vector3.One) }] }, [Entity]),
    ["MovingParts"] = (asset => asset with { MovingParts = [new ThmMovingPart { Asset = "shelf.drawer", Slide = Vector3.UnitY }] }, [Entity]),
    ["NeedsWalls"] = (asset => asset with { NeedsWalls = EnThmSides.YMinus }, [Entity]),
    ["VersionOf"] = (asset => asset with { VersionOf = "sofa" }, [Entity]),
    ["Fits"] = (asset => asset with { Fits = new ThmFits() }, [Panel, HalfPanel, Opening, Feature, Dressing]),
    ["Relief"] = (asset => asset with { Relief = 0.01f }, [HalfPanel]),
    ["Clear"] = (asset => asset with { Clear = new ThmClear(1f, 2f) }, [Opening]),
    ["Frame"] = (asset => asset with { Frame = new LilInset(0f, 0f, 0f, 0f) }, [Opening]),
    ["FrameProtrusion"] = (asset => asset with { FrameProtrusion = 0.01f }, [Opening]),
    ["Depth"] = (asset => asset with { Depth = 0.1f }, [Opening, OpeningPart]),
    ["Place"] = (asset => asset with { Place = EnOpeningPlace.Front }, [Opening]),
    ["Components"] = (asset => asset with { Components = [new ThmOpeningComponent { Asset = "door.back" }] }, [Opening]),
    ["Parts"] = (asset => asset with { Parts = new ThmOpeningParts() }, [Opening, Dressing]),
    ["Mirror"] = (asset => asset with { Mirror = "sign" }, [Opening, Dressing]),
    ["Threshold"] = (asset => asset with { Threshold = "threshold" }, [Opening]),
    ["OpeningClearance"] = (asset => asset with { OpeningClearance = new ThmOpeningClearance() }, [Opening]),
    ["Anchor"] = (asset => asset with { Anchor = Vector2.Zero }, [Dressing]),
    ["Fits.BoundaryTypes"] = (Fits(new ThmFits { BoundaryTypes = ["wall.inner"] }), [Panel, HalfPanel]),
    ["Fits.BoundaryKinds"] = (Fits(new ThmFits { BoundaryKinds = [EnBoundaryKind.Wall] }), [Panel, HalfPanel]),
    ["Fits.Openings"] = (Fits(TestCatalogs.Valid.Fitting(EnOpeningKind.Window)), [Opening]),
    ["Fits.FeatureKinds"] = (Fits(new ThmFits { FeatureKinds = [EnFeatureKind.Ladder] }), [Feature]),
    ["Fits.Shapes"] = (Fits(new ThmFits { Shapes = [EnFeatureShape.Spiral] }), [Feature]),
    ["Fits.Dresses"] = (Fits(new ThmFits { Dresses = [EnOpeningKind.Window] }), [Dressing]),
  };

  /// <summary>Names of the fields.</summary>
  public static TheoryData<string> Names => [.. Fields.Keys];

  [Theory]
  [MemberData(nameof(Names))]
  public void Check_ReportsFieldOnEveryKindThatDoesNotUseIt(string name)
  {
    var (set, kinds) = Fields[name];
    foreach (var kind in Enum.GetValues<EnThmAssetKind>().Where(kind => kind != None))
    {
      // Arrange: An asset of the kind with only this field set.
      var parts = new TestCatalogs.Valid();
      parts.Assets["new"] = set(new ThmAsset { Kind = kind });

      // Act: Take the fields refused, named after the path in each message.
      var refused = parts.Validate().Issues
        .Where(issue => issue.Code == EnIssueCode.CatalogAssetFieldNotAllowed && issue.Subjects.Contains(LilIssueSubject.Catalog("assets/new")))
        .Select(issue => issue.Message.Split(' ')[1]).ToList();

      // Assert: The field, unless the kind uses it. A part of the fits isn't repeated where the fits themselves are refused.
      var isFitsRefused = name.StartsWith("Fits.") && !Fields["Fits"].Kinds.Contains(kind);
      string[] expected = kinds.Contains(kind) ? [] : [isFitsRefused ? "Fits" : name];
      Assert.True(expected.SequenceEqual(refused), $"{name} on {kind}: expected [{string.Join(", ", expected)}], got [{string.Join(", ", refused)}].");
    }
  }

  /// <summary>Sets the fits.</summary>
  private static Func<ThmAsset, ThmAsset> Fits(ThmFits fits) => asset => asset with { Fits = fits };
}
