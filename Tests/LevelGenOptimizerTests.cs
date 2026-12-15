using System;
using System.Collections.Generic;
using System.Reflection;
using Barotrauma;
using EuropaOdyssey.LevelGen;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Voronoi2;
using Xunit;

namespace EuropaOdyssey.Tests
{
    public class LevelGenOptimizerTests
    {
        private static VoronoiCell MakeSquareCell(float cx, float cy, float halfSize)
        {
            var verts = new[]
            {
                new Vector2(cx - halfSize, cy - halfSize),
                new Vector2(cx + halfSize, cy - halfSize),
                new Vector2(cx + halfSize, cy + halfSize),
                new Vector2(cx - halfSize, cy + halfSize)
            };
            return new VoronoiCell(verts);
        }

        [Fact]
        public void HasOverlappingVoronoiCells_MatchesVanillaOnDisjointAndOverlappingCells()
        {
            var borders = new Rectangle(0, 0, 20000, 20000);

            var disjoint = new List<VoronoiCell>
            {
                MakeSquareCell(1000f, 1000f, 400f),
                MakeSquareCell(5000f, 5000f, 400f),
                MakeSquareCell(15000f, 12000f, 1200f)
            };
            Assert.False(LevelGenOptimizer.HasOverlappingVoronoiCells(disjoint, borders));
            Assert.False(LevelGenOptimizer.HasOverlappingVoronoiCellsVanilla(disjoint));

            var overlapping = new List<VoronoiCell>(disjoint)
            {
                // Large cell swallowing cell[1].Center (5000, 5000)
                MakeSquareCell(5200f, 5200f, 3500f)
            };
            Assert.True(LevelGenOptimizer.HasOverlappingVoronoiCells(overlapping, borders));
            Assert.True(LevelGenOptimizer.HasOverlappingVoronoiCellsVanilla(overlapping));
        }

        [Fact]
        public void MarkSolidEdgesFast_MatchesVanillaIsSolidFlags()
        {
            var cellA = MakeSquareCell(1000f, 1000f, 500f);
            var cellB = MakeSquareCell(2000f, 1000f, 500f);
            var removed = MakeSquareCell(3000f, 1000f, 500f);

            var sharedEdge = cellA.Edges[1];
            sharedEdge.Cell1 = cellA;
            sharedEdge.Cell2 = cellB;

            var outsideEdge = cellA.Edges[0];
            outsideEdge.Cell1 = cellA;
            outsideEdge.Cell2 = removed;

            var nullEdge = cellB.Edges[0];
            nullEdge.Cell1 = cellB;
            nullEdge.Cell2 = null;

            var activeCells = new List<VoronoiCell> { cellA, cellB };
            LevelGenOptimizer.MarkSolidEdgesFast(activeCells);

            Assert.False(sharedEdge.IsSolid);
            Assert.True(outsideEdge.IsSolid);
            Assert.True(nullEdge.IsSolid);
        }

        [Fact]
        public void LevelGenTranspiler_PatchesDedicatedServerLevelGenerateCleanly()
        {
            var innerGenerate = AccessTools.Method(
                typeof(Level),
                "Generate",
                new[] { typeof(bool), typeof(Location), typeof(Location) });
            Assert.NotNull(innerGenerate);

            var harmony = new Harmony("EuropaOdyssey.Tests.TranspilerCheck");
            try
            {
                LevelGenTranspiler.Apply(harmony);
                // On SERVER target, Site 1 (Voronoi overlap) and Site 2 (IsSolid) must both match and emit valid IL.
                Assert.Equal(2, LevelGenTelemetry.TranspilerSitesPatched);
            }
            finally
            {
                harmony.UnpatchSelf();
            }
        }
    }
}
