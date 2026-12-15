using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using Barotrauma;
using EuropaOdyssey.Core;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Voronoi2;

namespace EuropaOdyssey.LevelGen
{
    /// <summary>
    /// IL Transpiler replacing the O(N^2) loops inside Barotrauma.Level.Generate(bool, Location, Location)
    /// with O(N) equivalents in LevelGenOptimizer while preserving bit-identical deterministic output.
    /// </summary>
    public static class LevelGenTranspiler
    {
        private static readonly FieldInfo? CellsField = AccessTools.Field(typeof(Level), "cells");
        private static readonly FieldInfo? BordersField = AccessTools.Field(typeof(Level), "borders");
        private static readonly MethodInfo? IsPointInsideMethod = AccessTools.Method(typeof(VoronoiCell), nameof(VoronoiCell.IsPointInside), new[] { typeof(Vector2) });
        private static readonly MethodInfo? ListCellContainsMethod = AccessTools.Method(typeof(List<VoronoiCell>), nameof(List<VoronoiCell>.Contains), new[] { typeof(VoronoiCell) });
        private static readonly FieldInfo? GraphEdgeIsSolidField = AccessTools.Field(typeof(GraphEdge), nameof(GraphEdge.IsSolid));
        private static readonly MethodInfo? GenerateEqualityCheckMethod = AccessTools.Method(typeof(Level), "GenerateEqualityCheckValue");
        private static readonly MethodInfo? CheckOverlapMethod = AccessTools.Method(typeof(LevelGenOptimizer), nameof(LevelGenOptimizer.CheckOverlappingVoronoiCells));
        private static readonly MethodInfo? MarkSolidEdgesMethod = AccessTools.Method(typeof(LevelGenOptimizer), nameof(LevelGenOptimizer.MarkSolidEdges));

#if CLIENT
        private static readonly FieldInfo? NextToCaveField = AccessTools.Field(typeof(GraphEdge), nameof(GraphEdge.NextToCave));
        private static readonly MethodInfo? GetCavesMethod = AccessTools.PropertyGetter(typeof(Level), nameof(Level.Caves));
        private static readonly MethodInfo? PartitionCaveMethod = AccessTools.Method(typeof(LevelGenOptimizer), nameof(LevelGenOptimizer.PartitionCaveWallCells));
#endif

        public static void Apply(Harmony harmony)
        {
            LevelGenTelemetry.TranspilerSitesPatched = 0;

            var innerGenerate = AccessTools.Method(
                typeof(Level),
                "Generate",
                new[] { typeof(bool), typeof(Location), typeof(Location) });

            if (innerGenerate != null)
            {
                harmony.Patch(
                    innerGenerate,
                    transpiler: new HarmonyMethod(typeof(LevelGenTranspiler), nameof(TranspileLevelGenerate)));
            }
            else
            {
                EoLog.Warn("[EuropaOdyssey] Could not locate Level.Generate(bool, Location, Location) for O(N^2) transpiler.");
            }
        }

        public static IEnumerable<CodeInstruction> TranspileLevelGenerate(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            int sitesPatched = 0;

            if (TryPatchSite1OverlapLoop(code))
            {
                sitesPatched++;
            }
            if (TryPatchSite2SolidEdgeLoop(code))
            {
                sitesPatched++;
            }
#if CLIENT
            if (TryPatchSite3CavePartitionLoop(code))
            {
                sitesPatched++;
            }
#endif

            LevelGenTelemetry.TranspilerSitesPatched = sitesPatched;
            return code;
        }

        private static bool TryPatchSite1OverlapLoop(List<CodeInstruction> code)
        {
            if (CellsField == null || BordersField == null || IsPointInsideMethod == null || CheckOverlapMethod == null)
            {
                return false;
            }

            // Locate IsPointInside(Vector2) inside the do-while Voronoi validation block:
            // preceded shortly by stfld cells, followed shortly by ldstr "Unknown error during level generation..."
            int anchor = -1;
            int stfldCellsIdx = -1;
            int errLdstrIdx = -1;

            for (int i = 0; i < code.Count; i++)
            {
                if (!IsCallTo(code[i], IsPointInsideMethod)) { continue; }

                int foundStfld = -1;
                for (int b = i - 1; b >= Math.Max(0, i - 35); b--)
                {
                    if (code[b].opcode == OpCodes.Stfld && Equals(code[b].operand, CellsField))
                    {
                        foundStfld = b;
                        break;
                    }
                }
                if (foundStfld < 0) { continue; }

                int foundErr = -1;
                for (int f = i + 1; f < Math.Min(code.Count, i + 45); f++)
                {
                    if (code[f].opcode == OpCodes.Ldstr &&
                        code[f].operand is string s &&
                        s.Contains("Invalid voronoi graph", StringComparison.Ordinal))
                    {
                        foundErr = f;
                        break;
                    }
                }
                if (foundErr >= 0)
                {
                    anchor = i;
                    stfldCellsIdx = foundStfld;
                    errLdstrIdx = foundErr;
                    break;
                }
            }

            if (anchor < 0 || errLdstrIdx < 3) { return false; }

            int loopStart = stfldCellsIdx + 1;
            int loopEnd = errLdstrIdx - 3; // inclusive of outer loop's closing blt/blt.s
            if (loopStart >= loopEnd) { return false; }

            if (code[loopStart].opcode != OpCodes.Ldc_I4_0) { return false; }
            if (code[loopEnd].opcode != OpCodes.Blt && code[loopEnd].opcode != OpCodes.Blt_S) { return false; }

            var flagLoad = code[errLdstrIdx - 2];
            var flagBranch = code[errLdstrIdx - 1];
            if (!IsLdloc(flagLoad) || (flagBranch.opcode != OpCodes.Brfalse && flagBranch.opcode != OpCodes.Brfalse_S))
            {
                return false;
            }

            var stlocFlag = MakeMatchingStloc(flagLoad);
            if (stlocFlag == null) { return false; }

            var preservedLabels = new List<Label>(code[loopStart].labels);
            var preservedBlocks = new List<ExceptionBlock>(code[loopStart].blocks);

            var replacement = new List<CodeInstruction>
            {
                new CodeInstruction(OpCodes.Ldarg_0) { labels = preservedLabels, blocks = preservedBlocks },
                new CodeInstruction(OpCodes.Ldfld, CellsField),
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldfld, BordersField),
                new CodeInstruction(OpCodes.Call, CheckOverlapMethod),
                stlocFlag
            };

            code.RemoveRange(loopStart, loopEnd - loopStart + 1);
            code.InsertRange(loopStart, replacement);
            return true;
        }

        private static bool TryPatchSite2SolidEdgeLoop(List<CodeInstruction> code)
        {
            if (CellsField == null || ListCellContainsMethod == null || GraphEdgeIsSolidField == null ||
                GenerateEqualityCheckMethod == null || MarkSolidEdgesMethod == null)
            {
                return false;
            }

            int anchor = -1;
            for (int i = 0; i < code.Count - 6; i++)
            {
                if (!IsCallTo(code[i], ListCellContainsMethod)) { continue; }
                // Expect stfld IsSolid within 5 instructions
                bool hasIsSolid = false;
                for (int k = i + 1; k <= Math.Min(code.Count - 1, i + 6); k++)
                {
                    if (code[k].opcode == OpCodes.Stfld && Equals(code[k].operand, GraphEdgeIsSolidField))
                    {
                        hasIsSolid = true;
                        break;
                    }
                }
                if (hasIsSolid)
                {
                    anchor = i;
                    break;
                }
            }

            if (anchor < 0) { return false; }

            // Scan backwards to call GenerateEqualityCheckValue(LevelGenStage)
            int genEqIdx = -1;
            for (int b = anchor - 1; b >= Math.Max(0, anchor - 50); b--)
            {
                if (IsCallTo(code[b], GenerateEqualityCheckMethod))
                {
                    genEqIdx = b;
                    break;
                }
            }
            if (genEqIdx < 0) { return false; }

            int loopStart = genEqIdx + 1;
            if (code[loopStart].opcode != OpCodes.Ldarg_0 ||
                loopStart + 1 >= code.Count ||
                !Equals(code[loopStart + 1].operand, CellsField))
            {
                return false;
            }

            // Scan forwards past BOTH inner and outer endfinally instructions
            int endFinallyCount = 0;
            int loopEnd = -1;
            for (int f = anchor + 1; f < Math.Min(code.Count, anchor + 50); f++)
            {
                if (code[f].opcode == OpCodes.Endfinally)
                {
                    endFinallyCount++;
                    if (endFinallyCount == 2)
                    {
                        loopEnd = f;
                        break;
                    }
                }
            }
            if (loopEnd < 0 || loopEnd <= loopStart) { return false; }

            var preservedLabels = new List<Label>(code[loopStart].labels);
            var replacement = new List<CodeInstruction>
            {
                new CodeInstruction(OpCodes.Ldarg_0) { labels = preservedLabels },
                new CodeInstruction(OpCodes.Ldfld, CellsField),
                new CodeInstruction(OpCodes.Call, MarkSolidEdgesMethod)
            };

            code.RemoveRange(loopStart, loopEnd - loopStart + 1);
            code.InsertRange(loopStart, replacement);
            return true;
        }

#if CLIENT
        private static bool TryPatchSite3CavePartitionLoop(List<CodeInstruction> code)
        {
            if (NextToCaveField == null || GetCavesMethod == null || PartitionCaveMethod == null)
            {
                return false;
            }

            // Find ldfld GraphEdge.NextToCave
            int nextToCaveIdx = -1;
            for (int i = 0; i < code.Count; i++)
            {
                if (code[i].opcode == OpCodes.Ldfld && Equals(code[i].operand, NextToCaveField))
                {
                    nextToCaveIdx = i;
                    break;
                }
            }
            if (nextToCaveIdx < 0) { return false; }

            // Scan backwards to find `callvirt List<ValueTuple<...>>.Add(...)` then `stloc.s list11` then `ldarg.0; call get_Caves()`
            // Actually we want to replace from the `newobj List<ValueTuple<List<VoronoiCell>, Cave>>.ctor()` through `RemoveAll(...) + pop`.
            int getCavesIdx = -1;
            for (int b = nextToCaveIdx - 1; b >= Math.Max(0, nextToCaveIdx - 80); b--)
            {
                if (IsCallTo(code[b], GetCavesMethod))
                {
                    getCavesIdx = b;
                    break;
                }
            }
            if (getCavesIdx < 8) { return false; }

            // Just before `ldarg.0; call get_Caves()` is `stloc.s list11`, preceded by `callvirt Add`, `newobj ValueTuple`, `ldnull`, `call ToList`, `ldloc.s list10`, `dup`, `newobj List`
            int stlocList11Idx = getCavesIdx - 2;
            if (code[getCavesIdx - 1].opcode != OpCodes.Ldarg_0 || !IsStloc(code[stlocList11Idx]))
            {
                return false;
            }

            int listNewObjIdx = -1;
            int ldlocList10Idx = -1;
            for (int b = stlocList11Idx - 1; b >= Math.Max(0, stlocList11Idx - 15); b--)
            {
                if (code[b].opcode == OpCodes.Newobj &&
                    code[b].operand is ConstructorInfo ctor &&
                    ctor.DeclaringType != null &&
                    ctor.DeclaringType.IsGenericType &&
                    ctor.DeclaringType.Name.StartsWith("List`1", StringComparison.Ordinal) &&
                    ctor.DeclaringType.GenericTypeArguments[0].Name.StartsWith("ValueTuple`2", StringComparison.Ordinal))
                {
                    listNewObjIdx = b;
                    break;
                }
            }
            if (listNewObjIdx < 0) { return false; }

            // Between listNewObjIdx and stlocList11Idx, find the ldloc* loading list10 (right after `dup`)
            for (int k = listNewObjIdx + 1; k < stlocList11Idx; k++)
            {
                if (IsLdloc(code[k]))
                {
                    ldlocList10Idx = k;
                    break;
                }
            }
            if (ldlocList10Idx < 0) { return false; }

            // Scan forwards from nextToCaveIdx to `callvirt RemoveAll(...)` followed by `pop`
            int removeAllPopIdx = -1;
            for (int f = nextToCaveIdx + 1; f < Math.Min(code.Count - 1, nextToCaveIdx + 180); f++)
            {
                if ((code[f].opcode == OpCodes.Callvirt || code[f].opcode == OpCodes.Call) &&
                    code[f].operand is MethodInfo mi &&
                    mi.Name == "RemoveAll" &&
                    code[f + 1].opcode == OpCodes.Pop)
                {
                    removeAllPopIdx = f + 1;
                    break;
                }
            }
            if (removeAllPopIdx <= listNewObjIdx) { return false; }

            var ldlocList10 = CloneLdloc(code[ldlocList10Idx]);
            var stlocList11 = CloneStloc(code[stlocList11Idx]);
            if (ldlocList10 == null || stlocList11 == null) { return false; }

            var preservedLabels = new List<Label>(code[listNewObjIdx].labels);
            var replacement = new List<CodeInstruction>
            {
                new CodeInstruction(ldlocList10.opcode, ldlocList10.operand) { labels = preservedLabels },
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call, GetCavesMethod),
                new CodeInstruction(OpCodes.Call, PartitionCaveMethod),
                stlocList11
            };

            code.RemoveRange(listNewObjIdx, removeAllPopIdx - listNewObjIdx + 1);
            code.InsertRange(listNewObjIdx, replacement);
            return true;
        }
#endif

        private static bool IsCallTo(CodeInstruction instr, MethodInfo target)
        {
            return (instr.opcode == OpCodes.Call || instr.opcode == OpCodes.Callvirt) &&
                   Equals(instr.operand, target);
        }

        private static bool IsLdloc(CodeInstruction instr)
        {
            return instr.opcode == OpCodes.Ldloc ||
                   instr.opcode == OpCodes.Ldloc_S ||
                   instr.opcode == OpCodes.Ldloc_0 ||
                   instr.opcode == OpCodes.Ldloc_1 ||
                   instr.opcode == OpCodes.Ldloc_2 ||
                   instr.opcode == OpCodes.Ldloc_3;
        }

        private static bool IsStloc(CodeInstruction instr)
        {
            return instr.opcode == OpCodes.Stloc ||
                   instr.opcode == OpCodes.Stloc_S ||
                   instr.opcode == OpCodes.Stloc_0 ||
                   instr.opcode == OpCodes.Stloc_1 ||
                   instr.opcode == OpCodes.Stloc_2 ||
                   instr.opcode == OpCodes.Stloc_3;
        }

        private static CodeInstruction? MakeMatchingStloc(CodeInstruction ldloc)
        {
            if (ldloc.opcode == OpCodes.Ldloc) return new CodeInstruction(OpCodes.Stloc, ldloc.operand);
            if (ldloc.opcode == OpCodes.Ldloc_S) return new CodeInstruction(OpCodes.Stloc_S, ldloc.operand);
            if (ldloc.opcode == OpCodes.Ldloc_0) return new CodeInstruction(OpCodes.Stloc_0);
            if (ldloc.opcode == OpCodes.Ldloc_1) return new CodeInstruction(OpCodes.Stloc_1);
            if (ldloc.opcode == OpCodes.Ldloc_2) return new CodeInstruction(OpCodes.Stloc_2);
            if (ldloc.opcode == OpCodes.Ldloc_3) return new CodeInstruction(OpCodes.Stloc_3);
            return null;
        }

        private static CodeInstruction? CloneLdloc(CodeInstruction instr)
        {
            return IsLdloc(instr) ? new CodeInstruction(instr.opcode, instr.operand) : null;
        }

        private static CodeInstruction? CloneStloc(CodeInstruction instr)
        {
            return IsStloc(instr) ? new CodeInstruction(instr.opcode, instr.operand) : null;
        }
    }
}
