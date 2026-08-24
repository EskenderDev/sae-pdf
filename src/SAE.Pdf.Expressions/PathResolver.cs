using System.Collections;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SAE.Pdf.Expressions;

/// <summary>
/// Resuelve rutas punteadas sobre diccionarios, JsonElement/JsonNode y objetos POCO.
/// Soporta índices "items[0].name" y pseudo-propiedad ".count".
/// </summary>
public static class PathResolver
{
    public static object? ResolvePath(object? root, string path)
    {
        if (root is null || string.IsNullOrWhiteSpace(path))
            return null;

        var current = root;
        foreach (var segment in path.Split('.'))
        {
            current = ResolveSegment(current, segment.Trim());
            if (current is null)
                return null;
        }
        return current;
    }

    public static bool TryResolvePath(object? root, string path, out object? value)
    {
        try
        {
            value = ResolvePath(root, path);
            return true;
        }
        catch
        {
            value = null;
            return false;
        }
    }

    private static object? ResolveSegment(object? source, string segment)
    {
        if (source is null || segment.Length == 0)
            return null;

        string name = segment;
        int? index = null;

        int bracket = segment.IndexOf('[');
        if (bracket >= 0 && segment.EndsWith(']'))
        {
            name = segment[..bracket];
            if (!int.TryParse(segment[(bracket + 1)..^1], out var idx))
                return null;
            index = idx;
        }

        object? resolved;
        if (name.Length == 0)
        {
            resolved = source;
        }
        else if ((name.Equals("count", StringComparison.OrdinalIgnoreCase) ||
                  name.Equals("length", StringComparison.OrdinalIgnoreCase)) &&
                 index is null)
        {
            // pseudo-propiedad ".count" sobre arrays/listas/diccionarios
            resolved = source is JsonElement { ValueKind: JsonValueKind.Object }
                ? null
                : CountOfValue(source);
        }
        else if (source is JsonElement je)
        {
            resolved = FromJsonElement(je, name);
        }
        else if (source is JsonNode node)
        {
            resolved = node is JsonObject obj && obj.TryGetPropertyValue(name, out var child) ? child : null;
        }
        else if (source is IDictionary<string, object?> dictStrong)
        {
            resolved = LookupKey(dictStrong, name);
        }
        else if (source is IDictionary dict)
        {
            var found = false;
            object? result = null;
            foreach (var keyObj in dict.Keys)
            {
                if (keyObj is null) continue;
                if (string.Equals(keyObj.ToString(), name, StringComparison.OrdinalIgnoreCase))
                {
                    result = dict[keyObj];
                    found = true;
                    break;
                }
            }
            resolved = found ? result : null;
        }
        else
        {
            resolved = FromReflection(source, name);
        }

        if (index.HasValue)
            resolved = ElementAt(resolved, index.Value);

        return resolved;
    }

    private static object? FromJsonElement(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return null;

        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                return property.Value;
        }
        return null;
    }

    private static object? FromReflection(object source, string name)
    {
        var type = source.GetType();

        if (name.Equals("count", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("length", StringComparison.OrdinalIgnoreCase))
        {
            return CountOfValue(source);
        }

        var property = type.GetProperty(name,
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.IgnoreCase);
        if (property is not null)
            return property.GetValue(source);

        var field = type.GetField(name,
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.IgnoreCase);
        return field?.GetValue(source);
    }

    private static int CountOfValue(object source) => source switch
    {
        JsonElement { ValueKind: JsonValueKind.Array } arr => arr.GetArrayLength(),
        ICollection col => col.Count,
        IEnumerable en => en.Cast<object?>().Count(),
        _ => 1
    };

    private static object? ElementAt(object? source, int index)
    {
        if (source is null) return null;

        if (source is JsonElement { ValueKind: JsonValueKind.Array } arr)
        {
            int i = 0;
            foreach (var item in arr.EnumerateArray())
            {
                if (i++ == index) return item;
            }
            return null;
        }

        if (source is IList list)
            return index >= 0 && index < list.Count ? list[index] : null;

        if (source is IEnumerable en)
        {
            int i = 0;
            foreach (var item in en)
            {
                if (i++ == index) return item;
            }
        }
        return null;
    }

    private static object? LookupKey(IDictionary<string, object?> dict, string key)
    {
        if (dict.TryGetValue(key, out var value)) return value;

        foreach (var pair in dict)
        {
            if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
                return pair.Value;
        }
        return null;
    }
}

public sealed class PathVariableResolver(object? root) : IVariableResolver
{
    public object? Root { get; } = root;

    public object? Resolve(string path) => PathResolver.ResolvePath(Root, path);
}
