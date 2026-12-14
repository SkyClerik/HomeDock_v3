using System;
using System.Collections.Generic;

namespace HomeDockGlobal
{
    public static class EventBus
    {
        private static readonly Dictionary<Type, List<Delegate>> _subs = new Dictionary<Type, List<Delegate>>();

        public static void Subscribe<T>(Action<T> handler)
        {
            Type t = typeof(T);
            if (!_subs.ContainsKey(t)) _subs[t] = new List<Delegate>();
            _subs[t].Add(handler);
        }

        public static void Publish<T>(T data)
        {
            Type t = typeof(T);
            if (!_subs.ContainsKey(t)) return;

            List<Delegate> list = new List<Delegate>(_subs[t]);
            for (int i = 0; i < list.Count; i++)
            {
                Action<T>? act = list[i] as Action<T>;
                if (act != null) act.Invoke(data);
            }
        }
    }
}
