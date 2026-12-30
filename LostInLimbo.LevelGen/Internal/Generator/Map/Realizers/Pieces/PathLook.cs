using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>The panels a theme path gives one boundary type; each null when it names none.</summary>
/// <param name="TwoSided">Shows both sides.</param>
/// <param name="Half">Shows one side.</param>
/// <param name="Fill">Flat panel of one side for wall fill and rims.</param>
internal sealed record PanelLook(PieceAsset? TwoSided, PieceAsset? Half, PieceAsset? Fill)
{
  /// <summary>No panels.</summary>
  public static readonly PanelLook None = new(null, null, null);

  /// <summary>Whether another set names the same panels. Compares by object: there is one per asset key.</summary>
  /// <param name="other">The other set.</param>
  /// <returns>True when all three are the same.</returns>
  public bool IsSameAs(PanelLook other) => ReferenceEquals(this, other)
    || ReferenceEquals(TwoSided, other.TwoSided) && ReferenceEquals(Half, other.Half) && ReferenceEquals(Fill, other.Fill);
}

/// <summary>The default look of a theme path as entries of a map's tables; looked up on first use.</summary>
internal sealed class PathLook
{
  /// <summary>Number of surface roles.</summary>
  private const int Roles = (int)EnSurfaceRole.Mass + 1;

  /// <summary>The map.</summary>
  private readonly LilMap _map;

  /// <summary>Finds assets and materials.</summary>
  private readonly PieceAssets _assets;

  /// <summary>The defaults.</summary>
  private readonly ThmDefaults _defaults;

  /// <summary>Default materials by surface role; null until looked up.</summary>
  private readonly ushort?[] _finishes = new ushort?[Roles];

  /// <summary>Panels by boundary type; null until looked up.</summary>
  private readonly PanelLook?[] _panels;

  /// <summary>Create for a path's defaults.</summary>
  /// <param name="map">The map; its boundary types are complete.</param>
  /// <param name="assets">Finds assets and materials.</param>
  /// <param name="defaults">The defaults.</param>
  public PathLook(LilMap map, PieceAssets assets, ThmDefaults defaults)
  {
    (_map, _assets, _defaults) = (map, assets, defaults);
    _panels = new PanelLook?[map.BoundaryTypes.Count];
    Mass = assets.OfOptional(defaults.Mass);
    Filler = assets.OfOptional(defaults.Filler);
    Threshold = AssetRules.IsNoThreshold(defaults.Seams?.Threshold) ? null : assets.OfOptional(defaults.Seams?.Threshold);
  }

  /// <summary>Panel of a solid cell's bare surface; null when the path names none.</summary>
  public PieceAsset? Mass { get; }

  /// <summary>Notch filler; null when the path names none.</summary>
  public PieceAsset? Filler { get; }

  /// <summary>Threshold under a doorway; null when the path names none or says there is none.</summary>
  public PieceAsset? Threshold { get; }

  /// <summary>The seam between two surfaces in one plane.</summary>
  /// <param name="normal">Normal of the plane.</param>
  /// <param name="side">The side of it they face.</param>
  /// <returns>The one for floors, ceilings or walls; null when the path names none.</returns>
  public PieceAsset? SeamOf(EnDimension normal, EnFaceSide side) => _assets.OfOptional(
    normal != EnDimension.Z ? _defaults.Seams?.Wall : side == EnFaceSide.B ? _defaults.Seams?.Floor : _defaults.Seams?.Ceiling);

  /// <summary>Tags of materials that meet without a seam when both have the same one; empty for none.</summary>
  public IReadOnlyList<string> Seamless => _defaults.Seams?.Seamless ?? [];

  /// <summary>The default material of a surface.</summary>
  /// <param name="role">Its role.</param>
  /// <returns>Index in the map's finishes; 0 when the path names none.</returns>
  public ushort FinishOf(EnSurfaceRole role) =>
    _finishes[(int)role] ??= _defaults.Finishes.TryGetValue(role, out var key) ? _assets.FinishOf(key) : (ushort)0;

  /// <summary>The panels of a boundary type: by its key, otherwise by its kind.</summary>
  /// <param name="type">Index of the boundary type.</param>
  /// <returns>The panels; without any when the path names none.</returns>
  public PanelLook PanelsOf(ushort type) => _panels[type] ??= FindPanels(_map.BoundaryTypes[type]);

  /// <summary>The default asset of an opening.</summary>
  /// <param name="kind">Its kind.</param>
  /// <param name="role">Role of the boundary it is in.</param>
  /// <param name="isSecret">Whether it is disguised.</param>
  /// <returns>The asset; null when the path names none.</returns>
  public PieceAsset? OpeningOf(EnOpeningKind kind, EnBoundaryRole role, bool isSecret) =>
    _assets.OfOptional(DefaultKeys.OpeningOf(_defaults, kind, role, isSecret));

  /// <summary>The default asset of a feature: by its shape, otherwise by its kind.</summary>
  /// <param name="kind">Its kind.</param>
  /// <param name="shape">Its shape.</param>
  /// <returns>The asset; null when the path names none.</returns>
  public PieceAsset? FeatureOf(EnFeatureKind kind, EnFeatureShape shape)
  {
    if (_defaults.Features is not { } features) return null;
    return features.ByShape.TryGetValue(shape, out var key) || features.ByKind.TryGetValue(kind, out key) ? _assets.Of(key) : null;
  }

  /// <summary>Look up the panels of a boundary type.</summary>
  private PanelLook FindPanels(LilBoundaryType type)
  {
    if (_defaults.Panels is not { } panels) return PanelLook.None;
    return panels.ByType.TryGetValue(_map.Strings[type.Key], out var set) || panels.ByKind.TryGetValue(type.Kind, out set)
      ? new PanelLook(_assets.OfOptional(set.TwoSided), _assets.OfOptional(set.Half), _assets.OfOptional(set.Fill))
      : PanelLook.None;
  }
}
