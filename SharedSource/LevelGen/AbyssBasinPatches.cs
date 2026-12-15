using System;
using System.Collections.Generic;
using System.Reflection;
using Barotrauma;
using EuropaOdyssey.Config;
using EuropaOdyssey.Core;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Voronoi2;

namespace EuropaOdyssey.LevelGen
{
    public static class AbyssBasinContext
    {
        public static AbyssBasinInfo Current { get; internal set; } = AbyssBasinInfo.Empty;

        public static void Reset()
        {
            Current = AbyssBasinInfo.Empty;
        }
    }

    /// <summary>
    /// Shared Client+Server patches carving a deterministic open seafloor arena basin
    /// inside large abyss zones using an AbyssIsland sentinel and FNV-1a seed math
    /// without ever consuming Barotrauma.Rand.
    /// </summary>
    public static class AbyssBasinPatches
    {
        private static readonly FieldInfo? BottomPositionsField =
            AccessTools.Field(typeof(Level), "bottomPositions");

        private static readonly MethodInfo? SeaFloorTopPosSetter =
            AccessTools.PropertySetter(typeof(Level), nameof(Level.SeaFloorTopPos));

        [ThreadStatic]
        private static Level.AbyssIsland? _activeSentinel;

        public static void Apply(Harmony harmony)
        {
            var seaFloorMethod = AccessTools.Method(typeof(Level), "GenerateSeaFloorPositions");
            if (seaFloorMethod != null)
            {
                harmony.Patch(
                    seaFloorMethod,
                    postfix: new HarmonyMethod(typeof(AbyssBasinPatches), nameof(GenerateSeaFloorPositionsPostfix)));
            }
            else
            {
                EoLog.Warn("[EuropaOdyssey] AbyssBasinPatches: Level.GenerateSeaFloorPositions not found.");
            }

            var abyssAreaMethod = AccessTools.Method(typeof(Level), "GenerateAbyssArea");
            if (abyssAreaMethod != null)
            {
                harmony.Patch(
                    abyssAreaMethod,
                    postfix: new HarmonyMethod(typeof(AbyssBasinPatches), nameof(GenerateAbyssAreaPostfix)));
            }
            else
            {
                EoLog.Warn("[EuropaOdyssey] AbyssBasinPatches: Level.GenerateAbyssArea not found.");
            }

            var abyssGeometryMethod = AccessTools.Method(typeof(Level), "GenerateAbyssGeometry");
            if (abyssGeometryMethod != null)
            {
                harmony.Patch(
                    abyssGeometryMethod,
                    prefix: new HarmonyMethod(typeof(AbyssBasinPatches), nameof(GenerateAbyssGeometryPrefix)),
                    finalizer: new HarmonyMethod(typeof(AbyssBasinPatches), nameof(GenerateAbyssGeometryFinalizer)));
            }
            else
            {
                EoLog.Warn("[EuropaOdyssey] AbyssBasinPatches: Level.GenerateAbyssGeometry not found.");
            }

            var abyssPositionsMethod = AccessTools.Method(typeof(Level), "GenerateAbyssPositions");
            if (abyssPositionsMethod != null)
            {
                harmony.Patch(
                    abyssPositionsMethod,
                    postfix: new HarmonyMethod(typeof(AbyssBasinPatches), nameof(GenerateAbyssPositionsPostfix)));
            }
            else
            {
                EoLog.Warn("[EuropaOdyssey] AbyssBasinPatches: Level.GenerateAbyssPositions not found.");
            }
        }

        private static bool ShouldApplyBasin(Level? level)
        {
            return level != null &&
                   EoSettings.EnableBigSectors &&
                   EoSettings.EnableAbyssBossBasin &&
                   level.Type == LevelData.LevelType.LocationConnection;
        }

        private static void GenerateSeaFloorPositionsPostfix(Level __instance)
        {
            if (!ShouldApplyBasin(__instance) || BottomPositionsField == null)
            {
                return;
            }

            if (__instance.Size.X < AbyssBasinMath.MinAbyssWidth)
            {
                return;
            }

            if (BottomPositionsField.GetValue(__instance) is not List<Point> bottomPositions || bottomPositions.Count == 0)
            {
                return;
            }

            int centerX = AbyssBasinMath.ComputeBasinCenterX(__instance.Seed, 0, __instance.Size.X);
            int basinWidth = Math.Clamp((int)MathF.Round(__instance.Size.X * 0.24f), AbyssBasinMath.MinBasinWidth, AbyssBasinMath.MaxBasinWidth);
            int halfW = basinWidth / 2;

            int newTopPos = AbyssBasinMath.CarveSeaFloorBasin(bottomPositions, centerX, halfW, __instance.BottomPos);
            SeaFloorTopPosSetter?.Invoke(__instance, new object[] { newTopPos });
        }

        private static void GenerateAbyssAreaPostfix(Level __instance)
        {
            if (!ShouldApplyBasin(__instance))
            {
                AbyssBasinContext.Reset();
                return;
            }

            AbyssBasinInfo info = AbyssBasinMath.ComputeBasinBounds(__instance.Seed, __instance.AbyssArea);
            AbyssBasinContext.Current = info;

            if (info.IsActive && EoSettings.VerbosePerfLog)
            {
                EoLog.Info($"[EuropaOdyssey] Abyss Boss Basin reserved: Center=({info.Center.X},{info.Center.Y}), Size={info.Bounds.Width}x{info.Bounds.Height}");
            }
        }

        private static void GenerateAbyssGeometryPrefix(Level __instance)
        {
            _activeSentinel = null;
            if (!ShouldApplyBasin(__instance))
            {
                return;
            }

            AbyssBasinInfo basin = AbyssBasinContext.Current;
            if (!basin.IsActive || __instance.AbyssIslands == null)
            {
                return;
            }

            _activeSentinel = new Level.AbyssIsland(basin.Bounds, new List<VoronoiCell>());
            __instance.AbyssIslands.Add(_activeSentinel);
        }

        private static void GenerateAbyssGeometryFinalizer(Level __instance, Exception? __exception)
        {
            if (_activeSentinel != null)
            {
                __instance?.AbyssIslands?.Remove(_activeSentinel);
                _activeSentinel = null;
            }
        }

        private static void GenerateAbyssPositionsPostfix(Level __instance)
        {
            if (!ShouldApplyBasin(__instance))
            {
                return;
            }

            AbyssBasinInfo basin = AbyssBasinContext.Current;
            if (!basin.IsActive || __instance.PositionsOfInterest == null)
            {
                return;
            }

            int flankOffset = Math.Max(2000, basin.HalfWidth / 2);
            Point[] candidates =
            {
                basin.Center,
                new Point(basin.Center.X - flankOffset, basin.Center.Y),
                new Point(basin.Center.X + flankOffset, basin.Center.Y)
            };

            foreach (Point pt in candidates)
            {
                Vector2 v = pt.ToVector2();
                if (__instance.IsPositionInsideWall(v))
                {
                    continue;
                }

                __instance.PositionsOfInterest.Add(
                    new Level.InterestingPosition(pt, Level.PositionType.Abyss, (Submarine?)null, isValid: true));
            }
        }
    }
}
