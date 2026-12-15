#if CLIENT
using System;
using System.Globalization;
using Barotrauma;
using Barotrauma.Items.Components;
using EuropaOdyssey.Config;
using EuropaOdyssey.Core;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace EuropaOdyssey.Sensors
{
    /// <summary>
    /// Client-only smooth scroll-wheel optical zoom and bottom-center rangefinder/bearing HUD
    /// for periscopes and fixed submarine turrets (ItemPrefab.FocusOnSelected).
    /// Temporarily scales Camera.DefaultZoom / Camera.MinZoom in MoveCamera and restores in Finalizer.
    /// </summary>
    public static class PeriscopePatches
    {
        private struct CameraZoomScope
        {
            public float OriginalDefaultZoom;
            public float OriginalMinZoom;
            public bool Scaled;
        }

        private static float _targetOpticalZoom = PeriscopeZoomMath.DefaultOpticalZoom;
        private static float _currentOpticalZoom = PeriscopeZoomMath.DefaultOpticalZoom;
        private static ushort _lastViewTargetId;

        public static void Apply(Harmony harmony)
        {
            var moveCamera = AccessTools.Method(typeof(Camera), nameof(Camera.MoveCamera));
            if (moveCamera != null)
            {
                harmony.Patch(
                    moveCamera,
                    prefix: new HarmonyMethod(typeof(PeriscopePatches), nameof(MoveCameraPrefix)),
                    finalizer: new HarmonyMethod(typeof(PeriscopePatches), nameof(MoveCameraFinalizer)));
            }
            else
            {
                EoLog.Warn("[EuropaOdyssey] PeriscopePatches: Camera.MoveCamera not found.");
            }

            var offsetMult = AccessTools.Method(typeof(Item), nameof(Item.GetOffsetOnSelectedMultiplierFromComponents));
            if (offsetMult != null)
            {
                harmony.Patch(
                    offsetMult,
                    postfix: new HarmonyMethod(typeof(PeriscopePatches), nameof(GetOffsetOnSelectedPostfix)));
            }
            else
            {
                EoLog.Warn("[EuropaOdyssey] PeriscopePatches: Item.GetOffsetOnSelectedMultiplierFromComponents not found.");
            }

            var controllerDrawHud = AccessTools.Method(typeof(Controller), nameof(Controller.DrawHUD));
            if (controllerDrawHud != null)
            {
                harmony.Patch(
                    controllerDrawHud,
                    postfix: new HarmonyMethod(typeof(PeriscopePatches), nameof(ControllerDrawHudPostfix)));
            }
            else
            {
                EoLog.Warn("[EuropaOdyssey] PeriscopePatches: Controller.DrawHUD not found.");
            }

            SensorTelemetry.PeriscopePatchesInstalled = true;
        }

        private static bool TryGetActivePeriscopeItem(out Item? viewItem)
        {
            viewItem = null;
            if (!EoSettings.EnableExtendedSensors || !EoSettings.EnableOpticalPeriscope)
            {
                return false;
            }

            if (Screen.Selected != GameMain.GameScreen || GUI.PauseMenuOpen || GUI.SettingsMenuOpen)
            {
                return false;
            }

            Character? controlled = Character.Controlled;
            if (controlled == null || controlled.Removed || controlled.IsDead)
            {
                return false;
            }

            if (controlled.ViewTarget is Item item && !item.Removed && item.Prefab?.FocusOnSelected == true)
            {
                viewItem = item;
                return true;
            }

            return false;
        }

        private static void MoveCameraPrefix(Camera __instance, float deltaTime, bool allowZoom, out CameraZoomScope __state)
        {
            __state = new CameraZoomScope
            {
                OriginalDefaultZoom = __instance.DefaultZoom,
                OriginalMinZoom = __instance.MinZoom,
                Scaled = false
            };

            if (!TryGetActivePeriscopeItem(out Item? viewItem) || viewItem == null)
            {
                _lastViewTargetId = 0;
                _targetOpticalZoom = PeriscopeZoomMath.DefaultOpticalZoom;
                _currentOpticalZoom = PeriscopeZoomMath.SmoothApproach(_currentOpticalZoom, PeriscopeZoomMath.DefaultOpticalZoom, deltaTime, 12f);
                SensorTelemetry.LastPeriscopeOpticalZoom = _currentOpticalZoom;
                return;
            }

            if (_lastViewTargetId != viewItem.ID)
            {
                _lastViewTargetId = viewItem.ID;
                _targetOpticalZoom = PeriscopeZoomMath.DefaultOpticalZoom;
            }

            if (allowZoom && GUI.MouseOn == null && GUI.KeyboardDispatcher?.Subscriber == null)
            {
                if (PlayerInput.MidButtonClicked())
                {
                    _targetOpticalZoom = PeriscopeZoomMath.DefaultOpticalZoom;
                }
                else
                {
                    int scroll = PlayerInput.ScrollWheelSpeed;
                    if (scroll != 0)
                    {
                        _targetOpticalZoom = PeriscopeZoomMath.ApplyScrollDelta(_targetOpticalZoom, scroll);
                    }
                }
            }

            _currentOpticalZoom = PeriscopeZoomMath.SmoothApproach(_currentOpticalZoom, _targetOpticalZoom, deltaTime, 10f);
            SensorTelemetry.LastPeriscopeOpticalZoom = _currentOpticalZoom;

            if (MathF.Abs(_currentOpticalZoom - 1.0f) > 0.002f)
            {
                __instance.DefaultZoom = Math.Max(0.25f, __instance.DefaultZoom * _currentOpticalZoom);
                __instance.MinZoom = Math.Max(0.25f, __instance.MinZoom * _currentOpticalZoom);
                __state.Scaled = true;
            }
        }

        private static void MoveCameraFinalizer(Camera __instance, CameraZoomScope __state)
        {
            if (__state.Scaled)
            {
                __instance.DefaultZoom = __state.OriginalDefaultZoom;
                __instance.MinZoom = __state.OriginalMinZoom;
            }
        }

        private static void GetOffsetOnSelectedPostfix(Item __instance, ref float __result)
        {
            if (!TryGetActivePeriscopeItem(out Item? viewItem) || viewItem != __instance)
            {
                return;
            }

            float scoutMult = PeriscopeZoomMath.ComputeScoutOffsetMultiplier(_currentOpticalZoom);
            if (scoutMult > 1.001f)
            {
                __result *= scoutMult;
            }
        }

        private static void ControllerDrawHudPostfix(SpriteBatch spriteBatch, Character character)
        {
            if (character == null || character != Character.Controlled)
            {
                return;
            }

            if (!TryGetActivePeriscopeItem(out Item? viewItem) || viewItem == null)
            {
                return;
            }

            Camera? cam = GameMain.GameScreen?.Cam;
            if (cam == null)
            {
                return;
            }

            Vector2 cursorWorld = cam.ScreenToWorld(PlayerInput.MousePosition);
            (float meters, float bearingDeg) = PeriscopeZoomMath.ComputeRangeAndBearing(viewItem.WorldPosition, cursorWorld);

            string opticsLabel = TextManager.Get("eo.periscope.optics").Fallback("OPTICS").Value;
            string rangeLabel = TextManager.Get("eo.periscope.range").Fallback("RNG").Value;
            string bearingLabel = TextManager.Get("eo.periscope.bearing").Fallback("BRG").Value;

            string hudText = string.Format(
                CultureInfo.InvariantCulture,
                "{0} {1:0.00}×  |  {2} {3:0}m  |  {4} {5:000}°",
                opticsLabel,
                _currentOpticalZoom,
                rangeLabel,
                meters,
                bearingLabel,
                bearingDeg);

            GUIFont font = GUIStyle.SmallFont;
            Vector2 textSize = font.MeasureString(hudText, false);
            Point res = cam.Resolution;
            float centerX = res.X * 0.5f;
            float topY = res.Y - Math.Max(110f, res.Y * 0.14f);

            GUI.DrawString(
                spriteBatch,
                new Vector2(centerX - textSize.X * 0.5f, topY),
                hudText,
                Color.LightCyan * 0.94f,
                Color.Black * 0.65f,
                backgroundPadding: 5,
                font: font);

            // Compact optical zoom indicator bar directly below the HUD text
            float barWidth = 180f;
            float barY = topY + textSize.Y + 9f;
            float barLeft = centerX - barWidth * 0.5f;
            float barRight = barLeft + barWidth;
            ShapeExtensions.DrawLine(spriteBatch, barLeft, barY, barRight, barY, Color.LightCyan * 0.30f, 3f);

            float t = (_currentOpticalZoom - PeriscopeZoomMath.MinOpticalZoom) /
                      (PeriscopeZoomMath.MaxOpticalZoom - PeriscopeZoomMath.MinOpticalZoom);
            float markerX = MathHelper.Lerp(barLeft, barRight, Math.Clamp(t, 0f, 1f));
            float neutralX = MathHelper.Lerp(barLeft, barRight,
                (1.0f - PeriscopeZoomMath.MinOpticalZoom) / (PeriscopeZoomMath.MaxOpticalZoom - PeriscopeZoomMath.MinOpticalZoom));

            ShapeExtensions.DrawLine(spriteBatch, neutralX, barY - 4f, neutralX, barY + 4f, Color.White * 0.55f, 1.5f);
            ShapeExtensions.DrawLine(spriteBatch, markerX, barY - 5f, markerX, barY + 5f, Color.Cyan, 3f);
        }
    }
}
#endif
