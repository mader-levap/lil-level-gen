using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Internal.Prop.Data;

namespace LostInLimbo.LevelGen.Internal.Prop.Resolvers.Map;

/// <summary>
/// Resolves map configuration.
/// </summary>
/// <param name="propMain">Property dataset.</param>
/// <param name="propData">Internal data supporting config generation.</param>
internal sealed class MapResolver(PropMain propMain, PropData propData)
  : AResolver<CnfMap>(propMain, propData, SaltMapResolver)
{
  /// <summary>Salt for the map resolver sub-seed; keeps this pass off other passes' streams.</summary>
  private const long SaltMapResolver = 0x6366676D6170; // "cfgmap"

  /// <inheritdoc/>
  /// <remarks>
  /// Resolve map configuration based on given property dataset.
  /// </remarks>
  /// <returns>Resolved map configuration.</returns>
  public override CnfMap Execute()
  {
    // PLACEHOLDER: for now return default.
    return CnfMap.Default with
    {
      // For now nothing in map configuration.
      ValidatorOpts = ResolveValidatorOpts(),
    };
  }

  #region Validator options
  
  /// <summary>
  /// Resolve validator options.
  /// </summary>
  /// <returns>Validator options.</returns>
  private CnfValidMapOpt ResolveValidatorOpts()
  {
    return CnfValidMapOpt.Default with
    {
      Enabled = true,
    };
  }

  #endregion
}