using System;
using System.Collections.Generic;
using Barotrauma;

namespace EuropaOdyssey.Balance
{
    /// <summary>
    /// Pure predicates and scaling helpers for runtime balance sliders.
    /// Guarantees POI/Boss monsters, player submarines, outposts, ruins, and rare items are untouched.
    /// </summary>
    public static class BalanceRules
    {
        private const Level.PositionType CorridorMask = Level.PositionType.MainPath | Level.PositionType.SidePath;
        private const Level.PositionType ProtectedPoiMask =
            Level.PositionType.Ruin |
            Level.PositionType.Wreck |
            Level.PositionType.Cave |
            Level.PositionType.AbyssCave |
            Level.PositionType.Abyss |
            Level.PositionType.BeaconStation |
            Level.PositionType.Outpost;

        private static readonly HashSet<string> ProtectedRareTags = new(StringComparer.OrdinalIgnoreCase)
        {
            "alien",
            "artifact",
            "geneticmaterial",
            "logbook",
            "idcard",
            "missionitem",
            "genesplicer"
        };

        public static bool IsAmbientCorridorMonster(Level.PositionType spawnPosType)
        {
            return (spawnPosType & CorridorMask) != 0 && (spawnPosType & ProtectedPoiMask) == 0;
        }

        public static bool IsRoutineLootSubmarine(SubmarineType subType)
        {
            return subType is SubmarineType.Wreck or SubmarineType.BeaconStation;
        }

        public static bool IsProtectedRareItem(IEnumerable<Identifier>? tags)
        {
            if (tags == null) { return false; }
            foreach (Identifier tag in tags)
            {
                if (!tag.IsEmpty && ProtectedRareTags.Contains(tag.Value))
                {
                    return true;
                }
            }
            return false;
        }

        public static int ComputeExtraSpawnCount(int baseCount, float multiplier, float randomUnit01)
        {
            if (baseCount <= 0 || multiplier <= 1.001f) { return 0; }
            float rawExtra = baseCount * (multiplier - 1.0f);
            int whole = (int)MathF.Floor(rawExtra);
            float frac = rawExtra - whole;
            int bonus = Math.Clamp(randomUnit01, 0f, 0.999999f) < frac ? 1 : 0;
            return Math.Clamp(whole + bonus, 0, 8);
        }
    }
}
