using System;
using System.Globalization;
using System.Text;
using Barotrauma;
using Barotrauma.Networking;
using Barotrauma.Plugins;
using EuropaOdyssey.Config;
using EuropaOdyssey.Ecology;
using EuropaOdyssey.LevelGen;
using EuropaOdyssey.Sensors;
using Microsoft.Xna.Framework;

namespace EuropaOdyssey.Core
{
    /// <summary>
    /// F3 console diagnostics and quick-control commands (eo_status, eo_preset, eo_perf).
    /// Zero Client-only TypeRefs so both Client and DedicatedServer compile cleanly.
    /// </summary>
    public static class EoConsoleCommands
    {
        private static readonly string[] CommandNames =
        {
            "eo_status",
            "eo_preset",
            "eo_perf"
        };

        private static IDebugConsole? _console;
        private static bool _registered;

        public static void Register(IDebugConsole? console)
        {
            if (_registered || console == null) { return; }
            _console = console;
            _registered = true;

            RegisterOne(
                "eo_status",
                "Prints EuropaOdyssey module toggles, active balance multipliers, and current sector info.",
                CommandFlags.DoNotRelayToServer,
                OnStatusCommand,
                null);

            RegisterOne(
                "eo_preset",
                "Switches EuropaOdyssey balance preset: eo_preset <life|hardcore|relaxed>.",
                CommandFlags.None,
                OnPresetCommand,
                () => new[] { new[] { "life", "hardcore", "relaxed" } });

            RegisterOne(
                "eo_perf",
                "Prints EuropaOdyssey Level.Generate timing, transpiler coverage, and wall chunk culling stats.",
                CommandFlags.DoNotRelayToServer,
                OnPerfCommand,
                null);
        }

        private static void RegisterOne(
            string command,
            string help,
            CommandFlags flags,
            IDebugConsole.OnCommandExecutedDelegate onExecuted,
            Func<string[][]>? getValidArgs)
        {
            if (_console == null) { return; }
#if CLIENT
            _console.RegisterCommand(command, help, flags, onExecuted, getValidArgs);
#elif SERVER
            _console.RegisterCommand(
                command,
                help,
                flags,
                onExecuted,
                (client, _, args) =>
                {
                    if (client != null &&
                        !client.Permissions.HasFlag(ClientPermissions.ManageRound) &&
                        !client.Permissions.HasFlag(ClientPermissions.ConsoleCommands))
                    {
                        _console?.AddWarning($"[EuropaOdyssey] Client '{client.Name}' lacks ManageRound/ConsoleCommands permission.");
                        return;
                    }
                    onExecuted(args);
                },
                getValidArgs);
#endif
        }

        public static void Deregister()
        {
            if (!_registered || _console == null) { return; }
            foreach (string cmd in CommandNames)
            {
                try
                {
                    _console.DeregisterCommand(cmd);
                }
                catch
                {
                    // Ignore if already deregistered during shutdown
                }
            }
            _registered = false;
            _console = null;
        }

        private static void OnStatusCommand(string[] args)
        {
            if (_console == null) { return; }

            var sb = new StringBuilder();
            sb.AppendLine("=== EuropaOdyssey Status ===");
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "Modules: BigSectors={0}, BalanceSliders={1}, ExtendedSensors={2}, OpticalPeriscope={3}, MacroEcology={4}, AbyssBasin={5}, AnchorSave(P3-4)={6}",
                EoSettings.EnableBigSectors,
                EoSettings.EnableBalanceSliders,
                EoSettings.EnableExtendedSensors,
                EoSettings.EnableOpticalPeriscope,
                EoSettings.EnableMacroEcology,
                EoSettings.EnableAbyssBossBasin,
                EoSettings.EnableAnchorSave));

            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "Sliders: Fuel={0:0.00}x (Eff {1:0.00}x, Camp {2:0.00}x), Deterioration={3:0.00}x, Cruise={4:0.00}x, Monsters={5:0.00}x, Sector={6:0.00}x, Sonar(P2)={7:0.00}x, Loot={8:0.00}x",
                EoSettings.FuelConsumptionMult,
                EoSettings.GetCurrentEffectiveFuelMultiplier(),
                EoSettings.GetCurrentCampaignFuelMultiplier(),
                EoSettings.NaturalDeteriorationMult,
                EoSettings.CruiseSpeedMult,
                EoSettings.AmbientMonsterDensity,
                EoSettings.SectorScaleMult,
                EoSettings.SonarRangeMult,
                EoSettings.RoutineLootMult));

            if (Level.Loaded != null)
            {
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "Active Level: Type={0}, Size={1}x{2}, ParamsHeight={3}, Seed={4}",
                    Level.Loaded.Type,
                    Level.Loaded.Size.X,
                    Level.Loaded.Size.Y,
                    Level.Loaded.GenerationParams?.Height ?? 0,
                    Level.Loaded.Seed));
                var basin = AbyssBasinContext.Current;
                sb.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "Abyss Boss Basin: Active={0}, Center=({1},{2}), Size={3}x{4}",
                    basin.IsActive,
                    basin.Center.X,
                    basin.Center.Y,
                    basin.Bounds.Width,
                    basin.Bounds.Height));
            }
            else
            {
                sb.AppendLine("Active Level: <none>");
            }

            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "Sensors: SonarPatched={0} (Tier={1}, LastRange={2:0}m), PeriscopePatched={3} (Zoom={4:0.00}x)",
                SensorTelemetry.SonarPatchesInstalled,
                SensorTelemetry.LastActiveSonarTier,
                SensorTelemetry.LastActiveSonarRangeMeters,
                SensorTelemetry.PeriscopePatchesInstalled,
                SensorTelemetry.LastPeriscopeOpticalZoom));

            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "A-Life MacroEcology: Host={0}, Tracked={1}, Dormant={2}, Leviathans={3}, ClientSynced={4}, WakeupTeleports={5}",
                MacroEcologyManager.IsAuthoritativeHost ? "Server/SP" : "Client",
                MacroEcologyTelemetry.TrackedCount,
                MacroEcologyTelemetry.DormantCount,
                MacroEcologyTelemetry.LeviathanCount,
                MacroEcologyTelemetry.ClientSyncedCount,
                MacroEcologyTelemetry.WakeupSyncCount));

            _console.NewMessage(sb.ToString().TrimEnd(), Color.LightSkyBlue);
        }

        private static void OnPresetCommand(string[] args)
        {
            if (_console == null) { return; }

            if (args.Length == 0 || !EoPresetCatalog.TryParse(args[0], out EoPreset preset))
            {
                _console.AddWarning("Usage: eo_preset <life|hardcore|relaxed>");
                return;
            }

            EoSettings.ApplyPreset(preset, saveImmediately: true);
            var v = EoPresetCatalog.Get(preset);
            _console.NewMessage(string.Format(
                CultureInfo.InvariantCulture,
                "[EuropaOdyssey] Applied preset '{0}': Fuel={1:0.00}x, Det={2:0.00}x, Cruise={3:0.00}x, Monsters={4:0.00}x, Sector={5:0.00}x, Sonar={6:0.00}x, Loot={7:0.00}x",
                preset,
                v.FuelConsumptionMult,
                v.NaturalDeteriorationMult,
                v.CruiseSpeedMult,
                v.AmbientMonsterDensity,
                v.SectorScaleMult,
                v.SonarRangeMult,
                v.RoutineLootMult), Color.LightGreen);
        }

        private static void OnPerfCommand(string[] args)
        {
            if (_console == null) { return; }

            var sb = new StringBuilder();
            sb.AppendLine("=== EuropaOdyssey Performance ===");
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "Level.Generate: Total={0:F1}ms, OptEnabled={1}, TranspilerSites={2}, Cells={3}, Overlap={4:F2}ms, SolidEdges={5:F2}ms, CavePart={6:F2}ms",
                LevelGenTelemetry.LastTotalMs,
                LevelGenTelemetry.LastOptEnabled,
                LevelGenTelemetry.TranspilerSitesPatched,
                LevelGenTelemetry.LastCellCount,
                LevelGenTelemetry.LastOverlapCheckMs,
                LevelGenTelemetry.LastSolidEdgeMs,
                LevelGenTelemetry.LastCavePartitionMs));
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "Sector Size: Orig={0}x{1} -> Scaled={2}x{3} (Seed={4})",
                LevelGenTelemetry.LastOriginalSize.X,
                LevelGenTelemetry.LastOriginalSize.Y,
                LevelGenTelemetry.LastScaledSize.X,
                LevelGenTelemetry.LastScaledSize.Y,
                string.IsNullOrEmpty(LevelGenTelemetry.LastSeed) ? "<none>" : LevelGenTelemetry.LastSeed));
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "Wall Chunking: Active={0}, VisibleChunks={1}/{2}, VisibleTris={3}/{4}",
                WallRenderTelemetry.ChunkingActive,
                WallRenderTelemetry.VisibleChunks,
                WallRenderTelemetry.TotalChunks,
                WallRenderTelemetry.VisibleTriangles,
                WallRenderTelemetry.TotalTriangles));
            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "Sensor Transpilers & A-Life: SonarPing={0}, Steering={1}, MacroTracked={2}, Dormant={3}, Wakeups={4}",
                SensorTelemetry.SonarPingTranspilerPatched,
                SensorTelemetry.SteeringTranspilerPatched,
                MacroEcologyTelemetry.TrackedCount,
                MacroEcologyTelemetry.DormantCount,
                MacroEcologyTelemetry.WakeupSyncCount));

            _console.NewMessage(sb.ToString().TrimEnd(), Color.LightCyan);
        }
    }
}
