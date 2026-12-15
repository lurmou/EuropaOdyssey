using System;
using System.Collections.Generic;
using Barotrauma;
using EuropaOdyssey.LevelGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace EuropaOdyssey.Rendering
{
    /// <summary>
    /// Client-only spatial chunking cache (16,000x16,000) for LevelRenderer walls.
    /// Partitions wall, edge, and inner triangle lists into per-chunk VertexBuffers
    /// and culls invisible chunks against Camera.WorldView each frame with zero heap allocations.
    /// </summary>
    public sealed class ChunkedWallCache : IDisposable
    {
        private readonly record struct ChunkKey(int ChunkX, int ChunkY, Texture2D WallTexture, Texture2D EdgeTexture);

        private sealed class ChunkBuilder
        {
            public readonly Texture2D WallTexture;
            public readonly Texture2D EdgeTexture;
            public WallChunkMath.WallChunkBounds Bounds;
            public readonly List<VertexPositionColorTexture> WallVertices = new();
            public readonly List<VertexPositionColorTexture> EdgeVertices = new();
            public readonly List<VertexPositionColor> InnerVertices = new();

            public ChunkBuilder(Texture2D wallTexture, Texture2D edgeTexture)
            {
                WallTexture = wallTexture;
                EdgeTexture = edgeTexture;
            }
        }

        private sealed class WallChunkGpu : IDisposable
        {
            public readonly WallChunkMath.WallChunkBounds Bounds;
            public readonly Texture2D WallTexture;
            public readonly Texture2D EdgeTexture;
            public readonly VertexBuffer? WallInnerBuffer;
            public readonly int InnerPrimCount;
            public readonly VertexBuffer? WallBuffer;
            public readonly int WallPrimCount;
            public readonly VertexBuffer? WallEdgeBuffer;
            public readonly int EdgePrimCount;
            public readonly int TotalTriangles;

            public WallChunkGpu(GraphicsDevice graphicsDevice, ChunkBuilder builder)
            {
                Bounds = builder.Bounds;
                WallTexture = builder.WallTexture;
                EdgeTexture = builder.EdgeTexture;

                if (builder.InnerVertices.Count >= 3)
                {
                    var arr = builder.InnerVertices.ToArray();
                    WallInnerBuffer = new VertexBuffer(graphicsDevice, VertexPositionColor.VertexDeclaration, arr.Length, BufferUsage.WriteOnly);
                    WallInnerBuffer.SetData(arr);
                    InnerPrimCount = arr.Length / 3;
                }

                if (builder.WallVertices.Count >= 3)
                {
                    var arr = builder.WallVertices.ToArray();
                    WallBuffer = new VertexBuffer(graphicsDevice, VertexPositionColorTexture.VertexDeclaration, arr.Length, BufferUsage.WriteOnly);
                    WallBuffer.SetData(arr);
                    WallPrimCount = arr.Length / 3;
                }

                if (builder.EdgeVertices.Count >= 3)
                {
                    var arr = builder.EdgeVertices.ToArray();
                    WallEdgeBuffer = new VertexBuffer(graphicsDevice, VertexPositionColorTexture.VertexDeclaration, arr.Length, BufferUsage.WriteOnly);
                    WallEdgeBuffer.SetData(arr);
                    EdgePrimCount = arr.Length / 3;
                }

                TotalTriangles = InnerPrimCount + WallPrimCount + EdgePrimCount;
            }

            public void Dispose()
            {
                WallInnerBuffer?.Dispose();
                WallBuffer?.Dispose();
                WallEdgeBuffer?.Dispose();
            }
        }

        private readonly Dictionary<ChunkKey, ChunkBuilder> _builders = new();
        private WallChunkGpu[] _chunks = Array.Empty<WallChunkGpu>();
        private int _totalTriangles;
        private bool _gpuDirty;
        private bool _disposed;

        public bool HasData => _builders.Count > 0 || _chunks.Length > 0;

        public void AddVertices(
            VertexPositionColorTexture[]? wallVertices,
            VertexPositionColorTexture[]? wallEdgeVertices,
            VertexPositionColor[]? wallInnerVertices,
            Texture2D wallTexture,
            Texture2D edgeTexture)
        {
            if (_disposed) { return; }

            if (wallVertices != null)
            {
                int triEnd = wallVertices.Length - (wallVertices.Length % 3);
                for (int i = 0; i < triEnd; i += 3)
                {
                    var v0 = wallVertices[i];
                    var v1 = wallVertices[i + 1];
                    var v2 = wallVertices[i + 2];
                    var p0 = new Vector2(v0.Position.X, v0.Position.Y);
                    var p1 = new Vector2(v1.Position.X, v1.Position.Y);
                    var p2 = new Vector2(v2.Position.X, v2.Position.Y);
                    var builder = GetOrCreateBuilder(p0, p1, p2, wallTexture, edgeTexture);
                    builder.Bounds.ExpandTriangle(p0, p1, p2);
                    builder.WallVertices.Add(v0);
                    builder.WallVertices.Add(v1);
                    builder.WallVertices.Add(v2);
                }
            }

            if (wallEdgeVertices != null)
            {
                int triEnd = wallEdgeVertices.Length - (wallEdgeVertices.Length % 3);
                for (int i = 0; i < triEnd; i += 3)
                {
                    var v0 = wallEdgeVertices[i];
                    var v1 = wallEdgeVertices[i + 1];
                    var v2 = wallEdgeVertices[i + 2];
                    var p0 = new Vector2(v0.Position.X, v0.Position.Y);
                    var p1 = new Vector2(v1.Position.X, v1.Position.Y);
                    var p2 = new Vector2(v2.Position.X, v2.Position.Y);
                    var builder = GetOrCreateBuilder(p0, p1, p2, wallTexture, edgeTexture);
                    builder.Bounds.ExpandTriangle(p0, p1, p2);
                    builder.EdgeVertices.Add(v0);
                    builder.EdgeVertices.Add(v1);
                    builder.EdgeVertices.Add(v2);
                }
            }

            if (wallInnerVertices != null)
            {
                int triEnd = wallInnerVertices.Length - (wallInnerVertices.Length % 3);
                for (int i = 0; i < triEnd; i += 3)
                {
                    var v0 = wallInnerVertices[i];
                    var v1 = wallInnerVertices[i + 1];
                    var v2 = wallInnerVertices[i + 2];
                    var p0 = new Vector2(v0.Position.X, v0.Position.Y);
                    var p1 = new Vector2(v1.Position.X, v1.Position.Y);
                    var p2 = new Vector2(v2.Position.X, v2.Position.Y);
                    var builder = GetOrCreateBuilder(p0, p1, p2, wallTexture, edgeTexture);
                    builder.Bounds.ExpandTriangle(p0, p1, p2);
                    builder.InnerVertices.Add(v0);
                    builder.InnerVertices.Add(v1);
                    builder.InnerVertices.Add(v2);
                }
            }

            _gpuDirty = true;
        }

        public void RenderVisibleChunks(
            GraphicsDevice graphicsDevice,
            Camera cam,
            BasicEffect innerEffect,
            BasicEffect centerEffect,
            BasicEffect edgeEffect)
        {
            if (_disposed) { return; }

            if (_gpuDirty)
            {
                RebuildGpuBuffers(graphicsDevice);
            }

            Rectangle worldView = cam.WorldView;
            int visibleChunks = 0;
            int visibleTriangles = 0;

            for (int i = 0; i < _chunks.Length; i++)
            {
                WallChunkGpu chunk = _chunks[i];
                if (!chunk.Bounds.IntersectsCameraWorldView(worldView))
                {
                    continue;
                }

                visibleChunks++;
                visibleTriangles += chunk.TotalTriangles;

                if (chunk.WallInnerBuffer != null && chunk.InnerPrimCount > 0)
                {
                    innerEffect.CurrentTechnique.Passes[0].Apply();
                    graphicsDevice.SetVertexBuffer(chunk.WallInnerBuffer);
                    graphicsDevice.DrawPrimitives(PrimitiveType.TriangleList, 0, chunk.InnerPrimCount);
                }

                if (chunk.WallBuffer != null && chunk.WallPrimCount > 0)
                {
                    centerEffect.Texture = chunk.WallTexture;
                    centerEffect.CurrentTechnique.Passes[0].Apply();
                    graphicsDevice.SetVertexBuffer(chunk.WallBuffer);
                    graphicsDevice.DrawPrimitives(PrimitiveType.TriangleList, 0, chunk.WallPrimCount);
                }

                if (chunk.WallEdgeBuffer != null && chunk.EdgePrimCount > 0)
                {
                    edgeEffect.Texture = chunk.EdgeTexture;
                    edgeEffect.CurrentTechnique.Passes[0].Apply();
                    graphicsDevice.SetVertexBuffer(chunk.WallEdgeBuffer);
                    graphicsDevice.DrawPrimitives(PrimitiveType.TriangleList, 0, chunk.EdgePrimCount);
                }
            }

            WallRenderTelemetry.ChunkingActive = true;
            WallRenderTelemetry.TotalChunks = _chunks.Length;
            WallRenderTelemetry.VisibleChunks = visibleChunks;
            WallRenderTelemetry.TotalTriangles = _totalTriangles;
            WallRenderTelemetry.VisibleTriangles = visibleTriangles;
        }

        private ChunkBuilder GetOrCreateBuilder(
            Vector2 p0,
            Vector2 p1,
            Vector2 p2,
            Texture2D wallTexture,
            Texture2D edgeTexture)
        {
            var (cx, cy) = WallChunkMath.GetTriangleChunk(p0, p1, p2);
            var key = new ChunkKey(cx, cy, wallTexture, edgeTexture);
            if (!_builders.TryGetValue(key, out var builder))
            {
                builder = new ChunkBuilder(wallTexture, edgeTexture);
                _builders.Add(key, builder);
            }
            return builder;
        }

        private void RebuildGpuBuffers(GraphicsDevice graphicsDevice)
        {
            DisposeGpuChunks();

            var built = new WallChunkGpu[_builders.Count];
            int idx = 0;
            int totalTris = 0;
            foreach (var builder in _builders.Values)
            {
                var gpu = new WallChunkGpu(graphicsDevice, builder);
                built[idx++] = gpu;
                totalTris += gpu.TotalTriangles;
            }

            _chunks = built;
            _totalTriangles = totalTris;
            _gpuDirty = false;
        }

        private void DisposeGpuChunks()
        {
            for (int i = 0; i < _chunks.Length; i++)
            {
                _chunks[i].Dispose();
            }
            _chunks = Array.Empty<WallChunkGpu>();
            _totalTriangles = 0;
        }

        public void Dispose()
        {
            if (_disposed) { return; }
            _disposed = true;
            DisposeGpuChunks();
            _builders.Clear();

            WallRenderTelemetry.ChunkingActive = false;
            WallRenderTelemetry.TotalChunks = 0;
            WallRenderTelemetry.VisibleChunks = 0;
            WallRenderTelemetry.TotalTriangles = 0;
            WallRenderTelemetry.VisibleTriangles = 0;
        }
    }
}
