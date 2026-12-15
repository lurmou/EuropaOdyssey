using System;
using Microsoft.Xna.Framework;

namespace EuropaOdyssey.LevelGen
{
    /// <summary>
    /// Pure deterministic math for big-sector level scaling and depth mapping.
    /// </summary>
    public static class SectorScaleMath
    {
        public const int GridSize = 2000;
        public const int MinSectorWidth = 20000;
        public const int MaxSectorWidth = 260000;
        public const int MaxSectorHeight = 140000;

        public static int RoundToGrid(int value)
        {
            if (value <= 0) { return GridSize; }
            int rounded = (int)MathF.Round((float)value / GridSize) * GridSize;
            return Math.Max(GridSize, rounded);
        }

        /// <summary>
        /// Scales a navigable level's size by scaleMult [1.0, 3.0] while clamping
        /// width to 260,000 px and height to 140,000 px on the 2,000 px Voronoi grid.
        /// Height scales at half the marginal rate of width to keep vertical abyss diving balanced.
        /// </summary>
        public static Point ComputeScaledSize(Point originalSize, float scaleMult)
        {
            float clampedMult = Math.Clamp(scaleMult, 1.0f, 3.0f);
            if (clampedMult <= 1.001f)
            {
                return originalSize;
            }

            int rawWidth = (int)MathF.Round(originalSize.X * clampedMult);
            int clampedWidth = Math.Clamp(rawWidth, Math.Max(originalSize.X, MinSectorWidth), MaxSectorWidth);
            int width = RoundToGrid(clampedWidth);

            float heightMult = 1.0f + (clampedMult - 1.0f) * 0.5f;
            int rawHeight = (int)MathF.Round(originalSize.Y * heightMult);
            int clampedHeight = Math.Clamp(rawHeight, originalSize.Y, MaxSectorHeight);
            int height = RoundToGrid(clampedHeight);

            return new Point(width, height);
        }

        /// <summary>
        /// Maps a world Y coordinate inside a vertically scaled sector back into the
        /// GenerationParams.Height coordinate space so GetRealWorldDepth preserves
        /// expected InitialDepth at the top and biome seafloor depth at the bottom.
        /// </summary>
        public static float MapWorldYForDepth(float worldPositionY, int actualLevelHeight, int paramsHeight)
        {
            if (actualLevelHeight <= 0 || paramsHeight <= 0 || actualLevelHeight == paramsHeight)
            {
                return worldPositionY;
            }
            return worldPositionY * ((float)paramsHeight / actualLevelHeight);
        }
    }
}
