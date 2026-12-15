#if CLIENT
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Barotrauma;
using Barotrauma.Items.Components;
using EuropaOdyssey.Config;
using EuropaOdyssey.Core;
using EuropaOdyssey.Ecology;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace EuropaOdyssey.Sensors
{
    /// <summary>
    /// Client-only three-tier extended submarine sonar, adaptive Voronoi terrain grid transpiler,
    /// adaptive lineStep/blipScale LOD, Steering range transpiler, A-Life macro echo injection,
    /// and non-overlapping cursor range HUD. Uses reflection for internal Barotrauma Sonar/SonarBlip types.
    /// </summary>
    public static class SonarPatches
    {
        private struct RecentMacroContact
        {
            public ushort EntityId;
            public Vector2 WorldPosition;
            public MacroSignatureTier Tier;
            public double PingTime;
        }

        private sealed class SonarInstanceState
        {
            public SonarRangeTier Tier = SonarRangeTier.CruiseMedium;
            public float VanillaBaseRange = -1f;
            public GUIButton? TierButton;
            public readonly List<RecentMacroContact> RecentMacroContacts = new();
        }

        private static readonly Type? SonarType =
            AccessTools.TypeByName("Barotrauma.Items.Components.Sonar");

        private static readonly Type? SonarBlipType =
            AccessTools.TypeByName("Barotrauma.Items.Components.SonarBlip");

        private static readonly Type? BlipTypeEnum =
            AccessTools.TypeByName("Barotrauma.Items.Components.Sonar+BlipType");

        private static readonly ConstructorInfo? SonarBlipCtor =
            SonarBlipType != null && BlipTypeEnum != null
                ? AccessTools.Constructor(SonarBlipType, new[] { typeof(Vector2), typeof(float), typeof(float), BlipTypeEnum })
                : null;

        private static readonly object? BlipTypeDefault =
            BlipTypeEnum != null ? Enum.ToObject(BlipTypeEnum, 0) : null;

        private static readonly FieldInfo? SonarRangeField =
            SonarType != null ? AccessTools.Field(SonarType, "range") : null;

        private static readonly FieldInfo? SonarBlipsField =
            SonarType != null ? AccessTools.Field(SonarType, "sonarBlips") : null;

        private static readonly FieldInfo? SonarViewField =
            SonarType != null ? AccessTools.Field(SonarType, "sonarView") : null;

        private static readonly FieldInfo? SonarCenterField =
            SonarType != null ? AccessTools.Field(SonarType, "center") : null;

        private static readonly FieldInfo? SonarUseDirectionalField =
            SonarType != null ? AccessTools.Field(SonarType, "useDirectionalPing") : null;

        private static readonly FieldInfo? SonarPingDirectionField =
            SonarType != null ? AccessTools.Field(SonarType, "pingDirection") : null;

        private static readonly FieldInfo? SonarDirectionalDotField =
            SonarType != null ? AccessTools.Field(SonarType, "DirectionalPingDotProduct") : null;

        private static readonly PropertyInfo? SonarDisplayScaleProp =
            SonarType != null ? AccessTools.Property(SonarType, "DisplayScale") : null;

        private static readonly PropertyInfo? SonarDisplayRadiusProp =
            SonarType != null ? AccessTools.Property(SonarType, "DisplayRadius") : null;

        private static readonly PropertyInfo? SonarDisplayOffsetProp =
            SonarType != null ? AccessTools.Property(SonarType, "DisplayOffset") : null;

        private static readonly PropertyInfo? SonarZoomProp =
            SonarType != null ? AccessTools.Property(SonarType, "Zoom") : null;

        private static readonly PropertyInfo? SonarCurrentModeProp =
            SonarType != null ? AccessTools.Property(SonarType, "CurrentMode") : null;

        private static readonly PropertyInfo? SonarItemProp =
            SonarType != null ? AccessTools.Property(SonarType, "Item") : null;

        private static readonly PropertyInfo? SonarDetectSubWallsProp =
            SonarType != null ? AccessTools.Property(SonarType, "DetectSubmarineWalls") : null;

        private static readonly MethodInfo? SonarGetTransducerPosMethod =
            SonarType != null ? AccessTools.Method(SonarType, "GetTransducerPos") : null;

        private static readonly ConditionalWeakTable<object, SonarInstanceState> States = new();

        [ThreadStatic]
        private static List<MacroAgentState>? _pingAgentsBuffer;

        public static void Apply(Harmony harmony)
        {
            if (SonarType == null || SonarRangeField == null)
            {
                EoLog.Warn("[EuropaOdyssey] SonarPatches: internal Sonar type or range field missing; skipped.");
                return;
            }

            var updateHud = AccessTools.Method(SonarType, "UpdateHUDComponentSpecific");
            if (updateHud != null)
            {
                harmony.Patch(
                    updateHud,
                    prefix: new HarmonyMethod(typeof(SonarPatches), nameof(RangeScopePrefix)),
                    finalizer: new HarmonyMethod(typeof(SonarPatches), nameof(RangeScopeFinalizer)));
            }

            var drawSonar = AccessTools.Method(SonarType, "DrawSonar");
            if (drawSonar != null)
            {
                harmony.Patch(
                    drawSonar,
                    prefix: new HarmonyMethod(typeof(SonarPatches), nameof(RangeScopePrefix)),
                    postfix: new HarmonyMethod(typeof(SonarPatches), nameof(DrawSonarPostfix)),
                    finalizer: new HarmonyMethod(typeof(SonarPatches), nameof(RangeScopeFinalizer)));
            }

            var ping = AccessTools.Method(SonarType, "Ping");
            if (ping != null)
            {
                harmony.Patch(
                    ping,
                    transpiler: new HarmonyMethod(typeof(SonarPatches), nameof(SonarPingTranspiler)),
                    postfix: new HarmonyMethod(typeof(SonarPatches), nameof(SonarPingPostfix)));
            }

            var createBlipsForLine = AccessTools.Method(SonarType, "CreateBlipsForLine");
            if (createBlipsForLine != null)
            {
                harmony.Patch(
                    createBlipsForLine,
                    prefix: new HarmonyMethod(typeof(SonarPatches), nameof(CreateBlipsForLinePrefix)));
            }

            var drawBlip = AccessTools.Method(SonarType, "DrawBlip");
            if (drawBlip != null)
            {
                harmony.Patch(
                    drawBlip,
                    prefix: new HarmonyMethod(typeof(SonarPatches), nameof(DrawBlipPrefix)));
            }

            var updateMethod = AccessTools.Method(SonarType, "Update");
            if (updateMethod != null)
            {
                harmony.Patch(
                    updateMethod,
                    postfix: new HarmonyMethod(typeof(SonarPatches), nameof(SonarUpdatePostfix)));
            }

            var createGui = AccessTools.Method(SonarType, "CreateGUI");
            if (createGui != null)
            {
                harmony.Patch(
                    createGui,
                    postfix: new HarmonyMethod(typeof(SonarPatches), nameof(SonarCreateGuiPostfix)));
            }

            var steeringHud = AccessTools.Method(typeof(Steering), "UpdateHUDComponentSpecific");
            if (steeringHud != null)
            {
                harmony.Patch(
                    steeringHud,
                    transpiler: new HarmonyMethod(typeof(SonarPatches), nameof(SteeringHudTranspiler)));
            }

            SensorTelemetry.SonarPatchesInstalled = true;
        }

        private static SonarInstanceState GetOrCreateState(object sonar)
        {
            return States.GetValue(sonar, s =>
            {
                float currentRange = SonarRangeField != null ? (float)SonarRangeField.GetValue(s)! : 10000f;
                return new SonarInstanceState
                {
                    VanillaBaseRange = currentRange
                };
            });
        }

        private static readonly Identifier HandheldSonarTag = "handheldsonar".ToIdentifier();

        private static bool IsEligibleSubSonar(object? sonar)
        {
            if (!EoSettings.EnableExtendedSensors || sonar == null || SonarItemProp == null)
            {
                return false;
            }

            if (SonarItemProp.GetValue(sonar) is not Item item || item.Removed)
            {
                return false;
            }

            // Exclude handheld sonars and shuttle-wall docking scanners unless attached to a sub terminal
            if (item.HasTag(HandheldSonarTag) || item.GetComponent<Holdable>() != null)
            {
                return false;
            }

            if (SonarDetectSubWallsProp != null && (bool)SonarDetectSubWallsProp.GetValue(sonar)!)
            {
                return false;
            }

            return true;
        }

        private static float GetEffectiveRange(object? sonar, out float vanillaBase, out SonarRangeTier tier)
        {
            vanillaBase = 10000f;
            tier = SonarRangeTier.CruiseMedium;

            if (sonar == null || SonarRangeField == null)
            {
                return vanillaBase;
            }

            float rawRange = (float)SonarRangeField.GetValue(sonar)!;
            var state = GetOrCreateState(sonar);
            if (state.VanillaBaseRange <= 0f)
            {
                state.VanillaBaseRange = rawRange;
            }
            vanillaBase = state.VanillaBaseRange;
            tier = state.Tier;

            if (!IsEligibleSubSonar(sonar))
            {
                return rawRange;
            }

            return SonarTierMath.ComputeTierRange(vanillaBase, state.Tier, EoSettings.SonarRangeMult);
        }

        public static float GetEffectiveSteeringRange(object? sonar)
        {
            if (sonar == null || SonarRangeField == null)
            {
                return 10000f;
            }

            return GetEffectiveRange(sonar, out _, out _);
        }

        private static void RangeScopePrefix(object __instance, out float __state)
        {
            __state = SonarRangeField != null ? (float)SonarRangeField.GetValue(__instance)! : 0f;
            if (!IsEligibleSubSonar(__instance) || SonarRangeField == null)
            {
                return;
            }

            var state = GetOrCreateState(__instance);
            if (state.VanillaBaseRange <= 0f)
            {
                state.VanillaBaseRange = __state;
            }

            float effective = SonarTierMath.ComputeTierRange(state.VanillaBaseRange, state.Tier, EoSettings.SonarRangeMult);
            if (effective > 0f && MathF.Abs(effective - __state) > 0.5f)
            {
                SonarRangeField.SetValue(__instance, effective);
                SensorTelemetry.LastActiveSonarRangeMeters = SonarTierMath.PixelsToMeters(effective);
                SensorTelemetry.LastActiveSonarTier = state.Tier;
            }
        }

        private static void RangeScopeFinalizer(object __instance, float __state)
        {
            if (SonarRangeField != null && __state > 0f)
            {
                SonarRangeField.SetValue(__instance, __state);
            }
        }

        private static void CreateBlipsForLinePrefix(object __instance, float range, ref float lineStep)
        {
            if (!IsEligibleSubSonar(__instance))
            {
                return;
            }

            var state = GetOrCreateState(__instance);
            lineStep = SonarTierMath.ComputeAdaptiveLineStep(lineStep, range, state.VanillaBaseRange);
        }

        private static void DrawBlipPrefix(object __instance, ref float __5)
        {
            if (!IsEligibleSubSonar(__instance) || SonarRangeField == null)
            {
                return;
            }

            var state = GetOrCreateState(__instance);
            float activeRange = (float)SonarRangeField.GetValue(__instance)!;
            __5 *= SonarTierMath.ComputeBlipScaleFactor(activeRange, state.VanillaBaseRange);
        }

        private static void SonarUpdatePostfix(object __instance)
        {
            if (!IsEligibleSubSonar(__instance) || SonarCurrentModeProp == null || SonarItemProp == null)
            {
                return;
            }

            object? modeObj = SonarCurrentModeProp.GetValue(__instance);
            if (modeObj == null || Convert.ToInt32(modeObj) != 0) // Mode.Active == 0
            {
                return;
            }

            if (SonarItemProp.GetValue(__instance) is not Item item || item.AiTarget is not { } aiTarget)
            {
                return;
            }

            if (aiTarget.SoundRange <= 0f)
            {
                return;
            }

            var state = GetOrCreateState(__instance);
            float mult = SonarTierMath.ComputeAcousticNoiseMultiplier(state.Tier);
            if (mult <= 1.001f)
            {
                return;
            }

            float cap = Math.Max(aiTarget.MaxSoundRange * 1.35f, 22000f);
            aiTarget.SoundRange = Math.Min(aiTarget.SoundRange * mult, cap);
        }

        private static void SonarCreateGuiPostfix(object __instance)
        {
            if (!IsEligibleSubSonar(__instance) || SonarViewField == null)
            {
                return;
            }

            if (SonarViewField.GetValue(__instance) is not GUICustomComponent sonarView)
            {
                return;
            }

            var state = GetOrCreateState(__instance);
            if (state.TierButton != null)
            {
                return;
            }

            var btn = new GUIButton(
                new RectTransform(new Point(108, 24), sonarView.RectTransform, Anchor.TopLeft)
                {
                    AbsoluteOffset = new Point(8, 8)
                },
                FormatTierButtonLabel(__instance, state),
                Alignment.Center,
                style: "GUIButtonSmall")
            {
                ToolTip = TextManager.Get("eo.sonar.tier.tooltip")
                    .Fallback("Click to cycle sonar range tier: Short / Cruise / Deep."),
                OnClicked = (_, _) =>
                {
                    state.Tier = SonarTierMath.NextTier(state.Tier);
                    UpdateTierButtonLabel(__instance, state);
                    return true;
                }
            };

            state.TierButton = btn;
        }

        private static void DrawSonarPostfix(object __instance, SpriteBatch spriteBatch, Rectangle rect)
        {
            if (!IsEligibleSubSonar(__instance))
            {
                return;
            }

            var state = GetOrCreateState(__instance);
            UpdateTierButtonLabel(__instance, state);

            if (SonarCenterField == null ||
                SonarDisplayScaleProp == null ||
                SonarDisplayRadiusProp == null)
            {
                return;
            }

            Vector2 center = (Vector2)SonarCenterField.GetValue(__instance)!;
            float displayScale = (float)SonarDisplayScaleProp.GetValue(__instance)!;
            float displayRadius = (float)SonarDisplayRadiusProp.GetValue(__instance)!;
            if (displayScale <= 1e-6f || displayRadius <= 5f)
            {
                return;
            }

            // 1. Mid-range (50%) subtle calibration ring
            ShapeExtensions.DrawCircle(spriteBatch, center, displayRadius * 0.5f, 48, Color.LightCyan * 0.16f, 1.5f);

            // 2. Render recent dormant Leviathan macro-echo highlight rings
            DrawRecentMacroContactMarkers(__instance, state, spriteBatch, center, displayScale, displayRadius);

            // 3. Cursor rangefinder (non-overlapping 4-quadrant offset inside sonar disc)
            Vector2 mousePos = PlayerInput.MousePosition;
            Vector2 mouseDelta = mousePos - center;
            float mouseDistPx = mouseDelta.Length();
            if (mouseDistPx <= displayRadius && rect.Contains(mousePos))
            {
                float worldDistMeters = (mouseDistPx / displayScale) / SonarTierMath.PixelsPerMeter;
                string label = string.Format(CultureInfo.InvariantCulture, "{0:0} m", worldDistMeters);
                GUIFont font = GUIStyle.SmallFont;
                Vector2 textSize = font.MeasureString(label, false);

                float x = mouseDelta.X >= 0f ? mousePos.X - textSize.X - 16f : mousePos.X + 14f;
                float y = mouseDelta.Y >= 0f ? mousePos.Y - textSize.Y - 12f : mousePos.Y + 14f;
                x = Math.Clamp(x, rect.X + 4f, Math.Max(rect.X + 4f, rect.Right - textSize.X - 6f));
                y = Math.Clamp(y, rect.Y + 4f, Math.Max(rect.Y + 4f, rect.Bottom - textSize.Y - 6f));

                GUI.DrawString(
                    spriteBatch,
                    new Vector2(x, y),
                    label,
                    Color.LightCyan * 0.92f,
                    Color.Black * 0.65f,
                    backgroundPadding: 3,
                    font: font);
            }
        }

        private static void DrawRecentMacroContactMarkers(
            object sonar,
            SonarInstanceState state,
            SpriteBatch spriteBatch,
            Vector2 center,
            float displayScale,
            float displayRadius)
        {
            if (state.RecentMacroContacts.Count == 0 || SonarGetTransducerPosMethod == null || SonarDisplayOffsetProp == null)
            {
                return;
            }

            double now = Timing.TotalTime;
            Vector2 transducerCenter = (Vector2)SonarGetTransducerPosMethod.Invoke(sonar, null)! +
                                       (Vector2)SonarDisplayOffsetProp.GetValue(sonar)!;

            GUIFont font = GUIStyle.SmallFont;
            string leviTag = TextManager.Get("eo.sonar.macro.leviathan").Fallback("LEVIATHAN ECHO").Value;

            for (int i = state.RecentMacroContacts.Count - 1; i >= 0; i--)
            {
                RecentMacroContact c = state.RecentMacroContacts[i];
                double age = now - c.PingTime;
                if (age > 4.0)
                {
                    state.RecentMacroContacts.RemoveAt(i);
                    continue;
                }

                float alpha = (float)Math.Clamp(1.0 - age / 4.0, 0.0, 1.0);
                Vector2 worldOffset = c.WorldPosition - transducerCenter;
                Vector2 screenPos = center + new Vector2(worldOffset.X, -worldOffset.Y) * displayScale;
                if (Vector2.Distance(screenPos, center) > displayRadius - 6f)
                {
                    continue;
                }

                if (c.Tier == MacroSignatureTier.Leviathan)
                {
                    float ringRadius = 11f + (float)age * 5f;
                    ShapeExtensions.DrawCircle(spriteBatch, screenPos, ringRadius, 20, new Color(255, 175, 70) * (0.65f * alpha), 1.5f);
                    GUI.DrawString(
                        spriteBatch,
                        screenPos + new Vector2(12f, -8f),
                        leviTag,
                        new Color(255, 195, 95) * (0.85f * alpha),
                        Color.Black * (0.50f * alpha),
                        backgroundPadding: 2,
                        font: font);
                }
            }
        }

        private static void SonarPingPostfix(
            object __instance,
            Vector2 pingSource,
            float pingRadius,
            float prevPingRadius,
            float range,
            bool passive)
        {
            if (passive ||
                !EoSettings.EnableExtendedSensors ||
                !EoSettings.EnableMacroEcology ||
                range < 15000f ||
                !IsEligibleSubSonar(__instance) ||
                SonarBlipsField == null ||
                SonarBlipCtor == null ||
                BlipTypeDefault == null)
            {
                return;
            }

            if (SonarBlipsField.GetValue(__instance) is not IList blips)
            {
                return;
            }

            var agents = _pingAgentsBuffer ??= new List<MacroAgentState>(32);
            MacroEcologyManager.GetDormantMacroAgentsSnapshot(agents);
            if (agents.Count == 0)
            {
                return;
            }

            bool useDirectional = SonarUseDirectionalField != null && (bool)SonarUseDirectionalField.GetValue(__instance)!;
            Vector2 pingDirection = SonarPingDirectionField != null ? (Vector2)SonarPingDirectionField.GetValue(__instance)! : Vector2.UnitX;
            float dotThreshold = SonarDirectionalDotField != null ? (float)SonarDirectionalDotField.GetValue(__instance)! : 0.85f;

            var state = GetOrCreateState(__instance);
            double now = Timing.TotalTime;

            for (int i = 0; i < agents.Count; i++)
            {
                MacroAgentState agent = agents[i];
                if (!MacroAgentMath.IsMacroEchoDetectable(
                        in agent,
                        pingSource,
                        prevPingRadius,
                        pingRadius,
                        range,
                        useDirectional,
                        pingDirection,
                        dotThreshold))
                {
                    continue;
                }

                int blipCount = agent.Tier == MacroSignatureTier.Leviathan ? 3 : 2;
                float blipScale = agent.Tier == MacroSignatureTier.Leviathan ? 1.55f : 1.05f;

                for (int b = 0; b < blipCount; b++)
                {
                    // Deterministic low-frequency jitter offset based on EntityId and index
                    uint hash = (uint)(agent.EntityId * 73856093 ^ (b + 1) * 19349663);
                    float angle = (hash % 360u) * (MathF.PI / 180f);
                    float radius = 90f + (hash % 180u);
                    Vector2 jitter = b == 0 ? Vector2.Zero : new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;

                    object blip = SonarBlipCtor.Invoke(new[]
                    {
                        (object)(agent.Position + jitter),
                        2.5f,
                        blipScale,
                        BlipTypeDefault
                    });
                    blips.Add(blip);
                }

                UpdateRecentMacroContact(state, agent, now);
            }
        }

        private static void UpdateRecentMacroContact(SonarInstanceState state, in MacroAgentState agent, double now)
        {
            for (int i = 0; i < state.RecentMacroContacts.Count; i++)
            {
                if (state.RecentMacroContacts[i].EntityId == agent.EntityId)
                {
                    state.RecentMacroContacts[i] = new RecentMacroContact
                    {
                        EntityId = agent.EntityId,
                        WorldPosition = agent.Position,
                        Tier = agent.Tier,
                        PingTime = now
                    };
                    return;
                }
            }

            if (state.RecentMacroContacts.Count < 16)
            {
                state.RecentMacroContacts.Add(new RecentMacroContact
                {
                    EntityId = agent.EntityId,
                    WorldPosition = agent.Position,
                    Tier = agent.Tier,
                    PingTime = now
                });
            }
        }

        private static void UpdateTierButtonLabel(object sonar, SonarInstanceState state)
        {
            if (state.TierButton == null) { return; }
            string nextText = FormatTierButtonLabel(sonar, state);
            if (!string.Equals(state.TierButton.Text.Value, nextText, StringComparison.Ordinal))
            {
                state.TierButton.Text = nextText;
            }
        }

        private static string FormatTierButtonLabel(object sonar, SonarInstanceState state)
        {
            float baseRange = state.VanillaBaseRange > 0f ? state.VanillaBaseRange : 10000f;
            float rangePx = SonarTierMath.ComputeTierRange(baseRange, state.Tier, EoSettings.SonarRangeMult);
            float meters = SonarTierMath.PixelsToMeters(rangePx);

            string tierName = state.Tier switch
            {
                SonarRangeTier.TacticalShort => TextManager.Get("eo.sonar.tier.short").Fallback("SHORT").Value,
                SonarRangeTier.CruiseMedium => TextManager.Get("eo.sonar.tier.medium").Fallback("CRUISE").Value,
                SonarRangeTier.DeepLong => TextManager.Get("eo.sonar.tier.long").Fallback("DEEP").Value,
                _ => "CRUISE"
            };

            return string.Format(CultureInfo.InvariantCulture, "{0} {1:0}m", tierName, meters);
        }

        private static IEnumerable<CodeInstruction> SonarPingTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = new List<CodeInstruction>(instructions);
            MethodInfo? getCellsMethod = AccessTools.Method(typeof(Level), nameof(Level.GetCells), new[] { typeof(Vector2), typeof(int) });
            MethodInfo? computeDepthMethod = AccessTools.Method(typeof(SonarTierMath), nameof(SonarTierMath.ComputeGridDepth), new[] { typeof(float) });

            if (getCellsMethod == null || computeDepthMethod == null)
            {
                EoLog.Warn("[EuropaOdyssey] SonarPingTranspiler: failed to resolve Level.GetCells or ComputeGridDepth.");
                return list;
            }

            int replaced = 0;
            for (int i = 1; i < list.Count; i++)
            {
                if ((list[i].opcode == OpCodes.Callvirt || list[i].opcode == OpCodes.Call) &&
                    Equals(list[i].operand, getCellsMethod) &&
                    list[i - 1].opcode == OpCodes.Ldc_I4_7)
                {
                    var loadRange = new CodeInstruction(OpCodes.Ldarg_S, (byte)6);
                    loadRange.labels.AddRange(list[i - 1].labels);
                    loadRange.blocks.AddRange(list[i - 1].blocks);

                    var callCompute = new CodeInstruction(OpCodes.Call, computeDepthMethod);

                    list.RemoveAt(i - 1);
                    list.Insert(i - 1, loadRange);
                    list.Insert(i, callCompute);
                    replaced++;
                    break;
                }
            }

            if (replaced > 0)
            {
                SensorTelemetry.SonarPingTranspilerPatched = true;
            }
            else
            {
                EoLog.Warn("[EuropaOdyssey] SonarPingTranspiler: could not find ldc.i4.7 before Level.GetCells.");
            }

            return list;
        }

        private static IEnumerable<CodeInstruction> SteeringHudTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = new List<CodeInstruction>(instructions);
            MethodInfo? rangeGetter = SonarType != null ? AccessTools.PropertyGetter(SonarType, "Range") : null;
            MethodInfo? replacement = AccessTools.Method(typeof(SonarPatches), nameof(GetEffectiveSteeringRange), new[] { typeof(object) });

            if (rangeGetter == null || replacement == null)
            {
                EoLog.Warn("[EuropaOdyssey] SteeringHudTranspiler: failed to resolve Sonar.get_Range.");
                return list;
            }

            int replaced = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if ((list[i].opcode == OpCodes.Callvirt || list[i].opcode == OpCodes.Call) &&
                    Equals(list[i].operand, rangeGetter))
                {
                    list[i].opcode = OpCodes.Call;
                    list[i].operand = replacement;
                    replaced++;
                }
            }

            if (replaced > 0)
            {
                SensorTelemetry.SteeringTranspilerPatched = true;
            }
            else
            {
                EoLog.Warn("[EuropaOdyssey] SteeringHudTranspiler: could not find Sonar.get_Range call.");
            }

            return list;
        }
    }
}
#endif
