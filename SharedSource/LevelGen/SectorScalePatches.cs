using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Barotrauma;
using EuropaOdyssey.Config;
using EuropaOdyssey.Core;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace EuropaOdyssey.LevelGen
{
    /// <summary>
    /// Dynamically scales LocationConnection LevelData.Size at runtime before Level.Generate,
    /// restores original unscaled Size during LevelData.Save to prevent save pollution,
    /// and maps GetRealWorldDepth Y coordinates proportionally to sector height.
    /// </summary>
    public static class SectorScalePatches
    {
        private sealed class BoxedPoint
        {
            public readonly Point Value;
            public BoxedPoint(Point value) => Value = value;
        }

        private static readonly ConditionalWeakTable<LevelData, BoxedPoint> OriginalSizes = new();
        private static readonly FieldInfo? LevelDataSizeField = AccessTools.Field(typeof(LevelData), nameof(LevelData.Size));

        public static void Apply(Harmony harmony)
        {
            var levelGenerate = AccessTools.Method(
                typeof(Level),
                nameof(Level.Generate),
                new[] { typeof(LevelData), typeof(bool), typeof(Location), typeof(Location) });
            if (levelGenerate != null)
            {
                harmony.Patch(
                    levelGenerate,
                    prefix: new HarmonyMethod(typeof(SectorScalePatches), nameof(OnLevelGeneratePrefix)),
                    postfix: new HarmonyMethod(typeof(SectorScalePatches), nameof(OnLevelGeneratePostfix)));
            }

            var levelDataSave = AccessTools.Method(typeof(LevelData), nameof(LevelData.Save), new[] { typeof(XElement) });
            if (levelDataSave != null)
            {
                harmony.Patch(
                    levelDataSave,
                    prefix: new HarmonyMethod(typeof(SectorScalePatches), nameof(OnLevelDataSavePrefix)),
                    finalizer: new HarmonyMethod(typeof(SectorScalePatches), nameof(OnLevelDataSaveFinalizer)));
            }

            var getRealWorldDepth = AccessTools.Method(typeof(Level), nameof(Level.GetRealWorldDepth), new[] { typeof(float) });
            if (getRealWorldDepth != null)
            {
                harmony.Patch(
                    getRealWorldDepth,
                    prefix: new HarmonyMethod(typeof(SectorScalePatches), nameof(OnGetRealWorldDepthPrefix)));
            }
        }

        public static void OnLevelGeneratePrefix(LevelData? levelData, out Stopwatch? __state)
        {
            __state = Stopwatch.StartNew();

            if (levelData == null || LevelDataSizeField == null) { return; }

            if (levelData.Type != LevelData.LevelType.LocationConnection)
            {
                LevelGenTelemetry.LastOriginalSize = levelData.Size;
                LevelGenTelemetry.LastScaledSize = levelData.Size;
                return;
            }

            var original = OriginalSizes.GetValue(levelData, static ld => new BoxedPoint(ld.Size));
            Point targetSize = (EoSettings.EnableBigSectors && EoSettings.SectorScaleMult > 1.001f)
                ? SectorScaleMath.ComputeScaledSize(original.Value, EoSettings.SectorScaleMult)
                : original.Value;

            if (levelData.Size != targetSize)
            {
                LevelDataSizeField.SetValue(levelData, targetSize);
            }

            LevelGenTelemetry.LastOriginalSize = original.Value;
            LevelGenTelemetry.LastScaledSize = targetSize;
        }

        public static void OnLevelGeneratePostfix(LevelData? levelData, Level? __result, Stopwatch? __state)
        {
            if (__state != null)
            {
                __state.Stop();
                LevelGenTelemetry.LastTotalMs = __state.Elapsed.TotalMilliseconds;
            }

            LevelGenTelemetry.LastSeed = levelData?.Seed ?? string.Empty;
            LevelGenTelemetry.LastOptEnabled = EoSettings.EnableLevelGenOpt;

            if (__result != null)
            {
                var cells = AccessTools.Field(typeof(Level), "cells")?.GetValue(__result) as System.Collections.ICollection;
                LevelGenTelemetry.LastCellCount = cells?.Count ?? 0;
            }

            if (EoSettings.VerbosePerfLog)
            {
                EoLog.Info(string.Format(
                    CultureInfo.InvariantCulture,
                    "[EuropaOdyssey] Level.Generate finished in {0:F1} ms (opt={1}, sites={2}, size={3}x{4} -> {5}x{6}, cells={7}, overlap={8:F1}ms, solid={9:F1}ms, cave={10:F1}ms)",
                    LevelGenTelemetry.LastTotalMs,
                    LevelGenTelemetry.LastOptEnabled,
                    LevelGenTelemetry.TranspilerSitesPatched,
                    LevelGenTelemetry.LastOriginalSize.X,
                    LevelGenTelemetry.LastOriginalSize.Y,
                    LevelGenTelemetry.LastScaledSize.X,
                    LevelGenTelemetry.LastScaledSize.Y,
                    LevelGenTelemetry.LastCellCount,
                    LevelGenTelemetry.LastOverlapCheckMs,
                    LevelGenTelemetry.LastSolidEdgeMs,
                    LevelGenTelemetry.LastCavePartitionMs));
            }
        }

        public static void OnLevelDataSavePrefix(LevelData __instance, out Point? __state)
        {
            __state = null;
            if (LevelDataSizeField == null) { return; }

            if (OriginalSizes.TryGetValue(__instance, out var original) && __instance.Size != original.Value)
            {
                __state = __instance.Size;
                LevelDataSizeField.SetValue(__instance, original.Value);
            }
        }

        public static void OnLevelDataSaveFinalizer(LevelData __instance, Point? __state)
        {
            if (__state.HasValue && LevelDataSizeField != null)
            {
                LevelDataSizeField.SetValue(__instance, __state.Value);
            }
        }

        public static void OnGetRealWorldDepthPrefix(Level __instance, ref float worldPositionY)
        {
            if (!EoSettings.EnableBigSectors) { return; }
            if (__instance.GenerationParams == null) { return; }
            worldPositionY = SectorScaleMath.MapWorldYForDepth(
                worldPositionY,
                __instance.Size.Y,
                __instance.GenerationParams.Height);
        }
    }
}
