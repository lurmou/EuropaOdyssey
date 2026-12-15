using System;
using System.Collections.Generic;
using System.Reflection;
using Barotrauma;
using Barotrauma.Items.Components;
using EuropaOdyssey.Config;
using HarmonyLib;
using Microsoft.Xna.Framework;

namespace EuropaOdyssey.Balance
{
    /// <summary>
    /// Runtime Harmony balance patches that never overwrite serialized .sub / item properties.
    /// </summary>
    public static class BalancePatches
    {
        [ThreadStatic]
        private static float _activeEngineThrustMult;

        private static readonly FieldInfo? MonsterDisallowedField = AccessTools.Field(typeof(MonsterEvent), "disallowed");
        private static readonly FieldInfo? MonsterListField = AccessTools.Field(typeof(MonsterEvent), "monsters");
        private static readonly MethodInfo? EventFinishMethod = AccessTools.Method(typeof(Event), "Finish");

        public static void Apply(Harmony harmony)
        {
            var getFuelConsumption = AccessTools.Method(typeof(ReactorBase), "GetFuelConsumption", Type.EmptyTypes);
            if (getFuelConsumption != null)
            {
                harmony.Patch(
                    getFuelConsumption,
                    postfix: new HarmonyMethod(typeof(BalancePatches), nameof(OnGetFuelConsumptionPostfix)));
            }

            var updateDeterioration = AccessTools.Method(typeof(Repairable), "UpdateDeterioration", new[] { typeof(float) });
            if (updateDeterioration != null)
            {
                harmony.Patch(
                    updateDeterioration,
                    prefix: new HarmonyMethod(typeof(BalancePatches), nameof(OnUpdateDeteriorationPrefix)));
            }

            var engineUpdate = AccessTools.Method(typeof(Engine), nameof(Engine.Update), new[] { typeof(float), typeof(Camera) });
            if (engineUpdate != null)
            {
                harmony.Patch(
                    engineUpdate,
                    prefix: new HarmonyMethod(typeof(BalancePatches), nameof(OnEngineUpdatePrefix)),
                    finalizer: new HarmonyMethod(typeof(BalancePatches), nameof(OnEngineUpdateFinalizer)));
            }

            var applyForce = AccessTools.Method(typeof(Submarine), nameof(Submarine.ApplyForce), new[] { typeof(Vector2) });
            if (applyForce != null)
            {
                harmony.Patch(
                    applyForce,
                    prefix: new HarmonyMethod(typeof(BalancePatches), nameof(OnSubmarineApplyForcePrefix)));
            }

            var initMonsterEvent = AccessTools.Method(typeof(MonsterEvent), "InitEventSpecific", new[] { typeof(EventSet) });
            if (initMonsterEvent != null)
            {
                harmony.Patch(
                    initMonsterEvent,
                    prefix: new HarmonyMethod(typeof(BalancePatches), nameof(OnMonsterEventInitPrefix)),
                    postfix: new HarmonyMethod(typeof(BalancePatches), nameof(OnMonsterEventInitPostfix)));
            }

            var createItems = AccessTools.Method(
                typeof(AutoItemPlacer),
                "CreateItems",
                new[]
                {
                    typeof(ItemPrefab),
                    typeof(List<ItemContainer>),
                    typeof(KeyValuePair<ItemContainer, PreferredContainer>)
                });
            if (createItems != null)
            {
                harmony.Patch(
                    createItems,
                    prefix: new HarmonyMethod(typeof(BalancePatches), nameof(OnCreateItemsPrefix)),
                    postfix: new HarmonyMethod(typeof(BalancePatches), nameof(OnCreateItemsPostfix)));
            }
        }

        public static void OnGetFuelConsumptionPostfix(ref float __result)
        {
            if (EoSettings.EnableBalanceSliders)
            {
                __result *= EoSettings.FuelConsumptionMult;
            }
        }

        public static void OnUpdateDeteriorationPrefix(Repairable __instance, ref float deltaTime)
        {
            if (EoSettings.EnableBalanceSliders && __instance.ForceDeteriorationTimer <= 0f)
            {
                deltaTime *= EoSettings.NaturalDeteriorationMult;
            }
        }

        public static void OnEngineUpdatePrefix(Engine __instance)
        {
            _activeEngineThrustMult = 0f;
            if (!EoSettings.EnableBalanceSliders) { return; }

            float mult = EoSettings.CruiseSpeedMult;
            if (MathF.Abs(mult - 1.0f) <= 0.001f) { return; }

            if (__instance.Item?.Submarine?.Info?.Type == SubmarineType.Player)
            {
                _activeEngineThrustMult = mult;
            }
        }

        public static void OnEngineUpdateFinalizer()
        {
            _activeEngineThrustMult = 0f;
        }

        public static void OnSubmarineApplyForcePrefix(ref Vector2 force)
        {
            if (_activeEngineThrustMult > 0f)
            {
                force *= _activeEngineThrustMult;
            }
        }

        public static bool OnMonsterEventInitPrefix(MonsterEvent __instance, EventSet? parentSet, out bool __state)
        {
            __state = false;
            if (GameMain.NetworkMember != null && GameMain.NetworkMember.IsClient) { return true; }
            if (!EoSettings.EnableBalanceSliders || parentSet == null) { return true; }
            if (!BalanceRules.IsAmbientCorridorMonster(__instance.SpawnPosType)) { return true; }

            float density = EoSettings.AmbientMonsterDensity;
            if (density < 0.999f)
            {
                if (Rand.Value(Rand.RandSync.Unsynced) >= density)
                {
                    MonsterDisallowedField?.SetValue(__instance, true);
                    EventFinishMethod?.Invoke(__instance, null);
                    return false;
                }
            }
            else if (density > 1.001f)
            {
                __state = true;
            }

            return true;
        }

        public static void OnMonsterEventInitPostfix(MonsterEvent __instance, bool __state)
        {
            if (!__state) { return; }
            if (MonsterDisallowedField?.GetValue(__instance) is bool disallowed && disallowed) { return; }
            if (MonsterListField?.GetValue(__instance) is not List<Character> monsters || monsters.Count == 0) { return; }
            if (Level.Loaded == null) { return; }

            int extraCount = BalanceRules.ComputeExtraSpawnCount(
                monsters.Count,
                EoSettings.AmbientMonsterDensity,
                Rand.Value(Rand.RandSync.Unsynced));

            if (extraCount <= 0) { return; }

            int maxPerLevel = __instance.MaxAmountPerLevel;
            if (maxPerLevel < int.MaxValue)
            {
                int currentSpeciesCount = 0;
                foreach (Character c in Character.CharacterList)
                {
                    if (c.SpeciesName == __instance.SpeciesName)
                    {
                        currentSpeciesCount++;
                    }
                }
                int remainingAllowed = Math.Max(0, maxPerLevel - currentSpeciesCount);
                extraCount = Math.Min(extraCount, remainingAllowed);
            }

            int startIdx = monsters.Count;
            for (int i = 0; i < extraCount; i++)
            {
                string seed = (startIdx + i) + Level.Loaded.Seed;
                Character? extra = Character.Create(
                    __instance.SpeciesName,
                    Vector2.Zero,
                    seed,
                    null,
                    0,
                    isRemotePlayer: false,
                    hasAi: true,
                    createNetworkEvent: true,
                    null,
                    throwErrorIfNotFound: false);
                if (extra != null)
                {
                    extra.DisabledByEvent = true;
                    monsters.Add(extra);
                }
            }
        }

        public static bool OnCreateItemsPrefix(
            ItemPrefab itemPrefab,
            KeyValuePair<ItemContainer, PreferredContainer> validContainer,
            ref List<Item> __result,
            out bool __state)
        {
            __state = false;
            if (!EoSettings.EnableBalanceSliders) { return true; }

            Submarine? sub = validContainer.Key?.Item?.Submarine;
            if (sub?.Info == null || !BalanceRules.IsRoutineLootSubmarine(sub.Info.Type))
            {
                return true;
            }

            if (BalanceRules.IsProtectedRareItem(itemPrefab?.Tags))
            {
                return true;
            }

            float mult = EoSettings.RoutineLootMult;
            if (mult < 0.999f)
            {
                if (Rand.Value(Rand.RandSync.ServerAndClient) >= mult)
                {
                    __result = new List<Item>();
                    return false;
                }
            }
            else if (mult > 1.001f)
            {
                __state = true;
            }

            return true;
        }

        public static void OnCreateItemsPostfix(
            ItemPrefab itemPrefab,
            List<ItemContainer> containers,
            KeyValuePair<ItemContainer, PreferredContainer> validContainer,
            List<Item> __result,
            bool __state)
        {
            if (!__state || __result == null || __result.Count == 0) { return; }

            ItemContainer? container = validContainer.Key;
            Submarine? sub = container?.Item?.Submarine;
            if (container?.Inventory == null || sub == null) { return; }
            if (container.Inventory.IsFull(takeStacksIntoAccount: true)) { return; }

            int extraCount = BalanceRules.ComputeExtraSpawnCount(
                __result.Count,
                EoSettings.RoutineLootMult,
                Rand.Value(Rand.RandSync.ServerAndClient));

            for (int i = 0; i < extraCount; i++)
            {
                if (container.Inventory.IsFull(takeStacksIntoAccount: true))
                {
                    containers?.Remove(container);
                    break;
                }

                int quality = Quality.GetSpawnedItemQuality(sub, Level.Loaded);
                if (!container.Inventory.CanProbablyBePut(itemPrefab, null, quality))
                {
                    break;
                }

                Item extra = new Item(itemPrefab, container.Item.Position, sub, 0, callOnItemLoaded: false)
                {
                    SpawnedInNonPlayerOutpostOrSubmarine = container.Item.SpawnedInNonPlayerOutpostOrSubmarine,
                    AllowStealing = container.Item.AllowStealing || container.Item.Prefab.AllowStealingContainedItems,
                    Quality = quality,
                    OriginalModuleIndex = container.Item.OriginalModuleIndex
                };
                if (!container.Inventory.TryPutItem(extra, null, null, createNetworkEvent: false))
                {
                    extra.Remove();
                    break;
                }
                __result.Add(extra);
            }
        }
    }
}
