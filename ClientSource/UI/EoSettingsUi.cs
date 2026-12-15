using System;
using System.Globalization;
using Barotrauma;
using Barotrauma.Plugins;
using EuropaOdyssey.Config;
using Microsoft.Xna.Framework;

namespace EuropaOdyssey.UI
{
    /// <summary>
    /// Client-only Mod Settings UI override adding one-click presets, grouped sections,
    /// and a live combined effective fuel multiplier readout while preserving native
    /// Barotrauma Apply / Revert / ServerAuthority synchronization.
    /// </summary>
    public static class EoSettingsUi
    {
        public static void Attach(ISettingsService settingsService)
        {
            settingsService.OverrideUI = BuildSettingsUi;
        }

        public static void Detach(ISettingsService settingsService)
        {
            if (settingsService.OverrideUI == BuildSettingsUi)
            {
                settingsService.OverrideUI = null;
            }
        }

        private static void BuildSettingsUi(GUIFrame content)
        {
            new GUITextBlock(
                new RectTransform(new Vector2(1f, 0.06f), content.RectTransform),
                TextManager.Get("eo.ui.title").Fallback("EuropaOdyssey Voyage & Balance Settings"),
                textColor: GUIStyle.TextColorBright,
                font: GUIStyle.SubHeadingFont,
                textAlignment: Alignment.CenterLeft);

            // Preset bar
            var presetContainer = new GUIFrame(
                new RectTransform(new Vector2(1f, 0.09f), content.RectTransform),
                style: null);
            var presetLayout = new GUILayoutGroup(
                new RectTransform(Vector2.One, presetContainer.RectTransform),
                isHorizontal: true)
            {
                Stretch = true,
                RelativeSpacing = 0.02f
            };

            AddPresetButton(
                presetLayout.RectTransform,
                "eo.preset.deepsealife",
                "Deep Sea Life (Default)",
                "eo.preset.deepsealife.tooltip",
                "Recommended long-voyage preset.",
                EoPreset.DeepSeaLife);

            AddPresetButton(
                presetLayout.RectTransform,
                "eo.preset.vanillahardcore",
                "Vanilla Hardcore",
                "eo.preset.vanillahardcore.tooltip",
                "Keep vanilla consumption & monsters while enabling large sectors.",
                EoPreset.VanillaHardcore);

            AddPresetButton(
                presetLayout.RectTransform,
                "eo.preset.relaxedvoyage",
                "Relaxed Voyage",
                "eo.preset.relaxedvoyage.tooltip",
                "Submarine life and exploration focus.",
                EoPreset.RelaxedVoyage);

            // Live effective fuel multiplier banner
            var effectiveFuelText = new GUITextBlock(
                new RectTransform(new Vector2(1f, 0.055f), content.RectTransform),
                string.Empty,
                textColor: Color.LightCyan,
                font: GUIStyle.SmallFont,
                textAlignment: Alignment.CenterLeft)
            {
                OnAddedToGUIUpdateList = component =>
                {
                    if (component is GUITextBlock tb)
                    {
                        float camp = EoSettings.GetCurrentCampaignFuelMultiplier();
                        float mod = EoSettings.FuelConsumptionMultSetting?.PendingValue ?? EoSettings.FuelConsumptionMult;
                        bool enabled = EoSettings.EnableBalanceSlidersSetting?.PendingValue ?? EoSettings.EnableBalanceSliders;
                        float eff = EoSettings.ComputeEffectiveFuelMultiplier(camp, mod, enabled);
                        string prefix = TextManager.Get("eo.ui.effectivefuel").Fallback("Effective Fuel Consumption (Campaign × Mod):").Value;
                        tb.Text = string.Format(CultureInfo.InvariantCulture, "{0} {1:0.00}× ({2:0.00}× × {3:0.00}×)",
                            prefix, eff, camp, enabled ? mod : 1.00f);
                    }
                }
            };
            _ = effectiveFuelText;

            AddSectionHeader(content, "eo.ui.section.modules", "Core Module Toggles");
            AddSettingIfVisible(content, EoSettings.EnableBigSectorsSetting);
            AddSettingIfVisible(content, EoSettings.EnableBalanceSlidersSetting);
            AddSettingIfVisible(content, EoSettings.EnableExtendedSensorsSetting);
            AddSettingIfVisible(content, EoSettings.EnableAnchorSaveSetting);

            AddSectionHeader(content, "eo.ui.section.consumption", "Sustained Consumption");
            AddSettingIfVisible(content, EoSettings.FuelConsumptionMultSetting);
            AddSettingIfVisible(content, EoSettings.NaturalDeteriorationMultSetting);

            AddSectionHeader(content, "eo.ui.section.pacing", "Voyage Pacing & Ecology");
            AddSettingIfVisible(content, EoSettings.CruiseSpeedMultSetting);
            AddSettingIfVisible(content, EoSettings.AmbientMonsterDensityMultSetting);
            AddSettingIfVisible(content, EoSettings.EnableMacroEcologySetting);
            AddSettingIfVisible(content, EoSettings.EnableAbyssBossBasinSetting);

            AddSectionHeader(content, "eo.ui.section.exploration", "Sector Scale & Detection");
            AddSettingIfVisible(content, EoSettings.SectorScaleMultSetting);
            AddSettingIfVisible(content, EoSettings.SonarRangeMultSetting);
            AddSettingIfVisible(content, EoSettings.EnableOpticalPeriscopeSetting);

            AddSectionHeader(content, "eo.ui.section.economy", "Economy & Loot");
            AddSettingIfVisible(content, EoSettings.RoutineLootMultSetting);

            AddSectionHeader(content, "eo.ui.section.performance", "Performance & Diagnostics");
            AddSettingIfVisible(content, EoSettings.EnableLevelGenOptSetting);
            AddSettingIfVisible(content, EoSettings.EnableWallChunkingSetting);
            AddSettingIfVisible(content, EoSettings.VerbosePerfLogSetting);
        }

        private static void AddSectionHeader(GUIFrame content, string key, string fallback)
        {
            new GUITextBlock(
                new RectTransform(new Vector2(1f, 0.055f), content.RectTransform),
                TextManager.Get(key).Fallback(fallback),
                textColor: GUIStyle.Orange,
                font: GUIStyle.SubHeadingFont,
                textAlignment: Alignment.BottomLeft);
        }

        private static void AddSettingIfVisible(GUIFrame content, ISetting? setting)
        {
            if (setting != null && setting.ShowInUI)
            {
                setting.AddUI(content);
            }
        }

        private static void AddPresetButton(
            RectTransform parent,
            string labelKey,
            string labelFallback,
            string tooltipKey,
            string tooltipFallback,
            EoPreset preset)
        {
            var button = new GUIButton(
                new RectTransform(new Vector2(0.32f, 0.88f), parent),
                TextManager.Get(labelKey).Fallback(labelFallback),
                Alignment.Center)
            {
                ToolTip = TextManager.Get(tooltipKey).Fallback(tooltipFallback),
                OnClicked = (_, _) =>
                {
                    if (GameMain.Client != null &&
                        EoSettings.FuelConsumptionMultSetting is { } sample &&
                        !sample.IsAllowedToSet(sample, GameMain.Client.MyClient))
                    {
                        return false;
                    }
                    EoSettings.ApplyPreset(preset, saveImmediately: true);
                    return true;
                }
            };
            _ = button;
        }
    }
}
