// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.Windows.Storage;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.Json;

namespace WinUIGallery.Helpers;

public partial class ApplicationDataSettingsProvider : ISettingsProvider
{
    private readonly ApplicationDataContainer container;
    private readonly ConcurrentDictionary<string, object?> _cache = new(StringComparer.Ordinal);

    public ApplicationDataSettingsProvider(ApplicationDataContainer container)
    {
        this.container = container ?? throw new ArgumentNullException(nameof(container));
    }

    public bool Contains(string key) => _cache.ContainsKey(key) || container.Values.ContainsKey(key);

    public object? Get(string key)
    {
        if (_cache.TryGetValue(key, out object? cached))
        {
            return CloneIfMutable(cached);
        }

        if (container.Values.TryGetValue(key, out object? value))
        {
            _cache[key] = value;
            return value;
        }

        return null;
    }

    public void Set(string key, object value)
    {
        _cache[key] = CloneIfMutable(value);
        container.Values[key] = value;
    }

    public T? Get<T>(string key)
    {
        if (_cache.TryGetValue(key, out object? cached))
        {
            if (cached is T cachedTyped)
            {
                return (T?)CloneIfMutable(cachedTyped);
            }
        }

        if (!container.Values.TryGetValue(key, out var value))
            return default;

        if (value is T t)
        {
            _cache[key] = CloneIfMutable(t);
            return t;
        }

        if (value is string str && !IsSimpleType(typeof(T)))
        {
            try
            {
                var typeInfo = SettingsJsonContext.Default.GetTypeInfo(typeof(T))!;
                T? deserialized = (T?)JsonSerializer.Deserialize(str, typeInfo);
                _cache[key] = CloneIfMutable(deserialized);
                return deserialized;
            }
            catch (Exception)
            {
                HandleCorruptedKey(key);
                return default;
            }
        }

        T converted = (T)Convert.ChangeType(value, typeof(T));
        _cache[key] = converted;
        return converted;
    }

    private void HandleCorruptedKey(string key)
    {
        _cache.TryRemove(key, out _);
        try
        {
            container.Values.Remove(key);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to remove corrupted key '{key}': {ex}");
        }
    }

    public void Set<T>(string key, T value)
    {
        _cache[key] = CloneIfMutable(value);

        object storedValue = IsSimpleType(typeof(T))
            ? value!
            : JsonSerializer.Serialize(value, SettingsJsonContext.Default.GetTypeInfo(typeof(T))!);

        container.Values[key] = storedValue;
    }

    private static object? CloneIfMutable(object? value)
    {
        return value is List<string> list ? new List<string>(list) : value;
    }

    private static readonly HashSet<Type> ExtraSimpleTypes = new()
    {
        typeof(string),
        typeof(DateTimeOffset),
        typeof(TimeSpan),
        typeof(Guid),
        typeof(Windows.Foundation.Point),
        typeof(Windows.Foundation.Size),
        typeof(Windows.Foundation.Rect)
    };

    private static bool IsSimpleType(Type type)
    {
        return type.IsPrimitive || ExtraSimpleTypes.Contains(type);
    }
}
