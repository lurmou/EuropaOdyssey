using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Barotrauma;
using EuropaOdyssey.Config;
using Microsoft.Xna.Framework;
using Voronoi2;

namespace EuropaOdyssey.LevelGen
{
    public static class LevelGenTelemetry
    {
        public static string LastSeed { get; set; } = string.Empty;
        public static Point LastOriginalSize { get; set; }
        public static Point LastScaledSize { get; set; }
        public static double LastTotalMs { get; set; }
        public static double LastOverlapCheckMs { get; set; }
        public static double LastSolidEdgeMs { get; set; }
        public static double LastCavePartitionMs { get; set; }
        public static int LastCellCount { get; set; }
        public static bool LastOptEnabled { get; set; }
        public static int TranspilerSitesPatched { get; set; }
    }

    /// <summary>
    /// Linear-time replacements for the three quadratic loops inside Barotrauma.Level.Generate.
    /// Each algorithm preserves exact vanilla semantics and determinism.
    /// </summary>
    public static class LevelGenOptimizer
    {
        private const float GridBucketSize = 2000f;

        /// <summary>
        /// Entry point called by the IL transpiler in place of the Voronoi cell overlap nested loop.
        /// </summary>
        public static bool CheckOverlappingVoronoiCells(List<VoronoiCell> cells, Rectangle borders)
        {
            var sw = Stopwatch.StartNew();
            bool result = EoSettings.EnableLevelGenOpt
                ? HasOverlappingVoronoiCells(cells, borders)
                : HasOverlappingVoronoiCellsVanilla(cells);
            sw.Stop();
            LevelGenTelemetry.LastOverlapCheckMs = sw.Elapsed.TotalMilliseconds;
            return result;
        }

        /// <summary>
        /// O(N) spatial-hash equivalent of:
        /// for (i = 0; i &lt; cells.Count; i++)
        ///   for (j = i + 1; j &lt; cells.Count; j++)
        ///     if (cells[j].IsPointInside(cells[i].Center)) return true;
        /// </summary>
        public static bool HasOverlappingVoronoiCells(List<VoronoiCell> cells, Rectangle borders)
        {
            int count = cells.Count;
            if (count <= 1) { return false; }

            int cols = Math.Max(1, (int)Math.Ceiling(Math.Max(borders.Width, 1) / GridBucketSize));
            int rows = Math.Max(1, (int)Math.Ceiling(Math.Max(borders.Height, 1) / GridBucketSize));

            // Flat bucket grid avoids allocating List per empty cell when borders are large;
            // allocate lazily only for occupied buckets.
            var buckets = new List<int>?[cols * rows];

            for (int i = 0; i < count; i++)
            {
                VoronoiCell cell = cells[i];
                cell.GetBounds(out Vector2 min, out Vector2 max);

                int gx0 = Math.Clamp((int)Math.Floor((min.X - borders.X) / GridBucketSize), 0, cols - 1);
                int gy0 = Math.Clamp((int)Math.Floor((min.Y - borders.Y) / GridBucketSize), 0, rows - 1);
                int gx1 = Math.Clamp((int)Math.Floor((max.X - borders.X) / GridBucketSize), 0, cols - 1);
                int gy1 = Math.Clamp((int)Math.Floor((max.Y - borders.Y) / GridBucketSize), 0, rows - 1);

                for (int gx = gx0; gx <= gx1; gx++)
                {
                    int colOffset = gx * rows;
                    for (int gy = gy0; gy <= gy1; gy++)
                    {
                        int bucketIdx = colOffset + gy;
                        var list = buckets[bucketIdx];
                        if (list == null)
                        {
                            list = new List<int>(4);
                            buckets[bucketIdx] = list;
                        }
                        list.Add(i);
                    }
                }
            }

            for (int i = 0; i < count; i++)
            {
                Vector2 center = cells[i].Center;
                int cx = Math.Clamp((int)Math.Floor((center.X - borders.X) / GridBucketSize), 0, cols - 1);
                int cy = Math.Clamp((int)Math.Floor((center.Y - borders.Y) / GridBucketSize), 0, rows - 1);

                var bucket = buckets[cx * rows + cy];
                if (bucket == null) { continue; }

                for (int k = 0; k < bucket.Count; k++)
                {
                    int j = bucket[k];
                    if (j > i && cells[j].IsPointInside(center))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool HasOverlappingVoronoiCellsVanilla(List<VoronoiCell> cells)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                Vector2 center = cells[i].Center;
                for (int j = i + 1; j < cells.Count; j++)
                {
                    if (cells[j].IsPointInside(center))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Entry point called by the IL transpiler in place of the edge.IsSolid List.Contains loop.
        /// </summary>
        public static void MarkSolidEdges(List<VoronoiCell> cells)
        {
            var sw = Stopwatch.StartNew();
            if (EoSettings.EnableLevelGenOpt)
            {
                MarkSolidEdgesFast(cells);
            }
            else
            {
                MarkSolidEdgesVanilla(cells);
            }
            sw.Stop();
            LevelGenTelemetry.LastSolidEdgeMs = sw.Elapsed.TotalMilliseconds;
        }

        /// <summary>
        /// O(N) HashSet replacement for edge.IsSolid = adjacent == null || !cells.Contains(adjacent).
        /// </summary>
        public static void MarkSolidEdgesFast(List<VoronoiCell> cells)
        {
            var cellSet = new HashSet<VoronoiCell>(cells);
            for (int i = 0; i < cells.Count; i++)
            {
                VoronoiCell cell = cells[i];
                var edges = cell.Edges;
                for (int e = 0; e < edges.Count; e++)
                {
                    GraphEdge edge = edges[e];
                    VoronoiCell? adj = edge.AdjacentCell(cell);
                    edge.IsSolid = adj == null || !cellSet.Contains(adj);
                }
            }
        }

        public static void MarkSolidEdgesVanilla(List<VoronoiCell> cells)
        {
            foreach (VoronoiCell cell in cells)
            {
                foreach (GraphEdge edge in cell.Edges)
                {
                    VoronoiCell? adj = edge.AdjacentCell(cell);
                    edge.IsSolid = adj == null || !cells.Contains(adj);
                }
            }
        }

        /// <summary>
        /// Entry point called by the Client IL transpiler in place of cave wall cell list11 partitioning.
        /// </summary>
        public static List<(List<VoronoiCell>, Level.Cave?)> PartitionCaveWallCells(
            List<VoronoiCell> baseCells,
            List<Level.Cave> caves)
        {
            var sw = Stopwatch.StartNew();
            var result = EoSettings.EnableLevelGenOpt
                ? PartitionCaveWallCellsFast(baseCells, caves)
                : PartitionCaveWallCellsVanilla(baseCells, caves);
            sw.Stop();
            LevelGenTelemetry.LastCavePartitionMs = sw.Elapsed.TotalMilliseconds;
            return result;
        }

        /// <summary>
        /// O(N) Dictionary-based replacement preserving exact vanilla ownership transfer
        /// (later caves overwrite earlier caves/base ownership) and exact cell ordering.
        /// </summary>
        public static List<(List<VoronoiCell>, Level.Cave?)> PartitionCaveWallCellsFast(
            List<VoronoiCell> baseCells,
            List<Level.Cave> caves)
        {
            var owner = new Dictionary<VoronoiCell, int>(baseCells.Count);
            for (int i = 0; i < baseCells.Count; i++)
            {
                owner[baseCells[i]] = 0;
            }

            var caveCandidates = new List<VoronoiCell>[caves.Count];
            for (int cIdx = 0; cIdx < caves.Count; cIdx++)
            {
                int bucketId = cIdx + 1;
                Level.Cave cave = caves[cIdx];
                var candidateList = new List<VoronoiCell>();
                caveCandidates[cIdx] = candidateList;

                foreach (Level.Tunnel tunnel in cave.Tunnels)
                {
                    foreach (VoronoiCell tunnelCell in tunnel.Cells)
                    {
                        var edges = tunnelCell.Edges;
                        for (int e = 0; e < edges.Count; e++)
                        {
                            GraphEdge edge = edges[e];
                            if (!edge.NextToCave) { continue; }

                            TryClaimCell(edge.Cell1, bucketId, owner, candidateList);
                            TryClaimCell(edge.Cell2, bucketId, owner, candidateList);
                        }
                    }
                }
            }

            var result = new List<(List<VoronoiCell>, Level.Cave?)>(caves.Count + 1);

            var remainingBase = new List<VoronoiCell>(baseCells.Count);
            for (int i = 0; i < baseCells.Count; i++)
            {
                VoronoiCell cell = baseCells[i];
                if (owner.TryGetValue(cell, out int bucket) && bucket == 0)
                {
                    remainingBase.Add(cell);
                }
            }
            if (remainingBase.Count > 0)
            {
                result.Add((remainingBase, null));
            }

            for (int cIdx = 0; cIdx < caves.Count; cIdx++)
            {
                int bucketId = cIdx + 1;
                var candidates = caveCandidates[cIdx];
                if (candidates.Count == 0) { continue; }

                var finalList = new List<VoronoiCell>(candidates.Count);
                for (int i = 0; i < candidates.Count; i++)
                {
                    VoronoiCell cell = candidates[i];
                    if (owner.TryGetValue(cell, out int bucket) && bucket == bucketId)
                    {
                        finalList.Add(cell);
                    }
                }
                if (finalList.Count > 0)
                {
                    result.Add((finalList, caves[cIdx]));
                }
            }

            return result;

            static void TryClaimCell(
                VoronoiCell? cell,
                int bucketId,
                Dictionary<VoronoiCell, int> ownerMap,
                List<VoronoiCell> candidateList)
            {
                if (cell != null && cell.CellType == CellType.Solid)
                {
                    if (!ownerMap.TryGetValue(cell, out int existingBucket) || existingBucket != bucketId)
                    {
                        ownerMap[cell] = bucketId;
                        candidateList.Add(cell);
                    }
                }
            }
        }

        public static List<(List<VoronoiCell>, Level.Cave?)> PartitionCaveWallCellsVanilla(
            List<VoronoiCell> baseCells,
            List<Level.Cave> caves)
        {
            var groups = new List<(List<VoronoiCell> cells, Level.Cave? parentCave)>
            {
                (baseCells.ToList(), null)
            };

            foreach (Level.Cave cave in caves)
            {
                var caveGroup = (cells: new List<VoronoiCell>(), parentCave: (Level.Cave?)cave);
                foreach (VoronoiCell tunnelCell in cave.Tunnels.SelectMany(t => t.Cells))
                {
                    foreach (GraphEdge edge in tunnelCell.Edges)
                    {
                        if (!edge.NextToCave) { continue; }

                        if (edge.Cell1 != null && edge.Cell1.CellType == CellType.Solid && !caveGroup.cells.Contains(edge.Cell1))
                        {
                            groups.ForEach(cb => cb.cells.Remove(edge.Cell1));
                            caveGroup.cells.Add(edge.Cell1);
                        }
                        if (edge.Cell2 != null && edge.Cell2.CellType == CellType.Solid && !caveGroup.cells.Contains(edge.Cell2))
                        {
                            groups.ForEach(cb => cb.cells.Remove(edge.Cell2));
                            caveGroup.cells.Add(edge.Cell2);
                        }
                    }
                }
                if (caveGroup.cells.Any())
                {
                    groups.Add(caveGroup);
                }
            }

            groups.RemoveAll(cb => !cb.cells.Any());
            return groups;
        }
    }
}
