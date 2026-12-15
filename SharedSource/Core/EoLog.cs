using System;
using Barotrauma.Plugins;
using Microsoft.Xna.Framework;

namespace EuropaOdyssey.Core
{
    internal static class EoLog
    {
        private static IDebugConsole? _console;

        public static void Initialize(IDebugConsole? console)
        {
            _console = console;
        }

        public static void Dispose()
        {
            _console = null;
        }

        public static void Info(string message, Color? color = null)
        {
            _console?.NewMessage(message, color);
        }

        public static void Warn(string message)
        {
            _console?.AddWarning(message);
        }

        public static void Error(string message, Exception? ex = null)
        {
            _console?.ThrowError(message, ex);
        }
    }
}
