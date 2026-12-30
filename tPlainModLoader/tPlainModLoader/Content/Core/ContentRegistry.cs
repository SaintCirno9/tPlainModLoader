using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using TPML.Core.Logging;

namespace TPML.Content.Core
{
    /// <summary>
    /// TPML 泛型内容注册表，统一管理内容 ID 映射、名称索引与本地化显示名称
    /// 作者: SaintCirno9
    /// </summary>
    public class ContentRegistry<T> where T : ModType
    {
        private readonly ConcurrentDictionary<int, T> _byType;
        private readonly ConcurrentDictionary<string, int> _byName;
        private readonly ConcurrentDictionary<int, string> _displayNames;
        private readonly object _gate = new object();
        private static readonly ILogger Logger = LogManager.GetLogger("ContentRegistry");
        private int _nextId;

        public int Offset { get; }
        public int NextId => _nextId;
        public int Count => _byType.Count;
        public ICollection<T> Values => _byType.Values;
        public IEnumerable<KeyValuePair<int, T>> Entries => _byType;

        public ContentRegistry(int offset)
        {
            Offset = offset;
            _nextId = offset;
            _byType = new ConcurrentDictionary<int, T>();
            _byName = new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            _displayNames = new ConcurrentDictionary<int, string>();
        }

        public int ReserveNextId() { lock (_gate) return _nextId++; }

        public void ResetNextId() { lock (_gate) _nextId = Offset; }

        public void Register(T item, int type) => Register(item, type, null);

        internal int RegisterNext(T item, Action<T, int> assign)
        {
            lock (_gate) return Register(item, _nextId, assign);
        }

        private int Register(T item, int type, Action<T, int> assign)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            string fullName = item.FullName;
            string name = item.Name;
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(fullName))
                throw new ArgumentException("内容名称不能为空", nameof(item));

            lock (_gate)
            {
                if (type < Offset || _byType.ContainsKey(type))
                    throw new InvalidOperationException($"{typeof(T).Name} ID {type} 越界或重复，无法注册 {fullName}");
                if (_byName.ContainsKey(fullName))
                    throw new InvalidOperationException($"{typeof(T).Name} 完整名称重复: {fullName}");

                int next = Math.Max(_nextId, checked(type + 1));
                assign?.Invoke(item, type);
                _nextId = next;
                _byType[type] = item;
                _byName[fullName] = type;
                if (!string.Equals(name, fullName, StringComparison.OrdinalIgnoreCase))
                {
                    if (_byName.TryGetValue(name, out int existing))
                    {
                        if (existing != 0)
                            Logger.Warn($"{typeof(T).Name} 短名 {name} 冲突: {_byType[existing].FullName} 与 {fullName}，请使用完整名称");
                        _byName[name] = 0;
                    }
                    else
                        _byName[name] = type;
                }
                return type;
            }
        }

        internal void IndexPersistentName(IDictionary<string, int> index, T item, int type)
        {
            index[item.FullName] = type;
            if (index.TryGetValue(item.Name, out int existing) && existing < Offset) return;
            if (GetType(item.Name) == type)
                index[item.Name] = type;
            else
                index.Remove(item.Name);
        }

        public T Get(int type)
        {
            return _byType.TryGetValue(type, out var item) ? item : null;
        }

        public bool TryGet(int type, out T item) => _byType.TryGetValue(type, out item);

        public int GetType(string modName, string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            return GetType(string.IsNullOrEmpty(modName) ? name : $"{modName}/{name}");
        }

        public int GetType(string fullName)
        {
            return !string.IsNullOrEmpty(fullName) && _byName.TryGetValue(fullName, out int type) ? type : 0;
        }

        public string GetDisplayName(int type)
        {
            return _displayNames.TryGetValue(type, out var name) ? name : string.Empty;
        }

        public void SetDisplayName(int type, string name)
        {
            if (!string.IsNullOrEmpty(name))
            {
                _displayNames[type] = name;
            }
        }

        public void Clear()
        {
            lock (_gate)
            {
                _byType.Clear();
                _byName.Clear();
                _displayNames.Clear();
                _nextId = Offset;
            }
        }
    }
}
