using LostInLimbo.LevelGen.Data.Result.Map.En;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// What fills one 1 m³ cell: air, solid mass or part of a feature. 8 bytes; the default is an
/// empty cell. Immutable; compares by value; plain data: <see cref="IsCanonical"/> checks it.
/// </summary>
/// <remarks>
/// Canonical form: each <see cref="Fill"/> uses only its own field, so equal content is always the
/// same bits. <see cref="EnCellFill.Empty"/>: everything else 0. <see cref="EnCellFill.Solid"/>:
/// <see cref="Material"/> (0 = theme default), <see cref="Feature"/> 0. <see cref="EnCellFill.Feature"/>:
/// <see cref="Feature"/> is the feature id, <see cref="Material"/> 0. <see cref="Shape"/> is
/// <see cref="EnCellShape.Full"/>.
/// </remarks>
/// <param name="Fill">What fills the cell.</param>
/// <param name="Shape">Shape of the cell; <see cref="EnCellShape.Full"/> only, for now.</param>
/// <param name="Material">Solid cells only: finish of the surface, index into the map's finishes; 0 = theme default.</param>
/// <param name="Feature">Feature cells only: id of the feature; 0 otherwise.</param>
public readonly record struct LilCell(EnCellFill Fill, EnCellShape Shape, ushort Material, int Feature)
{
  /// <summary>The empty cell (air); equal to <c>default</c>.</summary>
  public static LilCell Empty => default;

  /// <summary>Whether the cell is in canonical form (see remarks); an undefined fill or shape is not.</summary>
  public bool IsCanonical =>
    Shape == EnCellShape.Full
    && Fill switch
    {
      EnCellFill.Empty => Material == 0 && Feature == 0,
      EnCellFill.Solid => Feature == 0,
      EnCellFill.Feature => Material == 0,
      _ => false,
    };

  /// <summary>Create a solid cell.</summary>
  /// <param name="material">Surface finish, index into the map's finishes; 0 = theme default.</param>
  /// <returns>A canonical solid cell.</returns>
  public static LilCell Solid(ushort material = 0) => new(EnCellFill.Solid, EnCellShape.Full, material, 0);

  /// <summary>Create a cell belonging to a feature.</summary>
  /// <param name="featureId">Id of the feature.</param>
  /// <returns>A canonical feature cell.</returns>
  public static LilCell OfFeature(int featureId) => new(EnCellFill.Feature, EnCellShape.Full, 0, featureId);

  /// <summary>Every property by name, with numbers written the same in every culture (this text goes into messages).</summary>
  /// <returns>The text.</returns>
  public override string ToString() =>
    Invariant($"LilCell {{ Fill = {Fill}, Shape = {Shape}, Material = {Material}, Feature = {Feature}, IsCanonical = {IsCanonical} }}");
}
