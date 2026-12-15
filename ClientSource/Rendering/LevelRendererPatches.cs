using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Barotrauma;
using EuropaOdyssey.Config;
using EuropaOdyssey.LevelGen;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace EuropaOdyssey.Rendering
{
    /// <summary>
    /// Client-only Harmony patches on Barotrauma.LevelRenderer for 16,000x16,000
    /// spatial chunking and camera-frustum culling of level walls.
    /// </summary>
    public static class LevelRendererPatches
    {
        private static readonly ConditionalWeakTable<LevelRenderer, ChunkedWallCache> Caches = new();

        private static readonly FieldInfo? WallEdgeEffectField = AccessTools.Field(typeof(LevelRenderer), "wallEdgeEffect");
        private static readonly FieldInfo? WallCenterEffectField = AccessTools.Field(typeof(LevelRenderer), "wallCenterEffect");
        private static readonly FieldInfo? WallInnerEffectField = AccessTools.Field(typeof(LevelRenderer), "wallInnerEffect");
        private static readonly FieldInfo? CullNoneField = AccessTools.Field(typeof(LevelRenderer), "cullNone");
        private static readonly FieldInfo? LevelField = AccessTools.Field(typeof(LevelRenderer), "level");

        public static void Apply(Harmony harmony)
        {
            var setVertices = AccessTools.Method(
                typeof(LevelRenderer),
                nameof(LevelRenderer.SetVertices),
                new[]
                {
                    typeof(VertexPositionColorTexture[]),
                    typeof(VertexPositionColorTexture[]),
                    typeof(VertexPositionColor[]),
                    typeof(Texture2D),
                    typeof(Texture2D)
                });
            if (setVertices != null)
            {
                harmony.Patch(
                    setVertices,
                    prefix: new HarmonyMethod(typeof(LevelRendererPatches), nameof(OnSetVerticesPrefix)));
            }

            var renderWalls = AccessTools.Method(
                typeof(LevelRenderer),
                nameof(LevelRenderer.RenderWalls),
                new[] { typeof(GraphicsDevice), typeof(Camera) });
            if (renderWalls != null)
            {
                harmony.Patch(
                    renderWalls,
                    prefix: new HarmonyMethod(typeof(LevelRendererPatches), nameof(OnRenderWallsPrefix)));
            }

            var dispose = AccessTools.Method(typeof(LevelRenderer), nameof(LevelRenderer.Dispose), Type.EmptyTypes);
            if (dispose != null)
            {
                harmony.Patch(
                    dispose,
                    prefix: new HarmonyMethod(typeof(LevelRendererPatches), nameof(OnDisposePrefix)));
            }
        }

        public static bool OnSetVerticesPrefix(
            LevelRenderer __instance,
            VertexPositionColorTexture[] wallVertices,
            VertexPositionColorTexture[] wallEdgeVertices,
            VertexPositionColor[] wallInnerVertices,
            Texture2D wallTexture,
            Texture2D edgeTexture)
        {
            if (!EoSettings.EnableBigSectors || !EoSettings.EnableWallChunking)
            {
                return true;
            }

            var cache = Caches.GetOrCreateValue(__instance);
            cache.AddVertices(wallVertices, wallEdgeVertices, wallInnerVertices, wallTexture, edgeTexture);
            return false;
        }

        public static bool OnRenderWallsPrefix(LevelRenderer __instance, GraphicsDevice graphicsDevice, Camera cam)
        {
            if (!Caches.TryGetValue(__instance, out var cache) || !cache.HasData)
            {
                WallRenderTelemetry.ChunkingActive = false;
                return true;
            }

            if (LevelField?.GetValue(__instance) is not Level level ||
                WallCenterEffectField?.GetValue(null) is not BasicEffect wallCenterEffect ||
                WallEdgeEffectField?.GetValue(null) is not BasicEffect wallEdgeEffect ||
                WallInnerEffectField?.GetValue(null) is not BasicEffect wallInnerEffect ||
                CullNoneField?.GetValue(__instance) is not RasterizerState cullNone)
            {
                return true;
            }

            RasterizerState previousRasterizer = graphicsDevice.RasterizerState;
            Matrix matrix = cam.ShaderTransform * Matrix.CreateOrthographic(GameMain.GraphicsWidth, GameMain.GraphicsHeight, -1f, 100f) * 0.5f;
            graphicsDevice.SamplerStates[0] = SamplerState.LinearWrap;
            graphicsDevice.RasterizerState = cullNone;

            // Destructible ExtraWalls (exact vanilla parity)
            for (int i = 0; i < 2; i++)
            {
                List<LevelWall> list = i == 0 ? level.ExtraWalls : level.UnsyncedExtraWalls;
                foreach (LevelWall item in list)
                {
                    if (item is DestructibleLevelWall { Destroyed: false } destructibleWall && item.IsVisible(cam.WorldView))
                    {
                        wallCenterEffect.Texture = level.GenerationParams.DestructibleWallSprite?.Texture ?? level.GenerationParams.WallSprite.Texture;
                        wallCenterEffect.World = item.GetTransform() * matrix;
                        wallCenterEffect.Alpha = item.Alpha;
                        wallCenterEffect.CurrentTechnique.Passes[0].Apply();
                        graphicsDevice.SetVertexBuffer(item.WallBuffer);
                        graphicsDevice.DrawPrimitives(PrimitiveType.TriangleList, 0, (int)Math.Floor(item.WallBuffer.VertexCount / 3f));

                        if (destructibleWall.Damage > 0f)
                        {
                            wallCenterEffect.Texture = level.GenerationParams.WallSpriteDestroyed.Texture;
                            wallCenterEffect.Alpha = MathHelper.Lerp(0.2f, 1f, destructibleWall.Damage / destructibleWall.MaxHealth) * item.Alpha;
                            wallCenterEffect.CurrentTechnique.Passes[0].Apply();
                            graphicsDevice.DrawPrimitives(PrimitiveType.TriangleList, 0, (int)Math.Floor(item.WallEdgeBuffer.VertexCount / 3f));
                        }

                        wallEdgeEffect.Texture = level.GenerationParams.DestructibleWallEdgeSprite?.Texture ?? level.GenerationParams.WallEdgeSprite.Texture;
                        wallEdgeEffect.World = item.GetTransform() * matrix;
                        wallEdgeEffect.Alpha = item.Alpha;
                        wallEdgeEffect.CurrentTechnique.Passes[0].Apply();
                        graphicsDevice.SetVertexBuffer(item.WallEdgeBuffer);
                        graphicsDevice.DrawPrimitives(PrimitiveType.TriangleList, 0, (int)Math.Floor(item.WallEdgeBuffer.VertexCount / 3f));
                    }
                }
            }

            wallEdgeEffect.Alpha = 1f;
            wallInnerEffect.Alpha = 1f;
            wallCenterEffect.Alpha = 1f;
            wallEdgeEffect.World = matrix;
            wallInnerEffect.World = matrix;
            wallCenterEffect.World = matrix;

            cache.RenderVisibleChunks(graphicsDevice, cam, wallInnerEffect, wallCenterEffect, wallEdgeEffect);

            wallCenterEffect.Texture = level.GenerationParams.WallSprite.Texture;
            wallEdgeEffect.Texture = level.GenerationParams.WallEdgeSprite.Texture;

            // Non-destructible ExtraWalls (exact vanilla parity)
            for (int j = 0; j < 2; j++)
            {
                List<LevelWall> list2 = j == 0 ? level.ExtraWalls : level.UnsyncedExtraWalls;
                foreach (LevelWall item2 in list2)
                {
                    if (item2 is not DestructibleLevelWall && item2.IsVisible(cam.WorldView))
                    {
                        wallCenterEffect.World = item2.GetTransform() * matrix;
                        wallCenterEffect.Alpha = item2.Alpha;
                        wallCenterEffect.CurrentTechnique.Passes[0].Apply();
                        graphicsDevice.SetVertexBuffer(item2.WallBuffer);
                        graphicsDevice.DrawPrimitives(PrimitiveType.TriangleList, 0, (int)Math.Floor(item2.WallBuffer.VertexCount / 3f));

                        wallEdgeEffect.World = item2.GetTransform() * matrix;
                        wallEdgeEffect.Alpha = item2.Alpha;
                        wallEdgeEffect.CurrentTechnique.Passes[0].Apply();
                        graphicsDevice.SetVertexBuffer(item2.WallEdgeBuffer);
                        graphicsDevice.DrawPrimitives(PrimitiveType.TriangleList, 0, (int)Math.Floor(item2.WallEdgeBuffer.VertexCount / 3f));
                    }
                }
            }

            graphicsDevice.RasterizerState = previousRasterizer;
            return false;
        }

        public static void OnDisposePrefix(LevelRenderer __instance)
        {
            if (Caches.TryGetValue(__instance, out var cache))
            {
                cache.Dispose();
                Caches.Remove(__instance);
            }
        }
    }
}
