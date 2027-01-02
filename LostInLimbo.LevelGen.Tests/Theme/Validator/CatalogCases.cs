using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static LostInLimbo.LevelGen.Data.Status.EnIssueCode;
using Valid = LostInLimbo.LevelGen.Tests.Helpers.TestCatalogs.Valid;

namespace LostInLimbo.LevelGen.Tests.Theme.Validator;

/// <summary>
/// One change to a sound catalog and the only problem it causes.
/// </summary>
/// <param name="Name">What is wrong.</param>
/// <param name="Code">Expected code of every issue.</param>
/// <param name="Path">Expected path of every issue; null for an issue without a subject.</param>
/// <param name="Change">Breaks the catalog.</param>
/// <param name="Severity">Expected severity.</param>
internal sealed record CatalogCase(string Name, EnIssueCode Code, string? Path, Action<Valid> Change, EnIssueSeverity Severity = EnIssueSeverity.Error);

/// <summary>
/// The rules of a catalog, one broken at a time. The tests of each check class run their group; <see cref="CatalogValidatorTests"/>
/// makes sure that no code is without a case.
/// </summary>
internal static class CatalogCases
{
  /// <summary>Severity of cases that only warn.</summary>
  private const EnIssueSeverity Warning = EnIssueSeverity.Warning;

  /// <summary>Boundary types, materials and what all assets share.</summary>
  public static readonly CatalogCase[] Assets =
  [
    // Keys, tags, enums and version.
    new("catalog without an id", CatalogKeyInvalid, "assets", parts => parts.Id = ""),
    new("catalog id with a space", CatalogKeyInvalid, "assets", parts => parts.Id = "my catalog"),
    new("catalog id with an empty segment", CatalogKeyInvalid, "assets", parts => parts.Id = "home."),
    new("boundary type key with a space", CatalogKeyInvalid, "boundaryTypes/my wall", parts => parts.BoundaryTypes["my wall"] = parts.BoundaryTypes["wall.inner"]),
    new("material key with a space", CatalogKeyInvalid, "materials/a b", parts => parts.Materials["a b"] = new ThmMaterial()),
    new("empty asset key", CatalogKeyInvalid, "assets/", parts => parts.Assets[""] = parts.Assets["vase"]),
    new("asset key that means no threshold", CatalogKeyInvalid, "assets/none", parts => parts.Assets["none"] = parts.Assets["vase"]),
    new("that key in capitals", CatalogKeyInvalid, "assets/NONE", parts => parts.Assets["NONE"] = parts.Assets["vase"]),
    new("asset key with an empty segment", CatalogKeyInvalid, "assets/a..b", parts => parts.Assets["a..b"] = parts.Assets["vase"]),
    new("asset tag without a namespace", CatalogTagInvalid, "assets/vase", parts => parts.Asset("vase", asset => asset with { Tags = ["vase"] })),
    new("structural asset tag", CatalogTagInvalid, "assets/vase", parts => parts.Asset("vase", asset => asset with { Tags = ["s.unit"] })),
    new("budget of a tag without a namespace", CatalogTagInvalid, "assets", parts => parts.Meta = Budget("lamp", 300)),
    new("budget of a structural tag", CatalogTagInvalid, "assets", parts => parts.Meta = Budget("s.unit", 300)),
    new("budget 0 of a tag", CatalogMetaInvalid, "assets", parts => parts.Meta = Budget("t.lamp", 0)),
    new("texture resolution 0", CatalogMetaInvalid, "assets", parts => parts.Meta = new ThmCatalogMeta { TextureRes = 0 }),
    new("budget 0 of an asset", CatalogMetaInvalid, "assets/vase", parts => parts.Asset("vase", asset => asset with { Meta = new ThmAssetMeta { Triangles = 0 } })),
    new("texture size 0 of an asset", CatalogMetaInvalid, "assets/vase",
      parts => parts.Asset("vase", asset => asset with { Meta = new ThmAssetMeta { TextureSize = new ThmPixelSize(0, 0) } })),
    new("texture size without a width", CatalogMetaInvalid, "assets/vase",
      parts => parts.Asset("vase", asset => asset with { Meta = new ThmAssetMeta { TextureSize = new ThmPixelSize(0, 64) } })),
    new("texture size with a negative height", CatalogMetaInvalid, "assets/vase",
      parts => parts.Asset("vase", asset => asset with { Meta = new ThmAssetMeta { TextureSize = new ThmPixelSize(64, -1) } })),
    new("material tag", CatalogTagInvalid, "materials/wood", parts => parts.Materials["wood"] = new ThmMaterial { Tags = ["x.wood"] }),
    new("variant tag", CatalogTagInvalid, "assets/sofa", parts => parts.Asset("sofa", asset => asset with { Variants = [new ThmVariant { Tags = ["worn"] }] })),
    new("undefined kind", CatalogEnumUndefined, "assets/vase", parts => parts.Asset("vase", asset => asset with { Kind = (EnThmAssetKind)99 })),
    new("undefined occupancy bit", CatalogEnumUndefined, "assets/vase", parts => parts.Asset("vase", asset => asset with { Occupancy = EnOccupancy.Body | (EnOccupancy)64 })),
    new("occupancy of a reservation", CatalogAssetFieldNotAllowed, "assets/vase",
      parts => parts.Asset("vase", asset => asset with { Occupancy = EnOccupancy.Body | EnOccupancy.Exact })),
    new("undefined stretch axis", CatalogEnumUndefined, "assets/ladder", parts => parts.Asset("ladder", asset => asset with { Stretch = asset.Stretch | (EnThmAxes)64 })),
    new("undefined rest face", CatalogEnumUndefined, "assets/vase", parts => parts.Asset("vase", asset => asset with { RestFaces = (EnRestFaces)128 })),
    new("undefined feature kind", CatalogEnumUndefined, "assets/ladder", parts => parts.Asset("ladder",
      asset => asset with { Fits = new ThmFits { FeatureKinds = [EnFeatureKind.Ladder, (EnFeatureKind)99] } })),
    new("variant weight 0", CatalogWeightInvalid, "assets/sofa", parts => parts.Asset("sofa", asset => asset with { Variants = [new ThmVariant { Weight = 0f }] })),

    new("material with an unknown color set", CatalogReferenceMissing, "materials/wood", parts => Color(parts, "wood", "gone")),
    new("material whose color lacks the #", CatalogReferenceMissing, "materials/wood", parts => Color(parts, "wood", "A0B0C0")),
    new("material with an empty color", CatalogReferenceMissing, "materials/wood", parts => Color(parts, "wood", "")),
    new("color set key with a space", CatalogKeyInvalid, "colorSets/my set", parts =>
    {
      parts.ColorSets["my set"] = parts.ColorSets["towels"];
      parts.Materials["linen"] = new ThmMaterial();
      Color(parts, "linen", "my set");
    }),
    new("color set without colors", CatalogColorSetInvalid, "colorSets/towels", parts => parts.ColorSets["towels"] = []),
    new("color set with a name of a color", CatalogColorSetInvalid, "colorSets/towels", parts => Colors(parts, "blue")),
    new("color set with a short color", CatalogColorSetInvalid, "colorSets/towels", parts => Colors(parts, "#abc")),
    new("color set with a transparent color", CatalogColorSetInvalid, "colorSets/towels", parts => Colors(parts, "#A0B0C080")),
    new("color set with a color that is no number", CatalogColorSetInvalid, "colorSets/towels", parts => Colors(parts, "#A0B0CX")),
    new("color weight 0", CatalogWeightInvalid, "colorSets/towels", parts => Colors(parts, "#A0B0C0", 0f)),
    new("negative color weight", CatalogWeightInvalid, "colorSets/towels", parts => Colors(parts, "#A0B0C0", -1f)),
    new("color weight that is no number", CatalogWeightInvalid, "colorSets/towels", parts => Colors(parts, "#A0B0C0", float.NaN)),
    new("color set that nothing uses", CatalogColorSetUnused, "colorSets/new", parts => parts.ColorSets["new"] = parts.ColorSets["towels"], Warning),
    new("panel with a color set", CatalogColorSetInvalid, "assets/panel",
      parts => parts.Asset("panel", asset => asset with { MaterialSlots = [.. asset.MaterialSlots, new ThmMaterialSlot { Slot = "trim", Material = "terry" }] })),

    new("material with an unknown texture set", CatalogReferenceMissing, "materials/wood", parts => TextureSet(parts, "wood", "gone")),
    new("material with an empty texture set", CatalogReferenceMissing, "materials/wood", parts => TextureSet(parts, "wood", "")),
    new("texture set key with a space", CatalogKeyInvalid, "textureSets/my set", parts =>
    {
      parts.TextureSets["my set"] = parts.TextureSets["label"];
      parts.Materials["card"] = new ThmMaterial();
      TextureSet(parts, "card", "my set");
    }),
    new("texture set without pictures", CatalogTextureSetInvalid, "textureSets/label", parts => Label(parts, set => set with { Textures = [] })),
    new("texture set whose image has no width", CatalogTextureSetInvalid, "textureSets/label", parts => Label(parts, set => set with { Image = new ThmPixelSize(0, 32) })),
    new("texture set whose image has no height", CatalogTextureSetInvalid, "textureSets/label", parts => Label(parts, set => set with { Image = new ThmPixelSize(64, -32) })),
    new("texture set with pictures of width 0", CatalogTextureSetInvalid, "textureSets/label", parts => Label(parts, set => set with { Size = new Vector2(0f, 0.1f) })),
    new("texture set with pictures of endless height", CatalogTextureSetInvalid, "textureSets/label",
      parts => Label(parts, set => set with { Size = new Vector2(0.1f, float.PositiveInfinity) })),
    new("picture that starts left of the image", CatalogTextureSetInvalid, "textureSets/label", parts => Picture(parts, new ThmPixelRect(-1, 0, 32, 32))),
    new("picture that starts above the image", CatalogTextureSetInvalid, "textureSets/label", parts => Picture(parts, new ThmPixelRect(0, -1, 32, 32))),
    new("picture that reaches out at the right", CatalogTextureSetInvalid, "textureSets/label", parts => Picture(parts, new ThmPixelRect(33, 0, 32, 32))),
    new("picture that reaches out at the bottom", CatalogTextureSetInvalid, "textureSets/label", parts => Picture(parts, new ThmPixelRect(0, 1, 32, 32))),
    new("picture of a size no number can hold", CatalogTextureSetInvalid, "textureSets/label", parts => Picture(parts, new ThmPixelRect(1, 0, int.MaxValue, 32))),
    new("picture without a width", CatalogTextureSetInvalid, "textureSets/label", parts => Picture(parts, new ThmPixelRect(0, 0, 0, 32))),
    new("picture without a height", CatalogTextureSetInvalid, "textureSets/label", parts => Picture(parts, new ThmPixelRect(0, 0, 32, 0))),
    new("picture weight 0", CatalogWeightInvalid, "textureSets/label", parts => Picture(parts, new ThmPixelRect(0, 0, 32, 32), 0f)),
    new("picture weight that is no number", CatalogWeightInvalid, "textureSets/label", parts => Picture(parts, new ThmPixelRect(0, 0, 32, 32), float.NaN)),
    new("texture set that nothing uses", CatalogTextureSetUnused, "textureSets/new", parts => parts.TextureSets["new"] = parts.TextureSets["label"], Warning),
    new("panel with a texture set", CatalogTextureSetInvalid, "assets/panel",
      parts => parts.Asset("panel", asset => asset with { MaterialSlots = [.. asset.MaterialSlots, new ThmMaterialSlot { Slot = "trim", Material = "paper" }] })),

    new("material with an unknown wear set", CatalogReferenceMissing, "materials/wood", parts => WearOf(parts, "wood", "gone")),
    new("material with an empty wear set", CatalogReferenceMissing, "materials/wood", parts => WearOf(parts, "wood", "")),
    new("wear set key with a space", CatalogKeyInvalid, "wearSets/my wear", parts =>
    {
      parts.WearSets["my wear"] = parts.WearSets["threadbare"];
      WearOf(parts, "wood", "my wear");
    }),
    new("wear set without a texture size", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { TextureSize = 0 })),
    new("wear set that never repeats", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Repeat = float.PositiveInfinity })),
    new("wear set that repeats after nothing", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Repeat = 0f })),
    new("wear set without a loss", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Loss = null })),
    new("loss that starts below 0", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Loss = set.Loss! with { Start = -0.1f } })),
    new("loss that starts when all is over", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Loss = set.Loss! with { Start = 1f } })),
    new("loss of more than everything", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Loss = set.Loss! with { Share = 1.1f } })),
    new("loss that is endlessly deep", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Loss = set.Loss! with { Depth = float.NegativeInfinity } })),
    new("loss without a color", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Loss = set.Loss! with { Color = "" } })),
    new("loss with too much color of its own", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Loss = set.Loss! with { OwnColor = 1.5f } })),
    new("deposit that starts when all is over", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Deposit = set.Deposit! with { Start = 1f } })),
    new("deposit on less than nothing", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Deposit = set.Deposit! with { Share = -0.1f } })),
    new("deposit with edges without a width", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Deposit = set.Deposit! with { Softness = 0f } })),
    new("deposit with edges that are too soft", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Deposit = set.Deposit! with { Softness = 1.1f } })),
    new("deposit with an opacity that is no number", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Deposit = set.Deposit! with { Opacity = float.NaN } })),
    new("deposit with a color by name", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Deposit = set.Deposit! with { Color = "brown" } })),
    new("deposit that is too rough", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Deposit = set.Deposit! with { Roughness = 2f } })),
    new("age with a short color", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Age = set.Age! with { Color = "#FFF" } })),
    new("age that gets smoother", CatalogWearSetInvalid, "wearSets/threadbare", parts => Wear(parts, set => set with { Age = set.Age! with { Roughness = -0.1f } })),
    new("wear set that nothing uses", CatalogWearSetUnused, "wearSets/new", parts => parts.WearSets["new"] = parts.WearSets["threadbare"], Warning),

    new("undefined boundary kind", CatalogEnumUndefined, "boundaryTypes/new",
      parts => parts.BoundaryTypes["new"] = parts.BoundaryTypes["wall.inner"] with { Kind = (EnBoundaryKind)99 }),
    new("undefined boundary flag", CatalogEnumUndefined, "boundaryTypes/new",
      parts => parts.BoundaryTypes["new"] = parts.BoundaryTypes["wall.inner"] with { Flags = (EnBoundaryFlags)128 }),
    new("undefined variant scope", CatalogEnumUndefined, "assets/vase", parts => parts.Asset("vase", asset => asset with { VariantScope = (EnVariantScope)99 })),
    new("undefined mount", CatalogEnumUndefined, "assets/vase", parts => parts.Asset("vase", asset => asset with { Mount = (EnThmMount)99 })),
    new("undefined place", CatalogEnumUndefined, "assets/door.secret", parts => parts.Asset("door.secret", asset => asset with { Place = (EnOpeningPlace)99 })),
    new("undefined boundary kind a panel fits", CatalogEnumUndefined, "assets/panel", parts => parts.Asset("panel",
      asset => asset with { Fits = new ThmFits { BoundaryKinds = [EnBoundaryKind.Wall, EnBoundaryKind.Slab, (EnBoundaryKind)99] } })),
    new("undefined boundary kind an opening fits", CatalogEnumUndefined, "assets/window", parts => parts.Asset("window",
      asset => asset with { Fits = Valid.Fitting(EnOpeningKind.Window, EnBoundaryKind.Wall, (EnBoundaryKind)99) })),
    new("undefined stair shape", CatalogEnumUndefined, "assets/stairs", parts => parts.Asset("stairs",
      asset => asset with { Fits = asset.Fits! with { Shapes = [EnFeatureShape.Straight, (EnFeatureShape)99] } })),
    new("undefined opening kind to dress", CatalogEnumUndefined, "assets/sign", parts => parts.Asset("sign",
      asset => asset with { Fits = new ThmFits { Dresses = [EnOpeningKind.Doorway, (EnOpeningKind)99] } })),
    new("undefined source of a material", CatalogEnumUndefined, "assets/vase", parts => parts.Asset("vase",
      asset => asset with { MaterialSlots = [new ThmMaterialSlot { Slot = "body", From = (EnThmMaterialSource)99 }] })),
    new("undefined kind of light", CatalogEnumUndefined, "assets/lamp",
      parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Kind = (EnThmLightKind)99 } })),
    new("undefined occupancy bit of a clearance", CatalogEnumUndefined, "assets/sofa",
      parts => parts.Asset("sofa", asset => asset with { Clearance = [asset.Clearance[0] with { Occupancy = EnOccupancy.Body | (EnOccupancy)64 }] })),
    new("undefined kind of an asset that reads the piece", CatalogEnumUndefined, "assets/new", parts => parts.Assets["new"] = new ThmAsset
    {
      Kind = (EnThmAssetKind)99, MaterialSlots = [new ThmMaterialSlot { Slot = "body", From = EnThmMaterialSource.Piece }],
    }),

    // Boundary types.
    new("boundary type without a kind", CatalogBoundaryTypeInvalid, "boundaryTypes/new",
      parts => parts.BoundaryTypes["new"] = new ThmBoundaryType { Thickness = 0.1f }),
    new("boundary type without thickness", CatalogBoundaryTypeInvalid, "boundaryTypes/wall.inner",
      parts => parts.BoundaryTypes["wall.inner"] = parts.BoundaryTypes["wall.inner"] with { Thickness = 0f }),
    new("boundary type 1 m thick", CatalogBoundaryTypeInvalid, "boundaryTypes/wall.inner",
      parts => parts.BoundaryTypes["wall.inner"] = parts.BoundaryTypes["wall.inner"] with { Thickness = 1f }),

    // Fields by kind.
    new("asset without a kind", CatalogAssetKindMissing, "assets/new", parts => parts.Assets["new"] = new ThmAsset()),
    new("asset without a kind that reads the piece", CatalogAssetKindMissing, "assets/new", parts => parts.Assets["new"] = new ThmAsset
    {
      MaterialSlots = [new ThmMaterialSlot { Slot = "body", From = EnThmMaterialSource.Piece }],
    }),
    new("component without a kind", CatalogAssetKindMissing, "assets/door.leaf", parts => parts.Asset("door.leaf", asset => asset with { Kind = EnThmAssetKind.None })),
    new("entity without a box", CatalogAssetFieldMissing, "assets/vase", parts => parts.Asset("vase", asset => asset with { Box = null })),
    new("entity with a box but no occupancy", CatalogAssetFieldMissing, "assets/vase", parts => parts.Asset("vase", asset => asset with { Occupancy = EnOccupancy.None })),
    new("feature without a box", CatalogAssetFieldMissing, "assets/stairs", parts => parts.Asset("stairs", asset => asset with { Box = null })),
    new("clearance on a panel", CatalogAssetFieldNotAllowed, "assets/panel",
      parts => parts.Asset("panel", asset => asset with { Clearance = [new ThmClearance { Box = new(Vector3.Zero, Vector3.One) }] })),
    new("anchor on an entity", CatalogAssetFieldNotAllowed, "assets/vase", parts => parts.Asset("vase", asset => asset with { Anchor = Vector2.Zero })),
    new("depth on an entity", CatalogAssetFieldNotAllowed, "assets/vase", parts => parts.Asset("vase", asset => asset with { Depth = 1f })),
    new("fits on an entity", CatalogAssetFieldNotAllowed, "assets/vase", parts => parts.Asset("vase", asset => asset with { Fits = new ThmFits() })),
    new("fits on a filler", CatalogAssetFieldNotAllowed, "assets/filler", parts => parts.Asset("filler", asset => asset with { Fits = new ThmFits() })),
    new("openings a panel fits", CatalogAssetFieldNotAllowed, "assets/panel",
      parts => parts.Asset("panel", asset => asset with { Fits = asset.Fits! with { Openings = Valid.Fitting(EnOpeningKind.Window).Openings } })),
    new("relief on a two-sided panel", CatalogAssetFieldNotAllowed, "assets/panel", parts => parts.Asset("panel", asset => asset with { Relief = 0.01f })),
    new("frame protrusion on a dressing", CatalogAssetFieldNotAllowed, "assets/sign", parts => parts.Asset("sign", asset => asset with { FrameProtrusion = 0.1f })),
    new("components on a component", CatalogAssetFieldNotAllowed, "assets/door.back",
      parts => parts.Asset("door.back", asset => asset with { Components = [new ThmOpeningComponent { Asset = "door.leaf" }] })),
    new("mirrored twin of a component", CatalogAssetFieldNotAllowed, "assets/door.leaf", parts => parts.Asset("door.leaf", asset => asset with { Mirror = "door.back" })),
    new("stretching entity", CatalogAssetStretchInvalid, "assets/vase", parts => parts.Asset("vase", asset => asset with { Stretch = EnThmAxes.X })),
    new("panel that can't get thicker", CatalogAssetStretchInvalid, "assets/panel", parts => parts.Asset("panel", asset => asset with { Stretch = EnThmAxes.None })),
    new("half panel stretching in depth", CatalogAssetStretchInvalid, "assets/half", parts => parts.Asset("half", asset => asset with { Stretch = EnThmAxes.Y })),
    new("filler not stretching in height", CatalogAssetStretchInvalid, "assets/filler",
      parts => parts.Asset("filler", asset => asset with { Stretch = EnThmAxes.X | EnThmAxes.Y })),
    new("stretching opening", CatalogAssetStretchInvalid, "assets/window", parts => parts.Asset("window", asset => asset with { Stretch = EnThmAxes.X })),
    new("dressing stretching in depth", CatalogAssetStretchInvalid, "assets/curtain", parts => parts.Asset("curtain", asset => asset with { Stretch = EnThmAxes.Y })),
    new("component stretching in width", CatalogAssetStretchInvalid, "assets/door.leaf", parts => parts.Asset("door.leaf", asset => asset with { Stretch = EnThmAxes.X })),

    // Sizes and boxes.
    new("negative relief", CatalogAssetSizeInvalid, "assets/half", parts => parts.Asset("half", asset => asset with { Relief = -0.1f })),
    new("relief that isn't a number", CatalogAssetSizeInvalid, "assets/half", parts => parts.Asset("half", asset => asset with { Relief = float.NaN })),
    new("box in the wrong order", CatalogAssetBoxInvalid, "assets/vase",
      parts => parts.Asset("vase", asset => asset with { Box = new(asset.Box!.Max, asset.Box.Min) })),
    new("flat body", CatalogAssetBoxInvalid, "assets/vase",
      parts => parts.Asset("vase", asset => asset with { Box = asset.Box! with { Max = new Vector3(0.5f, 0.4f, 0f) } })),
    new("flat feature", CatalogAssetBoxInvalid, "assets/ladder",
      parts => parts.Asset("ladder", asset => asset with { Box = asset.Box! with { Max = new Vector3(0.5f, 0f, 3f) } })),
    new("inner box outside the box", CatalogAssetBoxInvalid, "assets/shelf",
      parts => parts.Asset("shelf", asset => asset with { InnerBox = asset.InnerBox! with { Max = new Vector3(2f, 0.4f, 1f) } })),
    new("inner box that starts outside the box", CatalogAssetBoxInvalid, "assets/shelf",
      parts => parts.Asset("shelf", asset => asset with { InnerBox = asset.InnerBox! with { Min = new Vector3(-2f, 0f, 0f) } })),
    new("map collision box in the wrong order", CatalogAssetBoxInvalid, "assets/shelf",
      parts => parts.Asset("shelf", asset => asset with { MapCollisions = [asset.MapCollisions[0] with { Max = new Vector3(0.3f, -0.1f, 1f) }] })),
    new("map collision box reaching too far", CatalogAssetBoxInvalid, "assets/shelf",
      parts => parts.Asset("shelf", asset => asset with { MapCollisions = [asset.MapCollisions[0] with { Min = new Vector3(-1.6f, 0f, 0f) }] })),
    new("second map collision box without height", CatalogAssetBoxInvalid, "assets/shelf", parts => parts.Asset("shelf",
      asset => asset with { MapCollisions = [asset.MapCollisions[0], asset.MapCollisions[0] with { Max = new Vector3(0.6f, 0.7f, 0f), Clear = true }] })),
    new("clearance box in the wrong order", CatalogAssetBoxInvalid, "assets/vase",
      parts => parts.Asset("vase", asset => asset with { Clearance = [new ThmClearance { Box = new(Vector3.One, Vector3.Zero) }] })),
    new("clearance that claims nothing", CatalogClearanceInvalid, "assets/sofa",
      parts => parts.Asset("sofa", asset => asset with { Clearance = [asset.Clearance[0] with { Occupancy = EnOccupancy.None }] })),
    new("clearance kept only in its box", CatalogClearanceInvalid, "assets/sofa",
      parts => parts.Asset("sofa", asset => asset with { Clearance = [asset.Clearance[0] with { Occupancy = EnOccupancy.Body | EnOccupancy.Exact }] })),
    new("clearance inside the asset", CatalogClearanceInvalid, "assets/sofa", parts => parts.Asset("sofa",
      asset => asset with { Clearance = [asset.Clearance[0] with { Box = asset.Clearance[0].Box with { Min = new Vector3(-0.8f, 0.7f, 0.1f) } }] })),

    // Stacking.
    new("surface outside the box", CatalogSurfaceInvalid, "assets/shelf", parts => parts.Asset("shelf",
      asset => asset with { Surfaces = [asset.Surfaces[0] with { Max = new Vector3(0.6f, 0.4f, 1f) }] })),
    new("surface with two faces", CatalogSurfaceInvalid, "assets/shelf", parts => parts.Asset("shelf",
      asset => asset with { Surfaces = [asset.Surfaces[0] with { Face = EnRestFaces.Bottom | EnRestFaces.Top }] })),
    new("surface without a body", CatalogSurfaceInvalid, "assets/shelf", parts => parts.Asset("shelf", asset => asset with { Occupancy = EnOccupancy.Surface })),
    new("surface that never faces up", CatalogSurfaceUnusable, "assets/book",
      parts => parts.Asset("book", asset => asset with { RestFaces = EnRestFaces.Bottom }), Warning),

    // Fits.
    new("panel for an unknown boundary type", CatalogReferenceMissing, "assets/pane",
      parts => parts.Asset("pane", asset => asset with { Fits = asset.Fits! with { BoundaryTypes = ["wall.glass", "wall.mesh"] } })),
    new("panel for no kind of boundary", CatalogAssetFitsInvalid, "assets/panel", parts => parts.Asset("panel",
      asset => asset with { Fits = new ThmFits { BoundaryKinds = [EnBoundaryKind.Wall, EnBoundaryKind.Slab, EnBoundaryKind.None] } })),

    // Material slots, variants and light.
    new("slot without a name", CatalogMaterialSlotInvalid, "assets/vase",
      parts => parts.Asset("vase", asset => asset with { MaterialSlots = [new ThmMaterialSlot { Material = "wood" }] })),
    new("slot listed twice", CatalogMaterialSlotInvalid, "assets/sofa", parts => parts.Asset("sofa",
      asset => asset with { MaterialSlots = [asset.MaterialSlots[0], asset.MaterialSlots[0]] })),
    new("fixed slot without a material", CatalogMaterialSlotInvalid, "assets/vase",
      parts => parts.Asset("vase", asset => asset with { MaterialSlots = [new ThmMaterialSlot { Slot = "body" }] })),
    new("fixed slot with an unknown material", CatalogReferenceMissing, "assets/vase",
      parts => parts.Asset("vase", asset => asset with { MaterialSlots = [new ThmMaterialSlot { Slot = "body", Material = "gold" }] })),
    new("entity reading the piece", CatalogMaterialSlotInvalid, "assets/vase",
      parts => parts.Asset("vase", asset => asset with { MaterialSlots = [new ThmMaterialSlot { Slot = "body", From = EnThmMaterialSource.Piece }] })),
    new("wall slot without a material", CatalogMaterialSlotInvalid, "assets/vase",
      parts => parts.Asset("vase", asset => asset with { MaterialSlots = [new ThmMaterialSlot { Slot = "body", From = EnThmMaterialSource.Wall }] })),
    new("wall slot with an unknown material", CatalogReferenceMissing, "assets/vase",
      parts => parts.Asset("vase", asset => asset with { MaterialSlots = [new ThmMaterialSlot { Slot = "body", From = EnThmMaterialSource.Wall, Material = "gold" }] })),
    new("half panel with a wall slot", CatalogMaterialSlotInvalid, "assets/half",
      parts => parts.Asset("half", asset => asset with { MaterialSlots = [asset.MaterialSlots[0] with { From = EnThmMaterialSource.Wall, Material = "wood" }] })),
    new("piece slot with a material", CatalogMaterialSlotInvalid, "assets/half",
      parts => parts.Asset("half", asset => asset with { MaterialSlots = [asset.MaterialSlots[0] with { Material = "wood" }] })),
    new("second side of a half panel", CatalogMaterialSlotInvalid, "assets/half",
      parts => parts.Asset("half", asset => asset with { MaterialSlots = [asset.MaterialSlots[0] with { Index = 1 }] })),
    new("third side of a seam", CatalogMaterialSlotInvalid, "assets/seam",
      parts => parts.Asset("seam", asset => asset with { MaterialSlots = [asset.MaterialSlots[0] with { Index = 2 }] })),
    new("negative piece index", CatalogMaterialSlotInvalid, "assets/filler",
      parts => parts.Asset("filler", asset => asset with { MaterialSlots = [asset.MaterialSlots[0] with { Index = -1 }] })),
    new("variant of an unknown slot", CatalogVariantInvalid, "assets/vase", parts => parts.Asset("vase",
      asset => asset with { Variants = [new ThmVariant { Materials = new Dictionary<string, string> { ["body"] = "wood" } }] })),
    new("variant of a piece slot", CatalogVariantInvalid, "assets/panel", parts => parts.Asset("panel",
      asset => asset with { Variants = [new ThmVariant { Materials = new Dictionary<string, string> { ["side0"] = "wood" } }] })),
    new("variant with an unknown material", CatalogReferenceMissing, "assets/sofa", parts => parts.Asset("sofa",
      asset => asset with { Variants = [new ThmVariant { Materials = new Dictionary<string, string> { ["body"] = "gold" } }] })),
    new("color name", CatalogLightInvalid, "assets/lamp", parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Color = "yellow!" } })),
    new("color with letters past F", CatalogLightInvalid, "assets/lamp", parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Color = "#GG0000" } })),
    new("color of three digits", CatalogLightInvalid, "assets/lamp", parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Color = "#FFF" } })),
    new("color without a hash", CatalogLightInvalid, "assets/lamp", parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Color = "0FFEE00" } })),
    new("endless light offset along X", CatalogLightInvalid, "assets/lamp",
      parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Offset = new Vector3(float.PositiveInfinity, 0f, 0f) } })),
    new("light offset that isn't a number along Z", CatalogLightInvalid, "assets/lamp",
      parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Offset = new Vector3(0f, 0f, float.NaN) } })),
    new("spot of 0 degrees", CatalogLightInvalid, "assets/lamp", parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Angle = 0f } })),
    new("negative range", CatalogLightInvalid, "assets/lamp", parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Range = -1f } })),
    new("spot without a direction", CatalogLightInvalid, "assets/lamp", parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Direction = null } })),
    new("spot without an angle", CatalogLightInvalid, "assets/lamp", parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Angle = null } })),
    new("spot of 360 degrees", CatalogLightInvalid, "assets/lamp", parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Angle = 360f } })),
    new("light profile of one number", CatalogLightInvalid, "assets/lamp",
      parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Profile = [1f] } })),
    new("light profile of too many numbers", CatalogLightInvalid, "assets/lamp",
      parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Profile = new float[65].Select(_ => 1f).ToArray() } })),
    new("light profile below 0", CatalogLightInvalid, "assets/lamp",
      parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Profile = [1f, -0.1f] } })),
    new("light profile with something that isn't a number", CatalogLightInvalid, "assets/lamp",
      parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Profile = [1f, float.NaN] } })),
    new("light profile without light", CatalogLightInvalid, "assets/lamp",
      parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Profile = [0f, 0f, 0f] } })),
    new("profile of a point light without a direction", CatalogLightInvalid, "assets/lamp",
      parts => parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Kind = EnThmLightKind.Point, Direction = null, Angle = null, Profile = [1f, 0f] } })),
  ];

  /// <summary>Openings, their components, parts and twins, and dressings.</summary>
  public static readonly CatalogCase[] Openings =
  [
    new("opening without a clear size", CatalogAssetFieldMissing, "assets/window", parts => parts.Asset("window", asset => asset with { Clear = null })),
    new("opening without a frame", CatalogAssetFieldMissing, "assets/window", parts => parts.Asset("window", asset => asset with { Frame = null })),
    new("opening without a depth", CatalogAssetFieldMissing, "assets/window", parts => parts.Asset("window", asset => asset with { Depth = null })),
    new("dressing without fits", CatalogAssetFieldMissing, "assets/sign", parts => parts.Asset("sign", asset => asset with { Fits = null })),
    new("component without a depth", CatalogAssetFieldMissing, "assets/door.leaf", parts => parts.Asset("door.leaf", asset => asset with { Depth = null })),
    new("clear width 0", CatalogAssetSizeInvalid, "assets/window", parts => parts.Asset("window", asset => asset with { Clear = new ThmClear(0f, 1f) })),
    new("moving part that stays", CatalogMovingPartInvalid, "assets/shelf", parts => MovingPart(parts, part => part with { Slide = Vector3.Zero })),
    new("moving part that slides nowhere", CatalogMovingPartInvalid, "assets/shelf", parts => MovingPart(parts, part => part with { Slide = new Vector3(0f, float.NaN, 0f) })),
    new("moving part at no place", CatalogMovingPartInvalid, "assets/shelf",
      parts => MovingPart(parts, part => part with { Position = new Vector3(float.PositiveInfinity, 0f, 0f) })),
    new("moving part that opens to no angle", CatalogMovingPartInvalid, "assets/shelf", parts => MovingPart(parts, part => part with { OpenAngle = float.NaN })),
    new("moving part that opens more than half a turn", CatalogMovingPartInvalid, "assets/shelf", parts => MovingPart(parts, part => part with { OpenAngle = 180.5f })),
    new("moving part about no axis", CatalogEnumUndefined, "assets/shelf", parts => MovingPart(parts, part => part with { Axis = (EnDimension)3 })),
    new("moving part outside of its entity", CatalogMovingPartInvalid, "assets/shelf",
      parts => MovingPart(parts, part => part with { Position = part.Position + new Vector3(0f, 0.01f, 0f) })),
    new("unknown moving part", CatalogReferenceMissing, "assets/shelf", parts => MovingPart(parts, part => part with { Asset = "shelf.gone" })),
    new("entity as a moving part", CatalogAssetKindWrong, "assets/shelf", parts => MovingPart(parts, part => part with { Asset = "vase" })),
    new("moving part without a box", CatalogAssetFieldMissing, "assets/shelf.drawer", parts => parts.Asset("shelf.drawer", asset => asset with { Box = null })),
    new("moving part that stretches", CatalogAssetStretchInvalid, "assets/shelf.drawer", parts => parts.Asset("shelf.drawer", asset => asset with { Stretch = EnThmAxes.X })),
    new("moving part with another number of looks", CatalogVariantCountDiffers, "assets/shelf",
      parts => parts.Asset("shelf.drawer", asset => asset with { Variants = [new ThmVariant()] }), Warning),
    new("hold outside of its entity", CatalogHoldInvalid, "assets/shelf", parts => Hold(parts, hold => hold with { Position = new Vector3(0.6f, 0.2f, 0.9f) })),
    new("hold at no place", CatalogHoldInvalid, "assets/shelf", parts => Hold(parts, hold => hold with { Position = new Vector3(0f, float.NaN, 0f) })),
    new("hold that takes nothing", CatalogHoldInvalid, "assets/shelf", parts => Hold(parts, hold => hold with { Takes = "" })),
    new("hold that takes an area's tag", CatalogHoldInvalid, "assets/shelf", parts => Hold(parts, hold => hold with { Takes = "s.leaf" })),
    new("hold for what doesn't exist", CatalogHoldUnused, "assets/shelf", parts => Hold(parts, hold => hold with { Takes = "t.gone" }), Warning),
    new("held thing without a body", CatalogHoldInvalid, "assets/towel", parts => parts.Asset("towel", asset => asset with { Occupancy = EnOccupancy.Surface })),
    new("version for no wall", CatalogWallVersionInvalid, "assets/sofa.old.back", parts => Version(parts, asset => asset with { NeedsWalls = EnThmSides.None })),
    new("version of nothing", CatalogWallVersionInvalid, "assets/sofa.old.back", parts => Version(parts, asset => asset with { VersionOf = null })),
    new("version for an unknown side", CatalogEnumUndefined, "assets/sofa.old.back", parts => Version(parts, asset => asset with { NeedsWalls = (EnThmSides)16 })),
    new("version of an unknown asset", CatalogReferenceMissing, "assets/sofa.old.back", parts => Version(parts, asset => asset with { VersionOf = "sofa.gone" })),
    new("version of a panel", CatalogAssetKindWrong, "assets/sofa.old.back", parts => Version(parts, asset => asset with { VersionOf = "panel" })),
    new("version of a version", CatalogWallVersionInvalid, "assets/sofa.old.back", parts => Version(parts, asset => asset with { VersionOf = "sofa.old.corner" })),
    new("two versions for the same walls", CatalogWallVersionInvalid, "assets/sofa.old.corner",
      parts => Version(parts, asset => asset with { NeedsWalls = EnThmSides.XMinus | EnThmSides.YMinus })),
    new("version with another tag", CatalogWallVersionInvalid, "assets/sofa.old.back", parts => Version(parts, asset => asset with { Tags = ["t.seat"] })),
    new("version with another box", CatalogWallVersionInvalid, "assets/sofa.old.back",
      parts => Version(parts, asset => asset with { Box = asset.Box! with { Max = new Vector3(0.5f, 0.4f, 1.1f) } })),
    new("version with another inner box", CatalogWallVersionInvalid, "assets/sofa.old.back",
      parts => Version(parts, asset => asset with { InnerBox = asset.Box! with { Max = new Vector3(0.4f, 0.4f, 1f) } })),
    new("version that collides outside its base", CatalogWallVersionInvalid, "assets/sofa.old.back",
      parts => Version(parts, asset => asset with { MapCollisions = [new(asset.Box!.Min, asset.Box.Max + new Vector3(0f, 0f, 0.1f))] })),
    new("version that is solid where its base is only clear", CatalogWallVersionInvalid, "assets/sofa.old.back", parts =>
    {
      // Arrange: The base and its versions keep their box clear, all but one.
      foreach (var key in new[] { "sofa.old", "sofa.old.corner" })
        parts.Asset(key, asset => asset with { MapCollisions = [new(asset.Box!.Min, asset.Box.Max, Clear: true)] });
    }),
    new("version with another occupancy", CatalogWallVersionInvalid, "assets/sofa.old.back",
      parts => Version(parts, asset => asset with { Occupancy = EnOccupancy.Body | EnOccupancy.Surface })),
    new("version that rests on other faces", CatalogWallVersionInvalid, "assets/sofa.old.back",
      parts => Version(parts, asset => asset with { RestFaces = EnRestFaces.Bottom })),
    new("version with another mount", CatalogWallVersionInvalid, "assets/sofa.old.back", parts => Version(parts, asset => asset with { Mount = EnThmMount.Floor })),
    new("version that keeps something clear", CatalogWallVersionInvalid, "assets/sofa.old.back",
      parts => Version(parts, asset => asset with { Clearance = [new ThmClearance { Box = new(new Vector3(-0.5f, 0.4f, 0f), new Vector3(0.5f, 1f, 1f)) }] })),
    new("negative frame", CatalogAssetSizeInvalid, "assets/window", parts => parts.Asset("window", asset => asset with { Frame = new LilInset(0f, 0f, -0.1f, 0f) })),
    new("negative frame at U min", CatalogAssetSizeInvalid, "assets/window",
      parts => parts.Asset("window", asset => asset with { Frame = new LilInset(-0.1f, 0.05f, 0.05f, 0.05f) })),
    new("negative frame at the bottom", CatalogAssetSizeInvalid, "assets/window",
      parts => parts.Asset("window", asset => asset with { Frame = new LilInset(0.05f, -0.1f, 0.05f, 0.05f) })),
    new("frame standing out half a meter", CatalogAssetSizeInvalid, "assets/window", parts => parts.Asset("window", asset => asset with { FrameProtrusion = 0.5f })),
    new("dressing half a meter deep", CatalogAssetSizeInvalid, "assets/sign",
      parts => parts.Asset("sign", asset => asset with { Box = new(Vector3.Zero, new Vector3(1f, 0.5f, 1f)) })),
    new("negative opening clearance", CatalogAssetSizeInvalid, "assets/window",
      parts => parts.Asset("window", asset => asset with { OpeningClearance = new ThmOpeningClearance { Back = -1f } })),
    new("depth 0", CatalogAssetSizeInvalid, "assets/window", parts => parts.Asset("window", asset => asset with { Depth = 0f })),
    new("component of depth 0", CatalogAssetSizeInvalid, "assets/door.back", parts => parts.Asset("door.back", asset => asset with { Depth = 0f })),
    new("opening without a boundary kind", CatalogAssetFitsInvalid, "assets/door.secret", parts => parts.Asset("door.secret", asset => asset with
    {
      Fits = new ThmFits { Openings = Valid.With(asset.Fits!.Openings, EnOpeningKind.Arch, []) },
    })),
    new("opening of no kind", CatalogAssetFitsInvalid, "assets/new", parts => parts.Assets["new"] = parts.Assets["door.secret"] with { Fits = new ThmFits() }),
    new("dressing for nothing", CatalogAssetFitsInvalid, "assets/sign", parts => parts.Asset("sign", asset => asset with { Fits = new ThmFits() })),
    new("anchor past the clear area", CatalogAnchorInvalid, "assets/sign", parts => parts.Asset("sign", asset => asset with { Anchor = new Vector2(0.5f, 1.1f) })),
    new("component anchor past the clear area", CatalogAnchorInvalid, "assets/door.secret",
      parts => Component(parts, 2, component => component with { Anchor = new Vector2(-0.1f, 0f) })),
    new("opening standing through the wall", CatalogComponentInvalid, "assets/door.secret",
      parts => parts.Asset("door.secret", asset => asset with { Place = EnOpeningPlace.Through })),
    new("back face closing an edge", CatalogComponentInvalid, "assets/door.secret",
      parts => Component(parts, 0, component => component with { Closes = EnOpeningEdges.MinU })),
    new("lining of fixed depth", CatalogComponentInvalid, "assets/door.secret", parts => Component(parts, 1, component => component with { Asset = "door.back" })),
    new("two back faces", CatalogComponentInvalid, "assets/door.secret", parts => parts.Asset("door.secret", asset => asset with
    {
      Components = [.. asset.Components, new ThmOpeningComponent { Asset = "door.back", Place = EnOpeningPlace.Back }],
    })),
    new("face where the own model stands", CatalogComponentInvalid, "assets/door.secret",
      parts => Component(parts, 0, component => component with { Place = EnOpeningPlace.Front })),
    new("hinge of a part that doesn't move", CatalogComponentInvalid, "assets/door.secret",
      parts => Component(parts, 2, component => component with { Moves = false, Hinge = Hinge() })),
    new("hinge without an anchor", CatalogComponentInvalid, "assets/door.secret",
      parts => Component(parts, 2, component => component with { Place = EnOpeningPlace.Middle, Anchor = null, Hinge = Hinge() })),
    new("hinge of a part through the wall", CatalogComponentInvalid, "assets/door.secret",
      parts => Component(parts, 1, component => component with { Moves = true, Hinge = Hinge() })),
    new("hinge at no place", CatalogComponentInvalid, "assets/door.secret",
      parts => Component(parts, 2, component => component with { Hinge = Hinge() with { Offset = new Vector3(0f, float.NaN, 0f) } })),
    new("hinge that doesn't open", CatalogComponentInvalid, "assets/door.secret",
      parts => Component(parts, 2, component => component with { Hinge = Hinge() with { OpenAngle = 0f } })),
    new("hinge that opens to no angle", CatalogComponentInvalid, "assets/door.secret",
      parts => Component(parts, 2, component => component with { Hinge = Hinge() with { OpenAngle = float.NaN } })),
    new("hinge that opens more than half a turn", CatalogComponentInvalid, "assets/door.secret",
      parts => Component(parts, 2, component => component with { Hinge = Hinge() with { OpenAngle = -180.5f } })),
    new("hinge about no axis", CatalogEnumUndefined, "assets/door.secret",
      parts => Component(parts, 2, component => component with { Hinge = Hinge() with { Axis = (EnDimension)3 } })),
    new("hinge away from the anchor of a part without a box", CatalogComponentInvalid, "assets/door.secret",
      parts => Component(parts, 2, component => component with { Hinge = Hinge() with { Offset = Vector3.UnitY } })),
    new("alternative of weight 0", CatalogWeightInvalid, "assets/door.secret", parts => Alternative(parts, 0, "door.glass", weight: 0f)),
    new("alternatives shared by nobody", CatalogEnumUndefined, "assets/door.secret",
      parts => Alternative(parts, 2, "door.glass", component => component with { AlternativeScope = (EnAlternativeScope)9 })),
    new("own asset as an alternative", CatalogComponentInvalid, "assets/door.secret", parts => Alternative(parts, 2, "door.leaf")),
    new("same alternative twice", CatalogComponentInvalid, "assets/door.secret", parts => Alternative(parts, 2, "door.glass",
      component => component with { Alternatives = [.. component.Alternatives, .. component.Alternatives] })),
    new("unknown alternative", CatalogReferenceMissing, "assets/door.secret", parts => Alternative(parts, 2, "door.gone")),
    new("door as an alternative", CatalogAssetKindWrong, "assets/door.secret", parts => Alternative(parts, 2, "door")),
    new("alternative without a depth", CatalogAssetFieldMissing, "assets/door.glass", parts =>
    {
      Alternative(parts, 2, "door.glass");
      parts.Asset("door.glass", asset => asset with { Depth = null });
    }),
    new("alternative lining of fixed depth", CatalogComponentInvalid, "assets/door.secret", parts => Alternative(parts, 1, "door.glass")),
    new("alternative without a box, whose hinge is away from the anchor", CatalogComponentInvalid, "assets/door.secret", parts =>
    {
      parts.Asset("door.leaf", asset => asset with { Box = new(Vector3.Zero, Vector3.One) });
      Alternative(parts, 2, "door.glass", component => component with { Hinge = Hinge() with { Offset = Vector3.UnitY } });
      parts.Asset("door.glass", asset => asset with { Box = null });
    }),
    new("alternative with another number of looks", CatalogVariantCountDiffers, "assets/door.secret", parts =>
    {
      Alternative(parts, 2, "door.glass");
      parts.Asset("door.glass", asset => asset with { Variants = [new ThmVariant(), new ThmVariant()] });
    }, Warning),
    new("unknown component", CatalogReferenceMissing, "assets/door.secret", parts => Component(parts, 0, component => component with { Asset = "door.gone" })),
    new("door as a component", CatalogAssetKindWrong, "assets/door.secret", parts => Component(parts, 0, component => component with { Asset = "door" })),
    new("dressing as a part of a window", CatalogAssetKindWrong, "assets/window",
      parts => parts.Asset("window", asset => asset with { Parts = asset.Parts! with { Left = "curtain" } })),
    new("window as the twin of a dressing", CatalogAssetKindWrong, "assets/sign", parts => parts.Asset("sign", asset => asset with { Mirror = "window" })),
    new("unknown threshold", CatalogReferenceMissing, "assets/door.secret", parts => parts.Asset("door.secret", asset => asset with { Threshold = "threshold.gone" })),
    new("leaf as a threshold", CatalogAssetKindWrong, "assets/door.secret", parts => parts.Asset("door.secret", asset => asset with { Threshold = "door.leaf" })),
    new("door with a threshold of fixed height", CatalogComponentInvalid, "assets/door.secret", parts =>
    {
      parts.Assets["strip"] = parts.Assets["threshold"] with { Stretch = EnThmAxes.X | EnThmAxes.Y };
      parts.Asset("door.secret", asset => asset with { Threshold = "strip" });
    }),
    new("window with a threshold", CatalogThresholdUnused, "assets/window", parts => parts.Asset("window", asset => asset with { Threshold = "threshold" }), Warning),
    new("part of another opening kind", CatalogPartKindsDiffer, "assets/window", parts => parts.Asset("window.middle",
      asset => asset with { Fits = Valid.Fitting(EnOpeningKind.Vent) })),
    new("part of another dressing", CatalogPartKindsDiffer, "assets/curtain", parts => parts.Asset("curtain",
      asset => asset with { Parts = new ThmOpeningParts { Left = "curtain", Middle = "curtain", Right = "sign" } })),
    new("parts of different depth", CatalogPartsUneven, "assets/window", parts => parts.Asset("window.middle", asset => asset with { Depth = 0.1f }), Warning),
    new("parts in different places", CatalogPartsUneven, "assets/window",
      parts => parts.Asset("window.middle", asset => asset with { Place = EnOpeningPlace.Front }), Warning),
    new("twin with another frame", CatalogMirrorDiffers, "assets/door", parts =>
    {
      parts.Asset("door.mirrored", asset => asset with { Mirror = null });
      // The same frame, not swapped: the hinge side would be on the wrong end.
      parts.Asset("door.mirrored", asset => asset with { Frame = parts.Assets["door"].Frame });
    }),
    new("twin with another clear size", CatalogMirrorDiffers, "assets/door",
      parts => parts.Asset("door.mirrored", asset => asset with { Mirror = null, Clear = new ThmClear(0.9f, 2f) })),
    new("twin with another twin", CatalogMirrorDiffers, "assets/door", parts =>
    {
      // The third door has the first one's frame, so only the names are wrong.
      parts.Assets["door.third"] = parts.Assets["door"] with { Mirror = null };
      parts.Asset("door.mirrored", asset => asset with { Mirror = "door.third" });
    }),
    new("twin for other boundaries", CatalogMirrorDiffers, "assets/door", parts => parts.Asset("door.mirrored",
      asset => asset with { Mirror = null, Fits = Valid.Fitting(EnOpeningKind.Doorway, EnBoundaryKind.Wall, EnBoundaryKind.Railing) })),
    Twin("twin of another opening kind", twin => twin with { Fits = Valid.Fitting(EnOpeningKind.Arch) }),
    Twin("twin with one side of the frame swapped", twin => twin with { Frame = new LilInset(0.12f, 0f, 0.11f, 0.1f) }),
    Twin("twin standing out further", twin => twin with { FrameProtrusion = 0.03f }),
    Twin("twin of another depth", twin => twin with { Depth = 0.03f }),
    Twin("twin in another place", twin => twin with { Place = EnOpeningPlace.Middle }),
    new("component with fewer looks", CatalogVariantCountDiffers, "assets/door.secret",
      parts => parts.Asset("door.secret", asset => asset with { Variants = [asset.Variants[0], asset.Variants[0]] }), Warning),
    new("doorway too low to walk", CatalogOpeningTooSmall, "assets/door.secret",
      parts => parts.Asset("door.secret", asset => asset with { Clear = new ThmClear(0.8f, 1.6f) }), Warning),
    new("doorway too narrow to walk", CatalogOpeningTooSmall, "assets/door.secret",
      parts => parts.Asset("door.secret", asset => asset with { Clear = new ThmClear(0.55f, 2f) }), Warning),
    new("doorway a row high, too low to crawl", CatalogOpeningTooSmall, "assets/door.secret",
      parts => parts.Asset("door.secret", asset => asset with { Clear = new ThmClear(0.8f, 0.4f) }), Warning),
    new("window without glass", CatalogOpeningTooSmall, "assets/window", parts => parts.Asset("window", asset => asset with { Clear = new ThmClear(0.05f, 0.9f) }), Warning),
  ];

  /// <summary>Themes without their default looks.</summary>
  public static readonly CatalogCase[] Themes =
  [
    new("other version", CatalogVersionUnsupported, "home", parts => parts.Home = parts.Home with { CatalogVersion = 2 }),
    new("theme key with a hyphen", CatalogKeyInvalid, "my-attic", parts => parts.Themes.Add(parts.Home with { Key = "my-attic" })),
    new("theme without a key", CatalogKeyInvalid, "(no key)", parts => parts.Themes.Add(parts.Home with { Key = "" })),
    new("theme with the key of the shared data", CatalogKeyInvalid, "assets", parts => parts.Themes.Add(parts.Home with { Key = "assets" })),
    new("theme with that key in capitals", CatalogKeyInvalid, "Assets", parts => parts.Themes.Add(parts.Home with { Key = "Assets" })),
    new("two themes with one key", CatalogThemeKeyDuplicate, "home", parts => parts.Themes.Add(parts.Home)),
    new("two last themes with one key", CatalogThemeKeyDuplicate, "yard", parts => parts.Themes.Add(parts.Themes[1])),
    new("two themes whose keys differ in case", CatalogThemeKeyDuplicate, "home", parts => parts.Themes.Add(parts.Home with { Key = "Home" })),
    new("subtheme key", CatalogKeyInvalid, "home/subthemes/my flat",
      parts => parts.Home = parts.Home with { Subthemes = Valid.With(parts.Home.Subthemes, "my flat", new ThmSubtheme()) }),
    new("zone key", CatalogKeyInvalid, "home/zones/my hall", parts => parts.Home = parts.Home with { Zones = Valid.With(parts.Home.Zones, "my hall", new ThmZone()) }),
    new("knob key", CatalogKeyInvalid, "home/knobs/my era", parts => parts.Home = parts.Home with { Knobs = Valid.With(parts.Home.Knobs, "my era", parts.Home.Knobs["era"]) }),
    new("theme without a builder", CatalogBuilderMissing, "home", parts => parts.Home = parts.Home with { Builder = "" }),
    new("subtheme with an empty builder", CatalogBuilderMissing, "home/subthemes/flat", parts => parts.Flat(subtheme => subtheme with { Builder = "" })),
    new("no theme to draw", CatalogNoThemeDrawable, null, parts => parts.Home = parts.Home with { Weight = 0f }, Warning),
    new("negative theme weight", CatalogWeightInvalid, "yard", parts => parts.Themes[1] = parts.Themes[1] with { Weight = -1f }),
    new("subtheme weight 0", CatalogWeightInvalid, "home/subthemes/flat", parts => parts.Flat(subtheme => subtheme with { Weight = 0f })),
    new("infinite knob weight", CatalogWeightInvalid, "home/knobs/era/old", parts => parts.Old(value => value with { Weight = float.PositiveInfinity })),
    new("preference 0", CatalogWeightInvalid, "home/zones/bath",
      parts => parts.Bath(zone => zone with { Context = new ThmContext { Prefer = new Dictionary<string, float> { ["c.old"] = 0f } } })),
    new("preferred tag without a namespace", CatalogTagInvalid, "home",
      parts => parts.Home = parts.Home with { Context = new ThmContext { Prefer = new Dictionary<string, float> { ["old"] = 2f } } }),
    new("structural tag excluded by a knob", CatalogTagInvalid, "home/knobs/era/old", parts => parts.Old(value => value with { Exclude = ["c.modern", "s.unit"] })),
    new("preference 0 of a subtheme", CatalogWeightInvalid, "home/subthemes/flat",
      parts => parts.Flat(subtheme => subtheme with { Context = new ThmContext { Prefer = new Dictionary<string, float> { ["c.old"] = 0f } } })),
    new("preference 0 of a knob value", CatalogWeightInvalid, "home/knobs/era/old",
      parts => parts.Old(value => value with { Context = new ThmContext { Prefer = new Dictionary<string, float> { ["c.old"] = 0f } } })),
    new("knob value key", CatalogKeyInvalid, "home/knobs/era/very old", parts => parts.Home = parts.Home with
    {
      Knobs = Valid.With(parts.Home.Knobs, "era", parts.Home.Knobs["era"] with { Values = Valid.With(parts.Home.Knobs["era"].Values, "very old", new ThmKnobValue()) }),
    }),
    new("undefined enclosure of a theme", CatalogEnumUndefined, "home", parts => parts.Home = parts.Home with { Enclosure = (EnEnclosure)9 }),
    new("undefined enclosure of a subtheme", CatalogEnumUndefined, "home/subthemes/flat", parts => parts.Flat(subtheme => subtheme with { Enclosure = (EnEnclosure)9 })),
    new("undefined kind of a point of interest", CatalogEnumUndefined, "home/zones/bath",
      parts => parts.Bath(zone => zone with { Graph = new ThmZoneGraph { PoiKinds = [(EnPoiType)99] } })),
    new("undefined enclosure", CatalogEnumUndefined, "home/zones/balcony", parts => parts.Home = parts.Home with
    {
      Zones = Valid.With(parts.Home.Zones, "balcony", new ThmZone { Enclosure = (EnEnclosure)9 }),
    }),
    new("subtheme with an unknown zone", CatalogReferenceMissing, "home/subthemes/flat", parts => parts.Flat(subtheme => subtheme with { Zones = ["bath", "hall"] })),
    new("knob with an unknown default", CatalogReferenceMissing, "home/knobs/era",
      parts => parts.Home = parts.Home with { Knobs = Valid.With(parts.Home.Knobs, "era", parts.Home.Knobs["era"] with { Default = "new" }) }),
    new("no nodes", CatalogGraphHintInvalid, "home/subthemes/flat", parts => parts.Flat(subtheme => subtheme with { Graph = new ThmSubthemeGraph { NodesMin = 0 } })),
    new("node range in the wrong order", CatalogGraphHintInvalid, "home/subthemes/flat",
      parts => parts.Flat(subtheme => subtheme with { Graph = new ThmSubthemeGraph { NodesMin = 3, NodesMax = 2 } })),
    Include("include of nothing", CatalogIncludeInvalid, new ThmInclude()),
    Include("exclusion without tags", CatalogIncludeInvalid, new ThmInclude { Keys = ["vase"], Exclude = ["c.old"] }),
    Include("tags that match nothing", CatalogIncludeEmpty, new ThmInclude { Tags = ["t.seat", "t.lamp"] }, Warning),
    Include("exclusion that leaves nothing", CatalogIncludeEmpty, new ThmInclude { Tags = ["t.rubble"], Exclude = ["t.rubble"] }, Warning),
    Include("tags that match nothing beside a key", CatalogIncludeEmpty, new ThmInclude { Keys = ["vase"], Tags = ["t.none"] }, Warning),
    Include("unknown asset", CatalogReferenceMissing, new ThmInclude { Keys = ["bed"] }),
    Include("unknown subtheme", CatalogReferenceMissing, new ThmInclude { Keys = ["vase"], Subthemes = ["hut"] }),
    Include("unknown zone", CatalogReferenceMissing, new ThmInclude { Keys = ["vase"], Zones = ["hall"] }),
    Include("include weight 0", CatalogWeightInvalid, new ThmInclude { Keys = ["vase"], Weight = 0f }),
    Include("include tag", CatalogTagInvalid, new ThmInclude { Tags = ["vase"] }),
    Include("include tag beside a sound one that matches nothing", CatalogTagInvalid, new ThmInclude { Tags = ["t.none", "vase"] }),
    Include("excluded tag of an include", CatalogTagInvalid, new ThmInclude { Tags = ["t.seat"], Exclude = ["old"] }),
    Include("degeneration range in the wrong order", CatalogDegenerationRangeInvalid, new ThmInclude { Keys = ["vase"], MinDegeneration = 20f, MaxDegeneration = 10f }),
    Include("negative degeneration", CatalogDegenerationRangeInvalid, new ThmInclude { Keys = ["vase"], MinDegeneration = -1f }),
    Include("knob value that excludes all of it", CatalogKnobEmptiesInclude, new ThmInclude { Keys = ["sofa"] }, Warning),
    new("unknown material in an include", CatalogReferenceMissing, "home/materials/1",
      parts => parts.Home = parts.Home with { Materials = [.. parts.Home.Materials, new ThmInclude { Keys = ["gold"] }] }),
  ];

  /// <summary>Degeneration data.</summary>
  public static readonly CatalogCase[] Degeneration =
  [
    new("other version", CatalogVersionUnsupported, "degeneration", parts => parts.Degeneration = parts.Degeneration with { CatalogVersion = 0 }),
    new("start at the end", CatalogDegenerationCurveInvalid, "degeneration", parts => parts.Degeneration = parts.Degeneration with { StartDegeneration = 200f }),
    new("negative start", CatalogDegenerationCurveInvalid, "degeneration", parts => parts.Degeneration = parts.Degeneration with { StartDegeneration = -1f }),
    new("endless curve", CatalogDegenerationCurveInvalid, "degeneration",
      parts => parts.Degeneration = parts.Degeneration with { FullDegeneration = float.PositiveInfinity }),
    new("corruption starts at its end", CatalogDegenerationCurveInvalid, "degeneration",
      parts => parts.Degeneration = parts.Degeneration with { StartCorruption = 200f }),
    new("negative start of corruption", CatalogDegenerationCurveInvalid, "degeneration",
      parts => parts.Degeneration = parts.Degeneration with { StartCorruption = -1f }),
    new("endless corruption", CatalogDegenerationCurveInvalid, "degeneration",
      parts => parts.Degeneration = parts.Degeneration with { FullCorruption = float.PositiveInfinity }),
    new("mismatch above 1", CatalogComponentMismatchInvalid, "degeneration", parts => parts.Degeneration = parts.Degeneration with { ComponentMismatch = 1.5f }),
    new("negative decay factor", CatalogWeightInvalid, "degeneration", parts => parts.Degeneration = parts.Degeneration with
    {
      Context = new ThmContext { Prefer = new Dictionary<string, float> { ["w.worn"] = -1f } },
    }),
    new("include for normal levels", CatalogDegenerationIncludeTooLow, "degeneration/assets/0", parts => parts.Degeneration = parts.Degeneration with
    {
      Assets = [parts.Degeneration.Assets[0] with { MinDegeneration = 0f }],
    }),
    new("include for an unknown theme", CatalogReferenceMissing, "degeneration/assets/0", parts => parts.Degeneration = parts.Degeneration with
    {
      Assets = [parts.Degeneration.Assets[0] with { Themes = ["home", "attic"] }],
    }),
    new("unknown asset in an include", CatalogReferenceMissing, "degeneration/assets/0", parts => parts.Degeneration = parts.Degeneration with
    {
      Assets = [new ThmDegenerationInclude { Keys = ["bed"], MinDegeneration = 100f }],
    }),
    new("include range in the wrong order", CatalogDegenerationRangeInvalid, "degeneration/materials/0", parts => parts.Degeneration = parts.Degeneration with
    {
      Materials = [new ThmDegenerationInclude { Keys = ["wood"], MinDegeneration = 20f, MaxDegeneration = 10f }],
    }),
  ];

  /// <summary>Default looks of the themes.</summary>
  public static readonly CatalogCase[] Defaults =
  [
    // Single entries.
    new("unknown finish", CatalogReferenceMissing, "home/defaults",
      parts => parts.HomeDefaults = parts.HomeDefaults with { Finishes = Valid.With(parts.HomeDefaults.Finishes, EnSurfaceRole.Roof, "gold") }),
    new("unknown finish of a zone", CatalogReferenceMissing, "home/zones/bath/defaults", parts => parts.Bath(zone => zone with
    {
      Defaults = new ThmDefaults { Finishes = new Dictionary<EnSurfaceRole, string> { [EnSurfaceRole.Floor] = "gold" } },
    })),
    new("unknown filler of a knob value", CatalogReferenceMissing, "home/knobs/era/old/defaults",
      parts => parts.Old(value => value with { Defaults = new ThmDefaults { Filler = "gone" } })),
    new("finish with a color set", CatalogColorSetInvalid, "home/defaults",
      parts => parts.HomeDefaults = parts.HomeDefaults with { Finishes = Valid.With(parts.HomeDefaults.Finishes, EnSurfaceRole.Roof, "terry") }),
    new("finish with a texture set", CatalogTextureSetInvalid, "home/defaults",
      parts => parts.HomeDefaults = parts.HomeDefaults with { Finishes = Valid.With(parts.HomeDefaults.Finishes, EnSurfaceRole.Roof, "paper") }),
    new("panel as a filler", CatalogAssetKindWrong, "home/defaults", parts => parts.HomeDefaults = parts.HomeDefaults with { Filler = "panel" }),
    new("filler as a seam", CatalogAssetKindWrong, "home/defaults", parts => parts.HomeDefaults = parts.HomeDefaults with { Seams = parts.HomeDefaults.Seams! with { Wall = "filler" } }),
    new("seamless kind without a namespace", CatalogTagInvalid, "home/defaults",
      parts => parts.HomeDefaults = parts.HomeDefaults with { Seams = parts.HomeDefaults.Seams! with { Seamless = ["t.tile", "tile"] } }),
    new("structural tag as a seamless kind of a zone", CatalogTagInvalid, "home/zones/bath/defaults",
      parts => parts.Bath(zone => zone with { Defaults = new ThmDefaults { Seams = new ThmSeamDefaults { Seamless = ["s.room"] } } })),
    new("slab as a wall", CatalogDefaultMisfit, "home/defaults", parts => parts.HomeDefaults = parts.HomeDefaults with
    {
      BoundaryTypes = Valid.With(parts.HomeDefaults.BoundaryTypes, EnBoundaryRole.InteriorWall, "slab.floor"),
    }),
    new("mass panel with relief", CatalogDefaultMisfit, "home/defaults", parts => parts.HomeDefaults = parts.HomeDefaults with { Mass = "half" }),
    new("panel for another kind", CatalogDefaultMisfit, "home/defaults", parts => Panels(parts, EnBoundaryKind.Slab, set => set with { TwoSided = "pane" })),
    new("panel for another type", CatalogDefaultMisfit, "home/defaults", parts => parts.HomeDefaults = parts.HomeDefaults with
    {
      Panels = parts.HomeDefaults.Panels! with { ByType = Valid.With(parts.HomeDefaults.Panels.ByType, "wall.inner", new ThmPanelSet { TwoSided = "pane", Half = "half", Fill = "fill" }) },
    }),
    new("fill panel of fixed size", CatalogDefaultMisfit, "home/defaults", parts =>
    {
      parts.Assets["flat"] = parts.Assets["half"] with { Relief = 0f };
      Panels(parts, EnBoundaryKind.Slab, set => set with { Fill = "flat" });
    }),
    new("fill panel with relief", CatalogDefaultMisfit, "home/defaults", parts =>
    {
      parts.Assets["rough"] = parts.Assets["fill"] with { Relief = 0.01f };
      Panels(parts, EnBoundaryKind.Slab, set => set with { Fill = "rough" });
    }),
    new("glass wall without a two-sided panel", CatalogDefaultMisfit, "home/subthemes/flat/defaults", parts => parts.Flat(subtheme => subtheme with
    {
      Defaults = new ThmDefaults { Panels = new ThmPanelDefaults { ByType = new Dictionary<string, ThmPanelSet> { ["wall.glass"] = new() { Half = "half" } } } },
    })),
    new("half panel as a two-sided one", CatalogAssetKindWrong, "home/defaults", parts => Panels(parts, EnBoundaryKind.Wall, set => set with { TwoSided = "half" })),
    new("window as a doorway", CatalogDefaultMisfit, "home/defaults", parts => parts.HomeDefaults = parts.HomeDefaults with
    {
      Openings = Valid.Openings((EnOpeningKind.Doorway, "window")),
    }),
    new("door in a slab", CatalogDefaultMisfit, "home/defaults", parts => parts.HomeDefaults = parts.HomeDefaults with
    {
      Openings = Valid.With(parts.HomeDefaults.Openings, EnOpeningKind.Doorway, new Dictionary<EnBoundaryRole, string> { [EnBoundaryRole.FloorSlab] = "door" }),
    }),
    new("secret door without its tag", CatalogDefaultMisfit, "home/defaults", parts => parts.HomeDefaults = parts.HomeDefaults with
    {
      SecretOpenings = Valid.Openings((EnOpeningKind.Doorway, "door")),
    }),
    new("straight stairs as a spiral", CatalogDefaultMisfit, "home/defaults", parts => parts.HomeDefaults = parts.HomeDefaults with
    {
      Features = new ThmFeatureDefaults { ByShape = new Dictionary<EnFeatureShape, string> { [EnFeatureShape.Spiral] = "stairs" } },
    }),
    new("ladder as stairs", CatalogDefaultMisfit, "home/defaults", parts => parts.HomeDefaults = parts.HomeDefaults with
    {
      Features = new ThmFeatureDefaults { ByShape = new Dictionary<EnFeatureShape, string> { [EnFeatureShape.Straight] = "ladder" } },
    }),
    new("stairs as a rope", CatalogDefaultMisfit, "home/defaults", parts => parts.HomeDefaults = parts.HomeDefaults with
    {
      Features = new ThmFeatureDefaults { ByKind = new Dictionary<EnFeatureKind, string> { [EnFeatureKind.Rope] = "stairs" } },
    }),
    new("threshold of fixed height", CatalogDefaultMisfit, "home/defaults", parts =>
    {
      parts.Assets["strip"] = parts.Assets["threshold"] with { Stretch = EnThmAxes.X | EnThmAxes.Y };
      parts.HomeDefaults = parts.HomeDefaults with { Seams = parts.HomeDefaults.Seams! with { Threshold = "strip" } };
    }),
    new("default for holes", CatalogDefaultUnused, "home/zones/bath/defaults", parts =>
    {
      var fits = new ThmFits { Openings = new Dictionary<EnOpeningKind, IReadOnlyList<EnBoundaryKind>> { [EnOpeningKind.Hole] = [EnBoundaryKind.Wall] } };
      parts.Assets["hole"] = parts.Assets["door.secret"] with { Fits = fits };
      parts.Bath(zone => zone with { Defaults = new ThmDefaults { Openings = Valid.Openings((EnOpeningKind.Hole, "hole")) } });
    }, Warning),

    // Merged looks.
    new("no roof finish outdoors", CatalogDefaultMissing, "yard", parts => parts.Themes[1] = parts.Themes[1] with
    {
      Defaults = parts.Themes[1].Defaults! with { Finishes = Valid.Without(parts.Themes[1].Defaults!.Finishes, EnSurfaceRole.Roof) },
    }, Warning),
    new("no ceiling where a zone is enclosed", CatalogDefaultMissing, "yard", parts => parts.Themes[1] = parts.Themes[1] with
    {
      Zones = new Dictionary<string, ThmZone> { ["shed"] = new() { Enclosure = EnEnclosure.Enclosed } },
    }, Warning),
    new("see-through railing without a two-sided panel", CatalogDefaultMissing, "yard", parts => parts.Themes[1] = parts.Themes[1] with
    {
      Defaults = parts.Themes[1].Defaults! with
      {
        Panels = parts.Themes[1].Defaults!.Panels! with { ByKind = Valid.Without(parts.Themes[1].Defaults!.Panels!.ByKind, EnBoundaryKind.Railing) },
      },
    }, Warning),
    new("slabs without a half panel", CatalogDefaultMissing, "yard", parts => YardSlabs(parts, set => set with { Half = null }), Warning),
    new("slabs without a fill panel", CatalogDefaultMissing, "yard", parts => YardSlabs(parts, set => set with { Fill = null }), Warning),
    new("no ceiling in an enclosed subtheme", CatalogDefaultMissing, "yard/subthemes/shed", parts => parts.Themes[1] = parts.Themes[1] with
    {
      Subthemes = new Dictionary<string, ThmSubtheme> { ["shed"] = new() { Enclosure = EnEnclosure.Enclosed }, ["lawn"] = new() },
    }, Warning),
    new("no filler", CatalogDefaultMissing, "yard", parts => parts.Themes[1] = parts.Themes[1] with { Defaults = parts.Themes[1].Defaults! with { Filler = null } }, Warning),
    new("relief deeper than the frame", CatalogReliefTooDeep, "yard", parts =>
    {
      parts.Assets["stone"] = parts.Assets["half"] with { Relief = 0.05f };
      var defaults = parts.Themes[1].Defaults!;
      var wall = defaults.Panels!.ByKind[EnBoundaryKind.Wall] with { Half = "stone" };
      parts.Themes[1] = parts.Themes[1] with { Defaults = defaults with { Panels = defaults.Panels with { ByKind = Valid.With(defaults.Panels.ByKind, EnBoundaryKind.Wall, wall) } } };
    }, Warning),
    new("default finish a knob value excludes", CatalogKnobExcludesDefault, "home/knobs/era/old",
      parts => parts.HomeDefaults = parts.HomeDefaults with { Finishes = Valid.With(parts.HomeDefaults.Finishes, EnSurfaceRole.Mass, "paint.neon") }, Warning),
    new("default asset a knob value excludes", CatalogKnobExcludesDefault, "home/knobs/era/old",
      parts => parts.Asset("ladder", asset => asset with { Tags = ["c.modern"] }), Warning),
    new("zone default a knob value excludes", CatalogKnobExcludesDefault, "home/knobs/era/old", parts => parts.Bath(zone => zone with
    {
      Defaults = new ThmDefaults { Finishes = new Dictionary<EnSurfaceRole, string> { [EnSurfaceRole.WallInterior] = "paint.neon" } },
    }), Warning),
  ];

  /// <summary>Every case.</summary>
  public static IEnumerable<CatalogCase> All => [.. Assets, .. Openings, .. Themes, .. Degeneration, .. Defaults];

  /// <summary>A case that adds an include to the assets of <c>home</c>.</summary>
  private static CatalogCase Include(string name, EnIssueCode code, ThmInclude include, EnIssueSeverity severity = EnIssueSeverity.Error) =>
    new(name, code, "home/assets/3", parts => parts.Home = parts.Home with { Assets = [.. parts.Home.Assets, include] }, severity);

  /// <summary>A case that changes the mirrored twin of a door, which names no twin itself, so only the door is reported.</summary>
  private static CatalogCase Twin(string name, Func<ThmAsset, ThmAsset> change) => new(name, CatalogMirrorDiffers, "assets/door",
    parts => parts.Asset("door.mirrored", asset => change(asset) with { Mirror = null }));

  /// <summary>Technical facts with the triangle budget of one tag.</summary>
  private static ThmCatalogMeta Budget(string tag, int triangles) => new() { TriangleBudget = new Dictionary<string, int> { [tag] = triangles } };

  /// <summary>Set the parameter <c>color</c> of a material.</summary>
  private static void Color(Valid parts, string material, string color) =>
    parts.Materials[material] = parts.Materials[material] with { Params = new Dictionary<string, string> { ["color"] = color } };

  /// <summary>Put a second color into the color set that is used.</summary>
  private static void Colors(Valid parts, string color, float weight = 1f) =>
    parts.ColorSets["towels"] = [parts.ColorSets["towels"][0], new ThmColor { Color = color, Weight = weight }];

  /// <summary>Set the parameter <c>textureSet</c> of a material.</summary>
  private static void TextureSet(Valid parts, string material, string set) =>
    parts.Materials[material] = parts.Materials[material] with { Params = new Dictionary<string, string> { ["textureSet"] = set } };

  /// <summary>Change the texture set that is used.</summary>
  private static void Label(Valid parts, Func<ThmTextureSet, ThmTextureSet> change) => parts.TextureSets["label"] = change(parts.TextureSets["label"]);

  /// <summary>Set the parameter <c>wear</c> of a material.</summary>
  private static void WearOf(Valid parts, string material, string set) =>
    parts.Materials[material] = parts.Materials[material] with { Params = new Dictionary<string, string> { ["wear"] = set } };

  /// <summary>Change the wear set that is used.</summary>
  private static void Wear(Valid parts, Func<ThmWearSet, ThmWearSet> change) => parts.WearSets["threadbare"] = change(parts.WearSets["threadbare"]);

  /// <summary>Put a second picture into the texture set that is used.</summary>
  private static void Picture(Valid parts, ThmPixelRect rect, float weight = 1f) =>
    Label(parts, set => set with { Textures = [set.Textures[0], new ThmTexture { Rect = rect, Weight = weight }] });

  /// <summary>Change the first moving part of the shelf, its drawer.</summary>
  private static void MovingPart(Valid parts, Func<ThmMovingPart, ThmMovingPart> change) =>
    parts.Asset("shelf", asset => asset with { MovingParts = [change(asset.MovingParts[0]), .. asset.MovingParts.Skip(1)] });

  /// <summary>Change the place at which the shelf holds a towel.</summary>
  private static void Hold(Valid parts, Func<ThmHold, ThmHold> change) => parts.Asset("shelf", asset => asset with { Holds = [change(asset.Holds[0])] });

  /// <summary>Change the version of the old sofa for a wall behind it.</summary>
  private static void Version(Valid parts, Func<ThmAsset, ThmAsset> change) => parts.Asset("sofa.old.back", change);

  /// <summary>Change one component of the secret door, the only door without a twin.</summary>
  private static void Component(Valid parts, int index, Func<ThmOpeningComponent, ThmOpeningComponent> change) => parts.Asset("door.secret", asset =>
  {
    var components = asset.Components.ToArray();
    components[index] = change(components[index]);
    return asset with { Components = components };
  });

  /// <summary>Give a component of the secret door an alternative; <c>door.glass</c> is a new asset like the leaf.</summary>
  private static void Alternative(Valid parts, int index, string key, Func<ThmOpeningComponent, ThmOpeningComponent>? change = null, float weight = 1f)
  {
    parts.Assets["door.glass"] = parts.Assets["door.leaf"];
    Component(parts, index, component =>
    {
      var changed = component with { Alternatives = [new ThmAlternative { Asset = key, Weight = weight }] };
      return change is null ? changed : change(changed);
    });
  }

  /// <summary>A hinge at the anchor.</summary>
  private static ThmHinge Hinge() => new() { OpenAngle = 90f };

  /// <summary>Change the default panels of a boundary kind in <c>home</c>.</summary>
  private static void Panels(Valid parts, EnBoundaryKind kind, Func<ThmPanelSet, ThmPanelSet> change)
  {
    var panels = parts.HomeDefaults.Panels!;
    parts.HomeDefaults = parts.HomeDefaults with { Panels = panels with { ByKind = Valid.With(panels.ByKind, kind, change(panels.ByKind[kind])) } };
  }

  /// <summary>Change the default panels of slabs in <c>yard</c>.</summary>
  private static void YardSlabs(Valid parts, Func<ThmPanelSet, ThmPanelSet> change)
  {
    var defaults = parts.Themes[1].Defaults!;
    var kinds = Valid.With(defaults.Panels!.ByKind, EnBoundaryKind.Slab, change(defaults.Panels.ByKind[EnBoundaryKind.Slab]));
    parts.Themes[1] = parts.Themes[1] with { Defaults = defaults with { Panels = defaults.Panels with { ByKind = kinds } } };
  }
}
