using System;
using BaseAnalytics.Core;

namespace BaseAnalytics
{
    /// <summary>
    /// One "find it" marker shown in game. Set from the dashboard (web server thread), drawn by the
    /// Overlay (main thread). Expires on its own, or when the player reaches it.
    /// </summary>
    public static class Marker
    {
        public const double Seconds = 180;
        static readonly object _lock = new object();
        static Vec3 _pos;
        static string _label = "";
        static DateTime _until = DateTime.MinValue;

        public static void Set(Vec3 pos, string label)
        {
            if (string.IsNullOrWhiteSpace(label)) label = "Here";
            if (label.Length > 60) label = label.Substring(0, 60);
            lock (_lock) { _pos = pos; _label = label; _until = DateTime.UtcNow.AddSeconds(Seconds); }
        }

        public static void Clear()
        {
            lock (_lock) _until = DateTime.MinValue;
        }

        public static bool TryGet(out Vec3 pos, out string label)
        {
            lock (_lock)
            {
                pos = _pos;
                label = _label;
                return DateTime.UtcNow < _until;
            }
        }
    }
}
