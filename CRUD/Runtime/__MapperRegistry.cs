using Microsoft.Data.SqlClient;
using System;
using System.Collections.Concurrent;

namespace DBHelper.Runtime
{
    /// <summary>مخزن المابرز المولّدة</summary>
    internal static class __MapperRegistry
    {
        private static readonly ConcurrentDictionary<Type, Delegate> __map = new();

        public static void Register<T>(Func<SqlDataReader, T> mapper) where T : class
        {
            ArgumentNullException.ThrowIfNull(mapper);
            __map[typeof(T)] = mapper;
        }

        public static Func<SqlDataReader, T>? Get<T>() where T : class
            => __map.TryGetValue(typeof(T), out var d) ? (Func<SqlDataReader, T>)d : null;

        public static Func<SqlDataReader, T> GetRequired<T>() where T : class
        {
            var mapper = Get<T>();
            if (mapper is not null) return mapper;
            throw new InvalidOperationException(
                $"Mapper for {typeof(T).Name} is not registered. " +
                $"Add [GenerateMappersFor(typeof({typeof(T).Name}))] to a partial class in your project and rebuild.");
        }
    }

}
