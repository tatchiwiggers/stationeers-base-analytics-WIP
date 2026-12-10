using System.Threading;
using BaseAnalytics.Core;

namespace BaseAnalytics
{
    /// <summary>Hands the latest BaseState from the simulation thread to the UI and the web server.</summary>
    public static class Shared
    {
        static BaseState _latest;
        static string _stateJson, _historyJson;
        static long _jsonSeq = -1, _historyJsonSeq = -1;
        static readonly object _jsonLock = new object();

        public static BaseState Latest => Volatile.Read(ref _latest);

        public static void Publish(BaseState state) => Volatile.Write(ref _latest, state);

        public static void Clear() => Volatile.Write(ref _latest, null);

        /// <summary>JSON for the latest state, built once per state.</summary>
        public static string StateJson()
        {
            var st = Latest;
            if (st == null) return "{\"inWorld\":false,\"version\":\"" + Plugin.Version + "\"}";
            lock (_jsonLock)
            {
                if (_jsonSeq != st.Sequence)
                {
                    _stateJson = Core.StateJson.State(st, Plugin.Version);
                    _jsonSeq = st.Sequence;
                }
                return _stateJson;
            }
        }

        public static string HistoryJson()
        {
            var st = Latest;
            if (st == null) return "{\"points\":[],\"columns\":[]}";
            lock (_jsonLock)
            {
                if (_historyJsonSeq != st.Sequence)
                {
                    _historyJson = Core.StateJson.History(st);
                    _historyJsonSeq = st.Sequence;
                }
                return _historyJson;
            }
        }
    }
}
