using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using SAE.Pdf.Expressions;

namespace SAE.Pdf.Data;

/// <summary>
/// Contexto de datos del documento: resolución de rutas, evaluación de condiciones
/// e interpolación de textos "{{ruta}}" y "{{ruta:formato}}".
/// </summary>
public sealed class DocumentContext : IVariableResolver
{
    private readonly object? _root;
    private readonly ExpressionEvaluator _evaluator;
    private readonly Dictionary<string, object?> _variables = new(StringComparer.OrdinalIgnoreCase);

    public DocumentContext(object? root = null)
    {
        _root = root;
        _evaluator = new ExpressionEvaluator(this);
    }

    // ---------- fábricas ----------

    public static DocumentContext Empty => new();

    public static DocumentContext FromDictionary(Dictionary<string, object?> data) => new(data);

    public static DocumentContext FromJson(string json) =>
        new(JsonSerializer.Deserialize<JsonElement>(json));

    public static DocumentContext FromJsonElement(JsonElement element) => new(element);

    public static DocumentContext FromObject(object poco) => new(poco);

    /// <summary>Convierte un objeto anónimo/POCO a diccionario recursivo (útil para pruebas).</summary>
    public static Dictionary<string, object?> ToDictionary(object source) =>
        (Dictionary<string, object?>)Convert(source);

    // ---------- variables sueltas ----------

    public DocumentContext Set(string path, object? value)
    {
        if (_root is Dictionary<string, object?> dict)
        {
            SetNested(dict, path.Split('.'), value);
            return this;
        }

        if (_root is not null)
            throw new InvalidOperationException("Set solo soporta raíces de tipo Dictionary<string, object?> o contextos sin raíz.");
        _variables[path] = value;
        return this;
    }

    private static void SetNested(Dictionary<string, object?> dict, string[] segments, object? value)
    {
        for (int i = 0; i < segments.Length - 1; i++)
        {
            var key = FindKey(dict, segments[i]) ?? segments[i];
            if (!dict.TryGetValue(key, out var existing) || existing is not Dictionary<string, object?> nested)
            {
                nested = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                dict[key] = nested;
            }
            dict = nested;
        }
        var last = segments[^1];
        dict[FindKey(dict, last) ?? last] = value;
    }

    private static string? FindKey(Dictionary<string, object?> dict, string key)
    {
        foreach (var existing in dict.Keys)
            if (string.Equals(existing, key, StringComparison.OrdinalIgnoreCase))
                return existing;
        return null;
    }

    // ---------- IVariableResolver ----------

    public object? Resolve(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        if (_variables.TryGetValue(path, out var exact))
            return exact;

        if (_root is null)
            return null;

        return PathResolver.ResolvePath(_root, path);
    }

    // ---------- API de alto nivel ----------

    public T? Get<T>(string path)
    {
        var raw = Resolve(path);
        if (raw is null) return default;
        return (T?)ConvertValue(raw, typeof(T));
    }

    public string GetString(string path, string defaultValue = "") => Get<string>(path) ?? defaultValue;

    public bool Evaluate(string condition) => _evaluator.EvaluateCondition(condition);

    public double EvaluateNumber(string expression) =>
        System.Convert.ToDouble(_evaluator.Evaluate(expression), CultureInfo.InvariantCulture);

    /// <summary>
    /// Interpola "{{ruta}}" y "{{ruta:N2}}" dentro de un texto.
    /// Los tokens sin valor resuelto se reemplazan por cadena vacía.
    /// </summary>
    public string Interpolate(string template)
    {
        if (string.IsNullOrEmpty(template))
            return string.Empty;

        return TokenRegex().Replace(template, match =>
        {
            var body = match.Groups[1].Value.Trim();
            string path = body;
            string? format = null;

            int colon = body.IndexOf(':');
            if (colon >= 0)
            {
                path = body[..colon].Trim();
                format = body[(colon + 1)..].Trim();
            }

            var value = Resolve(path);
            if (ValueFormatter.IsUndefined(value))
                return string.Empty;

            return ValueFormatter.Format(value, format);
        });
    }

    private static readonly System.Text.RegularExpressions.Regex _tokenRegex =
        new(@"\{\{([^{}]+)\}\}", System.Text.RegularExpressions.RegexOptions.Compiled);

    private static System.Text.RegularExpressions.Regex TokenRegex() => _tokenRegex;

    // ---------- helpers ----------

    internal static string FormatValue(object? value, string? format) => ValueFormatter.Format(value, format);

    private static object? ConvertValue(object raw, Type targetType)
    {
        var unwrapped = ValueFormatter.UnwrapJson(raw);
        if (unwrapped is null) return null;
        if (targetType.IsInstanceOfType(unwrapped)) return unwrapped;

        var underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;

        try
        {
            if (underlying == typeof(string)) return FormatValue(unwrapped, null);
            if (underlying.IsEnum) return Enum.Parse(underlying, unwrapped.ToString()!, true);
            return System.Convert.ChangeType(unwrapped, underlying, CultureInfo.InvariantCulture);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static object Convert(object source) => source switch
    {
        JsonElement { ValueKind: JsonValueKind.Object } obj => JsonObjectToDict(obj),
        JsonElement { ValueKind: JsonValueKind.Array } arr => arr.EnumerateArray().Select(item => Convert(item)).ToList(),
        IDictionary<string, object?> dict => dict.ToDictionary(
            p => p.Key, p => Convert(p.Value!), StringComparer.OrdinalIgnoreCase),
        IEnumerable<KeyValuePair<string, object?>> kvps => kvps.ToDictionary(
            p => p.Key, p => Convert(p.Value!), StringComparer.OrdinalIgnoreCase),
        System.Collections.IEnumerable and not string =>
            (from object item in (System.Collections.IEnumerable)source select Convert(item)).ToList(),
        _ => source
    };

    private static Dictionary<string, object?> JsonObjectToDict(JsonElement obj)
    {
        var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var prop in obj.EnumerateObject())
            dict[prop.Name] = Convert(prop.Value);
        return dict;
    }
}

