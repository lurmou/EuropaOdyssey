using System;
using Microsoft.Xna.Framework;

namespace EuropaOdyssey.Sensors
{
    /// <summary>
    /// Pure optical zoom, lookahead offset, and world-space rangefinder/bearing math
    /// for periscopes and fixed turret optics. Zero Client-only references.
    /// </summary>
    public static class PeriscopeZoomMath
    {
        public const float MinOpticalZoom = 0.45f;
        public const float MaxOpticalZoom = 1.40f;
        public const float DefaultOpticalZoom = 1.00f;
        public const float ScrollStepPerNotch = 0.08f;
        public const float MaxScoutOffsetMultiplier = 1.85f;

        public static float ApplyScrollDelta(float currentTargetZoom, int scrollWheelSpeed)
        {
            if (scrollWheelSpeed == 0)
            {
                return Math.Clamp(currentTargetZoom, MinOpticalZoom, MaxOpticalZoom);
            }

            float notches = Math.Clamp(scrollWheelSpeed / 120f, -3f, 3f);
            float next = currentTargetZoom + notches * ScrollStepPerNotch;
            return Math.Clamp(next, MinOpticalZoom, MaxOpticalZoom);
        }

        public static float SmoothApproach(float current, float target, float deltaTime, float responseRate = 10f)
        {
            if (deltaTime <= 0f) { return current; }
            float alpha = 1f - MathF.Exp(-Math.Max(0.1f, responseRate) * deltaTime);
            return current + (target - current) * Math.Clamp(alpha, 0f, 1f);
        }

        /// <summary>
        /// Boosts turret/periscope pan lookahead slightly when zoomed out for wide-area scouting.
        /// </summary>
        public static float ComputeScoutOffsetMultiplier(float opticalZoom)
        {
            float clamped = Math.Clamp(opticalZoom, MinOpticalZoom, MaxOpticalZoom);
            if (clamped >= DefaultOpticalZoom)
            {
                return 1.0f;
            }

            float t = (DefaultOpticalZoom - clamped) / (DefaultOpticalZoom - MinOpticalZoom);
            return 1.0f + Math.Clamp(t, 0f, 1f) * (MaxScoutOffsetMultiplier - 1.0f);
        }

        /// <summary>
        /// Computes distance in meters and Barotrauma world bearing in degrees [0, 360),
        /// where 0° = Up/North (+Y), 90° = Right/East (+X), 180° = Down/South (-Y), 270° = Left/West (-X).
        /// </summary>
        public static (float Meters, float BearingDeg) ComputeRangeAndBearing(Vector2 originWorld, Vector2 targetWorld)
        {
            Vector2 delta = targetWorld - originWorld;
            float meters = delta.Length() / SonarTierMath.PixelsPerMeter;
            if (delta.LengthSquared() < 1e-4f)
            {
                return (0f, 0f);
            }

            float angleRad = MathF.Atan2(delta.X, delta.Y);
            float deg = angleRad * (180f / MathF.PI);
            if (deg < 0f)
            {
                deg += 360f;
            }
            else if (deg >= 360f)
            {
                deg -= 360f;
            }
            return (meters, deg);
        }
    }
}
