using System;
using Microsoft.Xna.Framework;

namespace EuropaOdyssey.LevelGen
{
    public static class WallRenderTelemetry
    {
        public static bool ChunkingActive { get; set; }
        public static int TotalChunks { get; set; }
        public static int VisibleChunks { get; set; }
        public static int TotalTriangles { get; set; }
        public static int VisibleTriangles { get; set; }
    }

    /// <summary>
    /// Spatial chunking and Camera.WorldView frustum math for 16,000x16,000 wall culling.
    /// Note: Barotrauma's Camera.WorldView defines Y as the TOP edge (maxY) and
    /// Y - Height as the BOTTOM edge (minY) in world coordinates.
    /// </summary>
    public static class WallChunkMath
    {
        public const float ChunkSize = 16000f;
        public const float FrustumPadding = 512f;

        public static (int ChunkX, int ChunkY) GetChunkCoords(float x, float y)
        {
            return ((int)MathF.Floor(x / ChunkSize), (int)MathF.Floor(y / ChunkSize));
        }

        public static (int ChunkX, int ChunkY) GetTriangleChunk(Vector2 v0, Vector2 v1, Vector2 v2)
        {
            float cx = (v0.X + v1.X + v2.X) * (1f / 3f);
            float cy = (v0.Y + v1.Y + v2.Y) * (1f / 3f);
            return GetChunkCoords(cx, cy);
        }

        public struct WallChunkBounds
        {
            public float MinX;
            public float MinY;
            public float MaxX;
            public float MaxY;
            public bool IsValid;

            public void Expand(float x, float y)
            {
                if (!IsValid)
                {
                    MinX = MaxX = x;
                    MinY = MaxY = y;
                    IsValid = true;
                    return;
                }

                if (x < MinX) { MinX = x; }
                if (x > MaxX) { MaxX = x; }
                if (y < MinY) { MinY = y; }
                if (y > MaxY) { MaxY = y; }
            }

            public void ExpandTriangle(Vector2 v0, Vector2 v1, Vector2 v2)
            {
                Expand(v0.X, v0.Y);
                Expand(v1.X, v1.Y);
                Expand(v2.X, v2.Y);
            }

            public readonly bool IntersectsCameraWorldView(Rectangle worldView, float padding = FrustumPadding)
            {
                if (!IsValid) { return false; }

                float viewLeft = worldView.X - padding;
                float viewRight = worldView.X + worldView.Width + padding;
                float viewTop = worldView.Y + padding;
                float viewBottom = worldView.Y - worldView.Height - padding;

                return MaxX >= viewLeft &&
                       MinX <= viewRight &&
                       MaxY >= viewBottom &&
                       MinY <= viewTop;
            }
        }
    }
}
