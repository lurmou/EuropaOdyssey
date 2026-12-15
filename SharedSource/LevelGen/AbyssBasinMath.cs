using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace EuropaOdyssey.LevelGen
{
    public readonly struct AbyssBasinInfo
    {
        public readonly Rectangle Bounds;
        public readonly Point Center;
        public readonly int HalfWidth;
        public readonly bool IsActive;

        public AbyssBasinInfo(Rectangle bounds, Point center, int halfWidth, bool isActive)
        {
            Bounds = bounds;
            Center = center;
            HalfWidth = halfWidth;
            IsActive = isActive;
        }

        public static AbyssBasinInfo Empty => new(Rectangle.Empty, Point.Zero, 0, false);
    }

    /// <summary>
    /// Deterministic FNV-1a seed math and smooth seafloor carving for the Open Abyss Boss Basin.
    /// Zero Barotrauma.Rand consumption so Client and Server remain 100% deterministic.
    /// </summary>
    public static class AbyssBasinMath
    {
        public const int MinAbyssWidth = 24000;
        public const int MinAbyssHeight = 10000;
        public const int MinBasinWidth = 14000;
        public const int MaxBasinWidth = 32000;
        public const int MinBasinHeight = 8000;
        public const int MaxBasinHeight = 18000;
        public const int HorizontalGridSnap = 2000;

        public static float ComputeDeterministicHash01(string? seed, string salt)
        {
            unchecked
            {
                const ulong offsetBasis = 14695981039346656037UL;
                const ulong fnvPrime = 1099511628211UL;

                ulong hash = offsetBasis;
                string s = seed ?? string.Empty;
                for (int i = 0; i < s.Length; i++)
                {
                    hash ^= s[i];
                    hash *= fnvPrime;
                }

                hash ^= 0xFFUL;
                hash *= fnvPrime;

                for (int i = 0; i < salt.Length; i++)
                {
                    hash ^= salt[i];
                    hash *= fnvPrime;
                }

                uint upper = (uint)(hash >> 40); // 24 bits of entropy
                return Math.Clamp(upper / 16777215f, 0f, 1f);
            }
        }

        public static int ComputeBasinCenterX(string? seed, int leftX, int width)
        {
            if (width <= 0) { return leftX; }
            float t = ComputeDeterministicHash01(seed, "AbyssBasinX");
            float frac = 0.30f + t * 0.40f;
            int raw = leftX + (int)MathF.Round(width * frac);
            int snapped = (int)MathF.Round(raw / (float)HorizontalGridSnap) * HorizontalGridSnap;
            return Math.Clamp(snapped, leftX + width / 5, leftX + (width * 4) / 5);
        }

        public static AbyssBasinInfo ComputeBasinBounds(string? seed, Rectangle abyssArea)
        {
            if (abyssArea.Width < MinAbyssWidth || abyssArea.Height < MinAbyssHeight)
            {
                return AbyssBasinInfo.Empty;
            }

            int basinWidth = Math.Clamp((int)MathF.Round(abyssArea.Width * 0.24f), MinBasinWidth, MaxBasinWidth);
            int maxAllowedWidth = Math.Max(4000, abyssArea.Width - 6000);
            basinWidth = Math.Min(basinWidth, maxAllowedWidth);

            int basinHeight = Math.Clamp((int)MathF.Round(abyssArea.Height * 0.55f), MinBasinHeight, MaxBasinHeight);
            int maxAllowedHeight = Math.Max(3000, abyssArea.Height - 2000);
            basinHeight = Math.Min(basinHeight, maxAllowedHeight);

            if (basinWidth < 8000 || basinHeight < 4000)
            {
                return AbyssBasinInfo.Empty;
            }

            int centerX = ComputeBasinCenterX(seed, abyssArea.X, abyssArea.Width);
            int halfW = basinWidth / 2;
            int left = Math.Clamp(centerX - halfW, abyssArea.X + 2000, abyssArea.Right - basinWidth - 2000);
            centerX = left + halfW;

            float yHash = ComputeDeterministicHash01(seed, "AbyssBasinY");
            int ySlack = Math.Max(0, abyssArea.Height - basinHeight - 2000);
            int top = abyssArea.Y + 1000 + (int)MathF.Round(ySlack * (0.25f + 0.50f * yHash));
            top = Math.Clamp(top, abyssArea.Y + 500, abyssArea.Bottom - basinHeight - 500);

            var bounds = new Rectangle(left, top, basinWidth, basinHeight);
            var center = new Point(centerX, top + basinHeight / 2);
            return new AbyssBasinInfo(bounds, center, halfW, isActive: true);
        }

        /// <summary>
        /// Smoothly depresses seafloor peaks inside [centerX - halfWidth, centerX + halfWidth]
        /// toward targetFloorY (bottomPos + 1500) using a cosine bell so Barotrauma's seafloor
        /// mesh has a wide open floor rather than spiky ridges blocking the arena.
        /// Returns the recomputed maximum Y coordinate (SeaFloorTopPos).
        /// </summary>
        public static int CarveSeaFloorBasin(IList<Point> bottomPositions, int centerX, int halfWidth, int bottomPos)
        {
            if (bottomPositions == null || bottomPositions.Count == 0)
            {
                return bottomPos;
            }

            int targetFloorY = bottomPos + 1500;
            int maxTopY = int.MinValue;
            float hw = Math.Max(1000, halfWidth);

            for (int i = 0; i < bottomPositions.Count; i++)
            {
                Point p = bottomPositions[i];
                if (halfWidth > 0)
                {
                    float dist = Math.Abs(p.X - centerX);
                    if (dist < hw)
                    {
                        float normalized = dist / hw; // 0 at center, 1 at edge
                        float weight = 0.5f * (1f + MathF.Cos(MathF.PI * normalized));
                        int depressedY = (int)MathF.Round(MathHelper.Lerp(p.Y, targetFloorY, weight));
                        if (depressedY < p.Y)
                        {
                            p = new Point(p.X, depressedY);
                            bottomPositions[i] = p;
                        }
                    }
                }

                if (p.Y > maxTopY)
                {
                    maxTopY = p.Y;
                }
            }

            return maxTopY == int.MinValue ? bottomPos : maxTopY;
        }
    }
}
