using System;
using System.Collections.Concurrent;

namespace DBHelper.Runtime
{
    /// <summary>مخزن أفعال إرفاق الأبناء بالآباء</summary>
    internal static class __ParentChildRegistryCache
    {
        private static readonly ConcurrentDictionary<(Type Parent, Type Child), Delegate> __map = new();

        public static void Register<TParent, TChild>(Action<TParent, TChild> action)
            where TParent : class where TChild : class
        {
            ArgumentNullException.ThrowIfNull(action);
            __map[(typeof(TParent), typeof(TChild))] = action;
        }

        public static Action<TParent, TChild>? Get<TParent, TChild>()
            where TParent : class where TChild : class
            => __map.TryGetValue((typeof(TParent), typeof(TChild)), out var d)
                ? (Action<TParent, TChild>)d
                : null;
    }
}
