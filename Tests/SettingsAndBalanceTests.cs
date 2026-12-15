using Barotrauma;
using EuropaOdyssey.Balance;
using EuropaOdyssey.Config;
using Xunit;

namespace EuropaOdyssey.Tests
{
    public class SettingsAndBalanceTests
    {
        [Fact]
        public void Presets_MatchHandoffDefaultsAndApplyCleanly()
        {
            EoSettings.Initialize(null);

            EoSettings.ApplyPreset(EoPreset.VanillaHardcore, saveImmediately: false);
            Assert.Equal(1.00f, EoSettings.FuelConsumptionMult, 2);
            Assert.Equal(1.00f, EoSettings.NaturalDeteriorationMult, 2);
            Assert.Equal(1.00f, EoSettings.CruiseSpeedMult, 2);
            Assert.Equal(1.00f, EoSettings.AmbientMonsterDensity, 2);
            Assert.Equal(2.00f, EoSettings.SectorScaleMult, 2);
            Assert.Equal(2.00f, EoSettings.SonarRangeMult, 2);
            Assert.Equal(1.00f, EoSettings.RoutineLootMult, 2);

            EoSettings.ApplyPreset(EoPreset.RelaxedVoyage, saveImmediately: false);
            Assert.Equal(0.30f, EoSettings.FuelConsumptionMult, 2);
            Assert.Equal(0.30f, EoSettings.NaturalDeteriorationMult, 2);
            Assert.Equal(1.35f, EoSettings.CruiseSpeedMult, 2);
            Assert.Equal(0.30f, EoSettings.AmbientMonsterDensity, 2);
            Assert.Equal(2.50f, EoSettings.SonarRangeMult, 2);

            EoSettings.ApplyPreset(EoPreset.DeepSeaLife, saveImmediately: false);
            Assert.Equal(0.50f, EoSettings.FuelConsumptionMult, 2);
            Assert.Equal(0.50f, EoSettings.NaturalDeteriorationMult, 2);
            Assert.Equal(1.25f, EoSettings.CruiseSpeedMult, 2);
            Assert.Equal(0.50f, EoSettings.AmbientMonsterDensity, 2);
            Assert.Equal(2.00f, EoSettings.SectorScaleMult, 2);
            Assert.Equal(2.00f, EoSettings.SonarRangeMult, 2);
            Assert.Equal(0.75f, EoSettings.RoutineLootMult, 2);
        }

        [Fact]
        public void EffectiveFuelMultiplier_CombinesCampaignAndMod()
        {
            Assert.Equal(0.50f, EoSettings.ComputeEffectiveFuelMultiplier(1.0f, 0.50f, true), 3);
            Assert.Equal(0.25f, EoSettings.ComputeEffectiveFuelMultiplier(0.5f, 0.50f, true), 3);
            Assert.Equal(0.50f, EoSettings.ComputeEffectiveFuelMultiplier(0.5f, 0.50f, false), 3);
        }

        [Fact]
        public void AmbientCorridorMonster_ExcludesAllPoiAndAbyssTypes()
        {
            Assert.True(BalanceRules.IsAmbientCorridorMonster(Level.PositionType.MainPath));
            Assert.True(BalanceRules.IsAmbientCorridorMonster(Level.PositionType.SidePath));
            Assert.True(BalanceRules.IsAmbientCorridorMonster(Level.PositionType.MainPath | Level.PositionType.SidePath));

            Assert.False(BalanceRules.IsAmbientCorridorMonster(Level.PositionType.Cave));
            Assert.False(BalanceRules.IsAmbientCorridorMonster(Level.PositionType.Ruin));
            Assert.False(BalanceRules.IsAmbientCorridorMonster(Level.PositionType.Wreck));
            Assert.False(BalanceRules.IsAmbientCorridorMonster(Level.PositionType.Abyss));
            Assert.False(BalanceRules.IsAmbientCorridorMonster(Level.PositionType.AbyssCave));
            Assert.False(BalanceRules.IsAmbientCorridorMonster(Level.PositionType.BeaconStation));
            Assert.False(BalanceRules.IsAmbientCorridorMonster(Level.PositionType.MainPath | Level.PositionType.Cave));
        }

        [Fact]
        public void RoutineLoot_OnlyTargetsWrecksAndBeaconsAndProtectsRareTags()
        {
            Assert.True(BalanceRules.IsRoutineLootSubmarine(SubmarineType.Wreck));
            Assert.True(BalanceRules.IsRoutineLootSubmarine(SubmarineType.BeaconStation));

            Assert.False(BalanceRules.IsRoutineLootSubmarine(SubmarineType.Player));
            Assert.False(BalanceRules.IsRoutineLootSubmarine(SubmarineType.Outpost));
            Assert.False(BalanceRules.IsRoutineLootSubmarine(SubmarineType.OutpostModule));
            Assert.False(BalanceRules.IsRoutineLootSubmarine(SubmarineType.Ruin));

            Assert.True(BalanceRules.IsProtectedRareItem(new[] { "alien".ToIdentifier(), "smallitem".ToIdentifier() }));
            Assert.True(BalanceRules.IsProtectedRareItem(new[] { "GeneticMaterial".ToIdentifier() }));
            Assert.False(BalanceRules.IsProtectedRareItem(new[] { "smallitem".ToIdentifier(), "munition".ToIdentifier() }));
        }
    }
}
