using System;

namespace EuropaOdyssey.Sensors
{
    public enum SonarRangeTier
    {
        TacticalShort = 0,
        CruiseMedium = 1,
        DeepLong = 2
    }

    /// <summary>
    /// Shared telemetry counters for Phase 2 sensor subsystems (zero Client-only TypeRefs).
    /// </summary>
    public static class SensorTelemetry
    {
        public static bool SonarPatchesInstalled { get; set; }
        public static bool SonarPingTranspilerPatched { get; set; }
        public static bool SteeringTranspilerPatched { get; set; }
        public static bool PeriscopePatchesInstalled { get; set; }
        public static float LastActiveSonarRangeMeters { get; set; }
        public static SonarRangeTier LastActiveSonarTier { get; set; } = SonarRangeTier.CruiseMedium;
        public static float LastPeriscopeOpticalZoom { get; set; } = 1.0f;
    }

    /// <summary>
    /// Deterministic math for three-tier submarine sonar range, adaptive terrain grid depth,
    /// adaptive line step LOD, blip scaling, and acoustic noise decoupling.
    /// Zero Client-only UI/Graphics/Input references so Server &amp; Tests stay clean.
    /// </summary>
    public static class SonarTierMath
    {
        public const float MaxExtendedSonarRangePx = 45000f;
        public const float PixelsPerMeter = 100f;

        public static float ComputeTierRange(float vanillaBaseRange, SonarRangeTier tier, float sonarRangeMult)
        {
            if (vanillaBaseRange <= 0f || float.IsNaN(vanillaBaseRange) || float.IsInfinity(vanillaBaseRange))
            {
                return 0f;
            }

            float mult = Math.Clamp(sonarRangeMult, 1.00f, 3.50f);
            float scale = tier switch
            {
                SonarRangeTier.TacticalShort => 1.00f,
                SonarRangeTier.CruiseMedium => mult,
                SonarRangeTier.DeepLong => 1.0f + (mult - 1.0f) * 2.5f,
                _ => mult
            };

            float computed = vanillaBaseRange * scale;
            float cap = Math.Max(vanillaBaseRange, MaxExtendedSonarRangePx);
            return Math.Min(computed, cap);
        }

        public static SonarRangeTier NextTier(SonarRangeTier current)
        {
            return current switch
            {
                SonarRangeTier.TacticalShort => SonarRangeTier.CruiseMedium,
                SonarRangeTier.CruiseMedium => SonarRangeTier.DeepLong,
                _ => SonarRangeTier.TacticalShort
            };
        }

        public static int ComputeGridDepth(float activeRange)
        {
            float clampedRange = Math.Max(0f, activeRange);
            int depth = (int)MathF.Ceiling(clampedRange / 2000f) + 2;
            return Math.Clamp(depth, 7, 26);
        }

        public static float ComputeAdaptiveLineStep(float baseStep, float activeRange, float vanillaBaseRange)
        {
            if (baseStep <= 0f || activeRange <= vanillaBaseRange || vanillaBaseRange <= 1f)
            {
                return baseStep;
            }

            float ratio = activeRange / vanillaBaseRange;
            float stepScale = Math.Clamp(MathF.Pow(ratio, 0.85f), 1.0f, 3.2f);
            return baseStep * stepScale;
        }

        public static float ComputeBlipScaleFactor(float activeRange, float vanillaBaseRange)
        {
            if (activeRange <= vanillaBaseRange || activeRange <= 1f || vanillaBaseRange <= 1f)
            {
                return 1.0f;
            }

            float invRatio = vanillaBaseRange / activeRange;
            return Math.Clamp(MathF.Pow(invRatio, 0.45f), 0.50f, 1.0f);
        }

        public static float ComputeAcousticNoiseMultiplier(SonarRangeTier tier)
        {
            return tier switch
            {
                SonarRangeTier.TacticalShort => 1.00f,
                SonarRangeTier.CruiseMedium => 1.15f,
                SonarRangeTier.DeepLong => 1.35f,
                _ => 1.00f
            };
        }

        public static float PixelsToMeters(float pixels) => Math.Max(0f, pixels) / PixelsPerMeter;
    }
}
