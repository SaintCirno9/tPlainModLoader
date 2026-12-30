using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TPML.Core.Logging;

namespace TPML.Content.Engine
{
    internal sealed class GlobalHooks<T> where T : ModType
    {
        private readonly Dictionary<string, T[]> _overrides = new Dictionary<string, T[]>();
        private readonly ConcurrentDictionary<(string, int), T[]> _filtered = new ConcurrentDictionary<(string, int), T[]>();
        private readonly Func<T, int, bool> _applies;
        private readonly bool _hasFilter;

        internal GlobalHooks(T[] globals, Func<T, int, bool> applies)
        {
            _applies = applies;
            var groups = new Dictionary<string, List<T>>();
            foreach (T global in globals)
            {
                foreach (MethodInfo method in global.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public))
                {
                    if (method.DeclaringType == typeof(T) || method.GetBaseDefinition().DeclaringType != typeof(T))
                        continue;
                    if (method.Name == "AppliesToType")
                        _hasFilter = true;
                    if (!groups.TryGetValue(method.Name, out var entries))
                        groups[method.Name] = entries = new List<T>();
                    entries.Add(global);
                }
            }
            foreach (var group in groups)
                _overrides.Add(group.Key, group.Value.ToArray());
        }

        internal T[] For(string hook, int type)
        {
            if (!_overrides.TryGetValue(hook, out var all)) return Array.Empty<T>();
            if (!_hasFilter) return all;
            if (_filtered.TryGetValue((hook, type), out var result)) return result;
            return Filter(hook, type, all);
        }

        private T[] Filter(string hook, int type, T[] all)
        {
            var result = all.Where(g => Applies(g, type)).ToArray();
            return _filtered.GetOrAdd((hook, type), result.Length == all.Length ? all : result);
        }

        private bool Applies(T global, int type)
        {
            try { return _applies(global, type); }
            catch (Exception error)
            {
                LogManager.GetLogger("GlobalHooks").Error($"{global.FullName}.AppliesToType({type}) 失败", error);
                return false;
            }
        }
    }
}
