using System;
using System.Collections.Generic;
using System.Globalization;
using Barotrauma;
using Barotrauma.Networking;
using Barotrauma.Plugins;
using Microsoft.Xna.Framework;

namespace EuropaOdyssey.Config
{
    /// <summary>
    /// Central configuration backed by Barotrauma's native ISettingsService (ServerAuthority).
    /// Safe to use with null ISettingsService inside unit tests.
    /// </summary>
    public static class EoSettings
    {
        public static readonly Identifier EnableBigSectorsId = "eo_enable_big_sectors".ToIdentifier();
        public static readonly Identifier EnableExtendedSensorsId = "eo_enable_extended_sensors".ToIdentifier();
        public static readonly Identifier EnableOpticalPeriscopeId = "eo_enable_optical_periscope".ToIdentifier();
        public static readonly Identifier EnableMacroEcologyId = "eo_enable_macro_ecology".ToIdentifier();
        public static readonly Identifier EnableAbyssBossBasinId = "eo_enable_abyss_boss_basin".ToIdentifier();
        public static readonly Identifier EnableBalanceSlidersId = "eo_enable_balance_sliders".ToIdentifier();
        public static readonly Identifier EnableAnchorSaveId = "eo_enable_anchor_save".ToIdentifier();

        public static readonly Identifier FuelConsumptionMultId = "eo_fuel_consumption_mult".ToIdentifier();
        public static readonly Identifier NaturalDeteriorationMultId = "eo_natural_deterioration_mult".ToIdentifier();
        public static readonly Identifier CruiseSpeedMultId = "eo_cruise_speed_mult".ToIdentifier();
        public static readonly Identifier AmbientMonsterDensityId = "eo_ambient_monster_density".ToIdentifier();
        public static readonly Identifier SectorScaleMultId = "eo_sector_scale_mult".ToIdentifier();
        public static readonly Identifier SonarRangeMultId = "eo_sonar_range_mult".ToIdentifier();
        public static readonly Identifier RoutineLootMultId = "eo_routine_loot_mult".ToIdentifier();

        public static readonly Identifier EnableLevelGenOptId = "eo_enable_levelgen_opt".ToIdentifier();
        public static readonly Identifier EnableWallChunkingId = "eo_enable_wall_chunking".ToIdentifier();
        public static readonly Identifier VerbosePerfLogId = "eo_verbose_perf_log".ToIdentifier();

        private static ISettingsService? _settingsService;

        private static BooleanSetting? _enableBigSectors;
        private static BooleanSetting? _enableExtendedSensors;
        private static BooleanSetting? _enableOpticalPeriscope;
        private static BooleanSetting? _enableMacroEcology;
        private static BooleanSetting? _enableAbyssBossBasin;
        private static BooleanSetting? _enableBalanceSliders;
        private static BooleanSetting? _enableAnchorSave;

        private static FloatSetting? _fuelConsumptionMult;
        private static FloatSetting? _naturalDeteriorationMult;
        private static FloatSetting? _cruiseSpeedMult;
        private static FloatSetting? _ambientMonsterDensity;
        private static FloatSetting? _sectorScaleMult;
        private static FloatSetting? _sonarRangeMult;
        private static FloatSetting? _routineLootMult;

        private static BooleanSetting? _enableLevelGenOpt;
        private static BooleanSetting? _enableWallChunking;
        private static BooleanSetting? _verbosePerfLog;

        private static bool _fallbackBigSectors = true;
        private static bool _fallbackExtendedSensors = true;
        private static bool _fallbackOpticalPeriscope = true;
        private static bool _fallbackMacroEcology = true;
        private static bool _fallbackAbyssBossBasin = true;
        private static bool _fallbackBalanceSliders = true;
        private static bool _fallbackAnchorSave = true;

        private static float _fallbackFuelMult = EoPresetCatalog.DeepSeaLife.FuelConsumptionMult;
        private static float _fallbackDeteriorationMult = EoPresetCatalog.DeepSeaLife.NaturalDeteriorationMult;
        private static float _fallbackCruiseSpeedMult = EoPresetCatalog.DeepSeaLife.CruiseSpeedMult;
        private static float _fallbackMonsterDensity = EoPresetCatalog.DeepSeaLife.AmbientMonsterDensity;
        private static float _fallbackSectorScaleMult = EoPresetCatalog.DeepSeaLife.SectorScaleMult;
        private static float _fallbackSonarRangeMult = EoPresetCatalog.DeepSeaLife.SonarRangeMult;
        private static float _fallbackRoutineLootMult = EoPresetCatalog.DeepSeaLife.RoutineLootMult;

        private static bool _fallbackLevelGenOpt = true;
        private static bool _fallbackWallChunking = true;
        private static bool _fallbackVerbosePerfLog;

        public static bool EnableBigSectors
        {
            get => _enableBigSectors?.Value ?? _fallbackBigSectors;
            set => _fallbackBigSectors = value;
        }

        public static bool EnableExtendedSensors
        {
            get => _enableExtendedSensors?.Value ?? _fallbackExtendedSensors;
            set => _fallbackExtendedSensors = value;
        }

        public static bool EnableOpticalPeriscope
        {
            get => _enableOpticalPeriscope?.Value ?? _fallbackOpticalPeriscope;
            set => _fallbackOpticalPeriscope = value;
        }

        public static bool EnableMacroEcology
        {
            get => _enableMacroEcology?.Value ?? _fallbackMacroEcology;
            set => _fallbackMacroEcology = value;
        }

        public static bool EnableAbyssBossBasin
        {
            get => _enableAbyssBossBasin?.Value ?? _fallbackAbyssBossBasin;
            set => _fallbackAbyssBossBasin = value;
        }

        public static bool EnableBalanceSliders
        {
            get => _enableBalanceSliders?.Value ?? _fallbackBalanceSliders;
            set => _fallbackBalanceSliders = value;
        }

        public static bool EnableAnchorSave
        {
            get => _enableAnchorSave?.Value ?? _fallbackAnchorSave;
            set => _fallbackAnchorSave = value;
        }

        public static float FuelConsumptionMult
        {
            get => Math.Clamp(_fuelConsumptionMult?.Value ?? _fallbackFuelMult, 0.20f, 2.00f);
            set => _fallbackFuelMult = Math.Clamp(value, 0.20f, 2.00f);
        }

        public static float NaturalDeteriorationMult
        {
            get => Math.Clamp(_naturalDeteriorationMult?.Value ?? _fallbackDeteriorationMult, 0.10f, 2.00f);
            set => _fallbackDeteriorationMult = Math.Clamp(value, 0.10f, 2.00f);
        }

        public static float CruiseSpeedMult
        {
            get => Math.Clamp(_cruiseSpeedMult?.Value ?? _fallbackCruiseSpeedMult, 1.00f, 2.00f);
            set => _fallbackCruiseSpeedMult = Math.Clamp(value, 1.00f, 2.00f);
        }

        public static float AmbientMonsterDensity
        {
            get => Math.Clamp(_ambientMonsterDensity?.Value ?? _fallbackMonsterDensity, 0.10f, 2.00f);
            set => _fallbackMonsterDensity = Math.Clamp(value, 0.10f, 2.00f);
        }

        public static float SectorScaleMult
        {
            get => Math.Clamp(_sectorScaleMult?.Value ?? _fallbackSectorScaleMult, 1.00f, 3.00f);
            set => _fallbackSectorScaleMult = Math.Clamp(value, 1.00f, 3.00f);
        }

        public static float SonarRangeMult
        {
            get => Math.Clamp(_sonarRangeMult?.Value ?? _fallbackSonarRangeMult, 1.00f, 3.50f);
            set => _fallbackSonarRangeMult = Math.Clamp(value, 1.00f, 3.50f);
        }

        public static float RoutineLootMult
        {
            get => Math.Clamp(_routineLootMult?.Value ?? _fallbackRoutineLootMult, 0.25f, 2.00f);
            set => _fallbackRoutineLootMult = Math.Clamp(value, 0.25f, 2.00f);
        }

        public static bool EnableLevelGenOpt
        {
            get => _enableLevelGenOpt?.Value ?? _fallbackLevelGenOpt;
            set => _fallbackLevelGenOpt = value;
        }

        public static bool EnableWallChunking
        {
            get => _enableWallChunking?.Value ?? _fallbackWallChunking;
            set => _fallbackWallChunking = value;
        }

        public static bool VerbosePerfLog
        {
            get => _verbosePerfLog?.Value ?? _fallbackVerbosePerfLog;
            set => _fallbackVerbosePerfLog = value;
        }

        // Expose setting instances for custom Client UI grouping
        internal static BooleanSetting? EnableBigSectorsSetting => _enableBigSectors;
        internal static BooleanSetting? EnableExtendedSensorsSetting => _enableExtendedSensors;
        internal static BooleanSetting? EnableOpticalPeriscopeSetting => _enableOpticalPeriscope;
        internal static BooleanSetting? EnableMacroEcologySetting => _enableMacroEcology;
        internal static BooleanSetting? EnableAbyssBossBasinSetting => _enableAbyssBossBasin;
        internal static BooleanSetting? EnableBalanceSlidersSetting => _enableBalanceSliders;
        internal static BooleanSetting? EnableAnchorSaveSetting => _enableAnchorSave;
        internal static FloatSetting? FuelConsumptionMultSetting => _fuelConsumptionMult;
        internal static FloatSetting? NaturalDeteriorationMultSetting => _naturalDeteriorationMult;
        internal static FloatSetting? CruiseSpeedMultSetting => _cruiseSpeedMult;
        internal static FloatSetting? AmbientMonsterDensityMultSetting => _ambientMonsterDensity;
        internal static FloatSetting? SectorScaleMultSetting => _sectorScaleMult;
        internal static FloatSetting? SonarRangeMultSetting => _sonarRangeMult;
        internal static FloatSetting? RoutineLootMultSetting => _routineLootMult;
        internal static BooleanSetting? EnableLevelGenOptSetting => _enableLevelGenOpt;
        internal static BooleanSetting? EnableWallChunkingSetting => _enableWallChunking;
        internal static BooleanSetting? VerbosePerfLogSetting => _verbosePerfLog;

        public static void Initialize(ISettingsService? settingsService)
        {
            _settingsService = settingsService;
            if (settingsService == null)
            {
                ClearSettingRefs();
                ResetFallbacksToDefaults();
                return;
            }

            RegisterBool(settingsService, EnableBigSectorsId, true, "eo.setting.enable_big_sectors", "Enable Big Sector Generation",
                "eo.setting.enable_big_sectors.tooltip", "Dynamically scales navigable connection levels (Outposts untouched).", SettingSyncMode.ServerAuthority);
            RegisterBool(settingsService, EnableExtendedSensorsId, true, "eo.setting.enable_extended_sensors", "Enable Three-Tier Extended Sonar & Optics",
                "eo.setting.enable_extended_sensors.tooltip", "Enables 3-tier dynamic sonar range, adaptive terrain grid scanning, and long-range echoes. Disable to yield Sonar patches to mods like ESR.", SettingSyncMode.ServerAuthority);
            RegisterBool(settingsService, EnableOpticalPeriscopeId, true, "eo.setting.enable_optical_periscope", "Enable Optical Zoom Periscope & Rangefinder",
                "eo.setting.enable_optical_periscope.tooltip", "Allows smooth scroll-wheel zoom and tactical range/bearing readout on periscopes and fixed optics.", SettingSyncMode.NoSync);
            RegisterBool(settingsService, EnableMacroEcologyId, true, "eo.setting.enable_macro_ecology", "Enable A-Life Dormant Monster Echoes",
                "eo.setting.enable_macro_ecology.tooltip", "Continuously simulates large monsters outside DisableDistance and surfaces long-range low-frequency sonar echoes.", SettingSyncMode.ServerAuthority);
            RegisterBool(settingsService, EnableAbyssBossBasinId, true, "eo.setting.enable_abyss_boss_basin", "Enable Abyss Boss Arena Basin",
                "eo.setting.enable_abyss_boss_basin.tooltip", "Deterministically carves an open seafloor basin inside large abyss zones where abyssal bosses naturally patrol.", SettingSyncMode.ServerAuthority);
            RegisterBool(settingsService, EnableBalanceSlidersId, true, "eo.setting.enable_balance_sliders", "Enable Deep-Sea Balance Sliders",
                "eo.setting.enable_balance_sliders.tooltip", "Dynamically scales fuel, deterioration, cruise thrust, corridor monsters, and routine loot.", SettingSyncMode.ServerAuthority);
            RegisterBool(settingsService, EnableAnchorSaveId, true, "eo.setting.enable_anchor_save", "Enable Anchor Save & Multi-Exit (Phase 3-4)",
                "eo.setting.enable_anchor_save.tooltip", "Reserved master toggle for Phase 3-4 anchor save & multi-exit.", SettingSyncMode.ServerAuthority);

            var d = EoPresetCatalog.DeepSeaLife;
            RegisterSlider(settingsService, FuelConsumptionMultId, d.FuelConsumptionMult, 0.20f, 2.00f, 0.05f,
                "eo.setting.fuel_consumption_mult", "Reactor Fuel Consumption",
                "eo.setting.fuel_consumption_mult.tooltip", "Runtime multiplier on ReactorBase.GetFuelConsumption().",
                FormatFuelLabel);
            RegisterSlider(settingsService, NaturalDeteriorationMultId, d.NaturalDeteriorationMult, 0.10f, 2.00f, 0.05f,
                "eo.setting.natural_deterioration_mult", "Natural Deterioration",
                "eo.setting.natural_deterioration_mult.tooltip", "Runtime multiplier on natural deterioration when ForceDeteriorationTimer <= 0.",
                FormatMultLabel);
            RegisterSlider(settingsService, CruiseSpeedMultId, d.CruiseSpeedMult, 1.00f, 2.00f, 0.05f,
                "eo.setting.cruise_speed_mult", "Cruise Thrust Compensation",
                "eo.setting.cruise_speed_mult.tooltip", "Runtime multiplier on player submarine engine thrust.",
                FormatMultLabel);
            RegisterSlider(settingsService, AmbientMonsterDensityId, d.AmbientMonsterDensity, 0.10f, 2.00f, 0.10f,
                "eo.setting.ambient_monster_density", "Ambient Corridor Monster Density",
                "eo.setting.ambient_monster_density.tooltip", "Adjusts corridor wandering monster events without diluting POIs/Bosses.",
                FormatMultLabel);
            RegisterSlider(settingsService, SectorScaleMultId, d.SectorScaleMult, 1.00f, 3.00f, 0.25f,
                "eo.setting.sector_scale_mult", "Sector Scale Multiplier",
                "eo.setting.sector_scale_mult.tooltip", "Scales level dimensions between 1.00x and 3.00x.",
                FormatMultLabel);
            RegisterSlider(settingsService, SonarRangeMultId, d.SonarRangeMult, 1.00f, 3.50f, 0.25f,
                "eo.setting.sonar_range_mult", "Sonar Range Multiplier",
                "eo.setting.sonar_range_mult.tooltip", "Runtime multiplier (1.00x-3.50x) for medium/long sonar tiers and adaptive terrain scanning.",
                FormatMultLabel);
            RegisterSlider(settingsService, RoutineLootMultId, d.RoutineLootMult, 0.25f, 2.00f, 0.05f,
                "eo.setting.routine_loot_mult", "Routine Wreck/Beacon Loot",
                "eo.setting.routine_loot_mult.tooltip", "Scales routine auto-placed loot in Wrecks and Beacon Stations.",
                FormatMultLabel);

            RegisterBool(settingsService, EnableLevelGenOptId, true, "eo.setting.enable_levelgen_opt", "Enable Level.Generate O(N²) Fix",
                "eo.setting.enable_levelgen_opt.tooltip", "Replaces quadratic loops in Level.Generate with spatial grid and HashSet lookups.", SettingSyncMode.ServerAuthority);
            RegisterBool(settingsService, EnableWallChunkingId, true, "eo.setting.enable_wall_chunking", "Enable 16k Wall Frustum Chunking (Client)",
                "eo.setting.enable_wall_chunking.tooltip", "Partitions level wall vertex buffers into 16,000x16,000 frustum-culled chunks.", SettingSyncMode.NoSync);
            RegisterBool(settingsService, VerbosePerfLogId, false, "eo.setting.verbose_perf_log", "Verbose Performance Logging",
                "eo.setting.verbose_perf_log.tooltip", "Logs level generation and rendering performance telemetry to the F3 console.", SettingSyncMode.NoSync);

            settingsService.Load();

            _enableBigSectors = settingsService.RetrieveSetting<BooleanSetting>(EnableBigSectorsId);
            _enableExtendedSensors = settingsService.RetrieveSetting<BooleanSetting>(EnableExtendedSensorsId);
            _enableOpticalPeriscope = settingsService.RetrieveSetting<BooleanSetting>(EnableOpticalPeriscopeId);
            _enableMacroEcology = settingsService.RetrieveSetting<BooleanSetting>(EnableMacroEcologyId);
            _enableAbyssBossBasin = settingsService.RetrieveSetting<BooleanSetting>(EnableAbyssBossBasinId);
            _enableBalanceSliders = settingsService.RetrieveSetting<BooleanSetting>(EnableBalanceSlidersId);
            _enableAnchorSave = settingsService.RetrieveSetting<BooleanSetting>(EnableAnchorSaveId);

            _fuelConsumptionMult = settingsService.RetrieveSetting<FloatSetting>(FuelConsumptionMultId);
            _naturalDeteriorationMult = settingsService.RetrieveSetting<FloatSetting>(NaturalDeteriorationMultId);
            _cruiseSpeedMult = settingsService.RetrieveSetting<FloatSetting>(CruiseSpeedMultId);
            _ambientMonsterDensity = settingsService.RetrieveSetting<FloatSetting>(AmbientMonsterDensityId);
            _sectorScaleMult = settingsService.RetrieveSetting<FloatSetting>(SectorScaleMultId);
            _sonarRangeMult = settingsService.RetrieveSetting<FloatSetting>(SonarRangeMultId);
            _routineLootMult = settingsService.RetrieveSetting<FloatSetting>(RoutineLootMultId);

            _enableLevelGenOpt = settingsService.RetrieveSetting<BooleanSetting>(EnableLevelGenOptId);
            _enableWallChunking = settingsService.RetrieveSetting<BooleanSetting>(EnableWallChunkingId);
            _verbosePerfLog = settingsService.RetrieveSetting<BooleanSetting>(VerbosePerfLogId);
        }

        public static void ApplyPreset(EoPreset preset, bool saveImmediately = true)
        {
            var values = EoPresetCatalog.Get(preset);

            SetFloat(_fuelConsumptionMult, values.FuelConsumptionMult, v => _fallbackFuelMult = v);
            SetFloat(_naturalDeteriorationMult, values.NaturalDeteriorationMult, v => _fallbackDeteriorationMult = v);
            SetFloat(_cruiseSpeedMult, values.CruiseSpeedMult, v => _fallbackCruiseSpeedMult = v);
            SetFloat(_ambientMonsterDensity, values.AmbientMonsterDensity, v => _fallbackMonsterDensity = v);
            SetFloat(_sectorScaleMult, values.SectorScaleMult, v => _fallbackSectorScaleMult = v);
            SetFloat(_sonarRangeMult, values.SonarRangeMult, v => _fallbackSonarRangeMult = v);
            SetFloat(_routineLootMult, values.RoutineLootMult, v => _fallbackRoutineLootMult = v);

            if (saveImmediately)
            {
                _settingsService?.Save();
            }
        }

        public static float ComputeEffectiveFuelMultiplier(float campaignFuelMultiplier, float modFuelMultiplier, bool balanceEnabled)
        {
            float baseMult = Math.Max(0f, campaignFuelMultiplier);
            return balanceEnabled ? baseMult * Math.Max(0f, modFuelMultiplier) : baseMult;
        }

        public static float GetCurrentCampaignFuelMultiplier()
        {
            try
            {
                return GameMain.GameSession?.Campaign?.Settings.FuelMultiplier ?? 1.0f;
            }
            catch
            {
                return 1.0f;
            }
        }

        public static float GetCurrentEffectiveFuelMultiplier()
        {
            return ComputeEffectiveFuelMultiplier(GetCurrentCampaignFuelMultiplier(), FuelConsumptionMult, EnableBalanceSliders);
        }

        public static IEnumerable<ISetting> GetOrderedSettings()
        {
            ISetting?[] ordered =
            {
                _enableBigSectors, _enableExtendedSensors, _enableOpticalPeriscope, _enableMacroEcology, _enableAbyssBossBasin,
                _enableBalanceSliders, _enableAnchorSave,
                _fuelConsumptionMult, _naturalDeteriorationMult, _cruiseSpeedMult, _ambientMonsterDensity,
                _sectorScaleMult, _sonarRangeMult, _routineLootMult,
                _enableLevelGenOpt, _enableWallChunking, _verbosePerfLog
            };

            foreach (var s in ordered)
            {
                if (s != null) { yield return s; }
            }
        }

        public static void Dispose()
        {
            _settingsService = null;
            ClearSettingRefs();
            ResetFallbacksToDefaults();
        }

        private static void ClearSettingRefs()
        {
            _enableBigSectors = null;
            _enableExtendedSensors = null;
            _enableOpticalPeriscope = null;
            _enableMacroEcology = null;
            _enableAbyssBossBasin = null;
            _enableBalanceSliders = null;
            _enableAnchorSave = null;
            _fuelConsumptionMult = null;
            _naturalDeteriorationMult = null;
            _cruiseSpeedMult = null;
            _ambientMonsterDensity = null;
            _sectorScaleMult = null;
            _sonarRangeMult = null;
            _routineLootMult = null;
            _enableLevelGenOpt = null;
            _enableWallChunking = null;
            _verbosePerfLog = null;
        }

        private static void ResetFallbacksToDefaults()
        {
            _fallbackBigSectors = true;
            _fallbackExtendedSensors = true;
            _fallbackOpticalPeriscope = true;
            _fallbackMacroEcology = true;
            _fallbackAbyssBossBasin = true;
            _fallbackBalanceSliders = true;
            _fallbackAnchorSave = true;

            var d = EoPresetCatalog.DeepSeaLife;
            _fallbackFuelMult = d.FuelConsumptionMult;
            _fallbackDeteriorationMult = d.NaturalDeteriorationMult;
            _fallbackCruiseSpeedMult = d.CruiseSpeedMult;
            _fallbackMonsterDensity = d.AmbientMonsterDensity;
            _fallbackSectorScaleMult = d.SectorScaleMult;
            _fallbackSonarRangeMult = d.SonarRangeMult;
            _fallbackRoutineLootMult = d.RoutineLootMult;

            _fallbackLevelGenOpt = true;
            _fallbackWallChunking = true;
            _fallbackVerbosePerfLog = false;
        }

        private static bool HasAuthorityPermission(ISetting _, Client? client) =>
            client == null ||
            client.Permissions.HasFlag(ClientPermissions.ManageRound) ||
            client.Permissions.HasFlag(ClientPermissions.ConsoleCommands);

        private static void RegisterBool(
            ISettingsService service,
            Identifier id,
            bool defaultValue,
            string labelKey,
            string labelFallback,
            string tooltipKey,
            string tooltipFallback,
            SettingSyncMode syncMode)
        {
            var setting = new BooleanSetting(id, defaultValue, TextManager.Get(labelKey).Fallback(labelFallback))
            {
                ToolTip = TextManager.Get(tooltipKey).Fallback(tooltipFallback),
                ShowInUI = true,
                SyncMode = syncMode
            };
            if (syncMode == SettingSyncMode.ServerAuthority)
            {
                setting.IsAllowedToSet = HasAuthorityPermission;
            }
            service.RegisterSetting(setting);
        }

        private static void RegisterSlider(
            ISettingsService service,
            Identifier id,
            float defaultValue,
            float min,
            float max,
            float step,
            string labelKey,
            string labelFallback,
            string tooltipKey,
            string tooltipFallback,
            Func<float, string> labelFunc)
        {
            var setting = new FloatSetting(id, defaultValue, TextManager.Get(labelKey).Fallback(labelFallback))
            {
                ToolTip = TextManager.Get(tooltipKey).Fallback(tooltipFallback),
                ShowInUI = true,
                UseSlider = true,
                Range = new Vector2(min, max),
                StepValue = step,
                LabelFunc = labelFunc,
                SyncMode = SettingSyncMode.ServerAuthority,
                IsAllowedToSet = HasAuthorityPermission
            };
            service.RegisterSetting(setting);
        }

        private static void SetFloat(FloatSetting? setting, float value, Action<float> setFallback)
        {
            setFallback(value);
            if (setting != null)
            {
                setting.Set(value);
                setting.Apply();
                setting.IsDirty = true;
            }
        }

        private static string FormatMultLabel(float value) =>
            string.Format(CultureInfo.InvariantCulture, "{0:0.00}×", value);

        private static string FormatFuelLabel(float value)
        {
            float campaignMult = GetCurrentCampaignFuelMultiplier();
            if (MathF.Abs(campaignMult - 1.0f) > 0.001f)
            {
                float eff = ComputeEffectiveFuelMultiplier(campaignMult, value, EnableBalanceSliders);
                return string.Format(CultureInfo.InvariantCulture, "{0:0.00}× (Σ {1:0.00}×)", value, eff);
            }
            return FormatMultLabel(value);
        }
    }
}
