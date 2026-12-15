#if SERVER
using Barotrauma;
using Barotrauma.Plugins;
using EuropaOdyssey.Config;
using EuropaOdyssey.Ecology;
using EuropaOdyssey.Protocol;

namespace EuropaOdyssey.Net
{
    /// <summary>
    /// Server-side IGameNetwork broadcaster for dormant A-Life macro monster echoes (~1 Hz).
    /// </summary>
    public static class EoServerNet
    {
        private const float BroadcastIntervalSeconds = 1.00f;

        private static IGameNetwork? _network;
        private static ISimpleHookService? _hooks;
        private static PluginOnPostUpdateDelegate? _postUpdateHook;
        private static float _broadcastAccum;
        private static bool _registered;

        public static void Register(IGameNetwork? network, ISimpleHookService? hooks)
        {
            if (_registered || network == null || hooks == null)
            {
                return;
            }

            _registered = true;
            _network = network;
            _hooks = hooks;
            _broadcastAccum = 0f;
            _postUpdateHook = OnServerPostUpdate;
            hooks.RegisterHook(_postUpdateHook);
        }

        public static void Dispose()
        {
            if (_hooks != null && _postUpdateHook != null)
            {
                _hooks.DeregisterHook(_postUpdateHook);
            }

            _registered = false;
            _network = null;
            _hooks = null;
            _postUpdateHook = null;
            _broadcastAccum = 0f;
        }

        private static void OnServerPostUpdate(float deltaTime)
        {
            if (!_registered || _network == null || !MacroEcologyManager.IsRoundActive || Level.Loaded == null)
            {
                return;
            }

            _broadcastAccum += deltaTime;
            if (_broadcastAccum < BroadcastIntervalSeconds)
            {
                return;
            }
            _broadcastAccum = 0f;

            if (!EoSettings.EnableMacroEcology)
            {
                return;
            }

            EoMacroEchoSnapshot snapshot = MacroEcologyManager.BuildSnapshot();
            _network.Broadcast(EoNetHeader.MacroEchoSnapshot, snapshot);
        }
    }
}
#endif
