using System;

namespace EuropaOdyssey.Config
{
    public enum EoPreset
    {
        DeepSeaLife,
        VanillaHardcore,
        RelaxedVoyage
    }

    public readonly record struct EoPresetValues(
        float FuelConsumptionMult,
        float NaturalDeteriorationMult,
        float CruiseSpeedMult,
        float AmbientMonsterDensity,
        float SectorScaleMult,
        float SonarRangeMult,
        float RoutineLootMult);

    public static class EoPresetCatalog
    {
        public static readonly EoPresetValues DeepSeaLife = new(
            FuelConsumptionMult: 0.50f,
            NaturalDeteriorationMult: 0.50f,
            CruiseSpeedMult: 1.25f,
            AmbientMonsterDensity: 0.50f,
            SectorScaleMult: 2.00f,
            SonarRangeMult: 2.00f,
            RoutineLootMult: 0.75f);

        public static readonly EoPresetValues VanillaHardcore = new(
            FuelConsumptionMult: 1.00f,
            NaturalDeteriorationMult: 1.00f,
            CruiseSpeedMult: 1.00f,
            AmbientMonsterDensity: 1.00f,
            SectorScaleMult: 2.00f,
            SonarRangeMult: 2.00f,
            RoutineLootMult: 1.00f);

        public static readonly EoPresetValues RelaxedVoyage = new(
            FuelConsumptionMult: 0.30f,
            NaturalDeteriorationMult: 0.30f,
            CruiseSpeedMult: 1.35f,
            AmbientMonsterDensity: 0.30f,
            SectorScaleMult: 2.00f,
            SonarRangeMult: 2.50f,
            RoutineLootMult: 0.75f);

        public static EoPresetValues Get(EoPreset preset) => preset switch
        {
            EoPreset.DeepSeaLife => DeepSeaLife,
            EoPreset.VanillaHardcore => VanillaHardcore,
            EoPreset.RelaxedVoyage => RelaxedVoyage,
            _ => DeepSeaLife
        };

        public static bool TryParse(string? name, out EoPreset preset)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                preset = default;
                return false;
            }

            switch (name.Trim().ToLowerInvariant())
            {
                case "life":
                case "deep":
                case "deepsealife":
                case "default":
                    preset = EoPreset.DeepSeaLife;
                    return true;
                case "hardcore":
                case "vanilla":
                case "vanillahardcore":
                    preset = EoPreset.VanillaHardcore;
                    return true;
                case "relaxed":
                case "chill":
                case "relaxedvoyage":
                    preset = EoPreset.RelaxedVoyage;
                    return true;
                default:
                    preset = default;
                    return false;
            }
        }
    }
}
