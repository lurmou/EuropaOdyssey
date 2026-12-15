#if CLIENT
using Barotrauma.Plugins;
using EuropaOdyssey.Ecology;
using EuropaOdyssey.Protocol;

namespace EuropaOdyssey.Net
{
    /// <summary>
    /// Client-side IGameNetwork receiver for dormant A-Life macro monster echoes.
    /// </summary>
    public static class EoClientNet
    {
        private static bool _registered;

        public static void Register(IGameNetwork? network)
        {
            if (_registered || network == null)
            {
                return;
            }

            _registered = true;
            network.RegisterHandler<EoNetHeader, EoMacroEchoSnapshot>(
                EoNetHeader.MacroEchoSnapshot,
                OnMacroEchoSnapshot);
        }

        public static void Dispose()
        {
            _registered = false;
        }

        private static void OnMacroEchoSnapshot(EoMacroEchoSnapshot data)
        {
            MacroEcologyManager.ReceiveClientSnapshot(in data);
        }
    }
}
#endif
