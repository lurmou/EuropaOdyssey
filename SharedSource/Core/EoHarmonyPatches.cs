using System;
using Barotrauma;
using Barotrauma.Plugins;
using EuropaOdyssey.Balance;
using EuropaOdyssey.Config;
using EuropaOdyssey.LevelGen;
using HarmonyLib;
#if CLIENT
using EuropaOdyssey.Rendering;
using EuropaOdyssey.Sensors;
#endif

namespace EuropaOdyssey.Core
{
    /// <summary>
    /// Coordinates all Harmony patches for EuropaOdyssey and cleans them up on Dispose.
    /// </summary>
    public static class EoHarmonyPatches
    {
        private static Harmony? _harmony;
        private static bool _patched;

        public static bool IsPatched => _patched;

        public static void Apply(IHarmonyProvider provider)
        {
            if (_patched) { return; }
            _patched = true;

            _harmony = provider.GetHarmony();
            LevelGenTranspiler.Apply(_harmony);
            SectorScalePatches.Apply(_harmony);
            AbyssBasinPatches.Apply(_harmony);
            BalancePatches.Apply(_harmony);
#if CLIENT
            LevelRendererPatches.Apply(_harmony);
            if (EoSettings.EnableExtendedSensors)
            {
                SonarPatches.Apply(_harmony);
            }
            else
            {
                SensorTelemetry.SonarPatchesInstalled = false;
                EoLog.Info("[EuropaOdyssey] Extended Sonar patches skipped (eo_enable_extended_sensors = false).");
            }
            PeriscopePatches.Apply(_harmony);
#endif
        }

        public static void Unpatch()
        {
            if (!_patched) { return; }
            _patched = false;

            try
            {
                _harmony?.UnpatchSelf();
            }
            catch (Exception ex)
            {
                EoLog.Warn($"[EuropaOdyssey] Failed to unpatch Harmony cleanly: {ex.Message}");
            }
            finally
            {
                _harmony = null;
#if CLIENT
                SensorTelemetry.SonarPatchesInstalled = false;
                SensorTelemetry.SonarPingTranspilerPatched = false;
                SensorTelemetry.SteeringTranspilerPatched = false;
                SensorTelemetry.PeriscopePatchesInstalled = false;
#endif
            }
        }
    }
}
