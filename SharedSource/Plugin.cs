using System;
using Barotrauma;
using Barotrauma.Plugins;
using EuropaOdyssey.Config;
using EuropaOdyssey.Core;
using EuropaOdyssey.Ecology;
using EuropaOdyssey.LevelGen;
using EuropaOdyssey.Protocol;
#if CLIENT
using EuropaOdyssey.Net;
using EuropaOdyssey.UI;
#elif SERVER
using EuropaOdyssey.Net;
#endif

namespace EuropaOdyssey
{
    /// <summary>
    /// Official Barotrauma C# plugin entry point for EuropaOdyssey (Client and DedicatedServer).
    /// </summary>
    public sealed class Plugin : IBarotraumaPlugin
    {
        private bool _disposed;
        private ISettingsService? _settingsService;
        private ISimpleHookService? _hookService;
        private IGameNetwork? _gameNetwork;

        public void Init()
        {
            IDebugConsole? debugConsole = null;
            try
            {
                debugConsole = PluginServiceProvider.GetService<IDebugConsole>();
            }
            catch
            {
                // Ignore if debug console service is unavailable in a stripped host
            }
            EoLog.Initialize(debugConsole);

            try
            {
                _settingsService = PluginServiceProvider.GetService<ISettingsService>();
            }
            catch
            {
                _settingsService = null;
            }

            EoSettings.Initialize(_settingsService);

            try
            {
                _hookService = PluginServiceProvider.GetService<ISimpleHookService>();
            }
            catch
            {
                _hookService = null;
            }

            try
            {
                _gameNetwork = PluginServiceProvider.GetService<IGameNetwork>();
                _gameNetwork?.RegisterNetworkHeaders<EoNetHeader>();
            }
            catch (Exception ex)
            {
                EoLog.Warn($"[EuropaOdyssey] Network header registration skipped/failed: {ex.Message}");
                _gameNetwork = null;
            }

            MacroEcologyManager.Initialize(_hookService);

#if CLIENT
            EoClientNet.Register(_gameNetwork);
            if (_settingsService != null)
            {
                EoSettingsUi.Attach(_settingsService);
            }
#elif SERVER
            EoServerNet.Register(_gameNetwork, _hookService);
#endif

            try
            {
                var harmony = PluginServiceProvider.GetService<IHarmonyProvider>();
                EoHarmonyPatches.Apply(harmony);
            }
            catch (Exception ex)
            {
                EoLog.Error("[EuropaOdyssey] Failed to initialize Harmony patches.", ex);
            }

            EoConsoleCommands.Register(debugConsole);
        }

        public void OnContentLoaded()
        {
        }

        public void Dispose()
        {
            if (_disposed) { return; }
            _disposed = true;

            EoConsoleCommands.Deregister();
            EoHarmonyPatches.Unpatch();

#if CLIENT
            EoClientNet.Dispose();
            if (_settingsService != null)
            {
                EoSettingsUi.Detach(_settingsService);
            }
#elif SERVER
            EoServerNet.Dispose();
#endif
            MacroEcologyManager.Dispose();
            AbyssBasinContext.Reset();
            EoSettings.Dispose();
            EoLog.Dispose();
            _settingsService = null;
            _hookService = null;
            _gameNetwork = null;
        }
    }
}
