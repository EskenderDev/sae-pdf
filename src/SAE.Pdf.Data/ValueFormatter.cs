using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SAE.Pdf.Data;

/// <summary>Formatea valores del contexto para interpolación de textos.</summary>
public static class ValueFormatter
{
    public static string Format(object? value, string? format)
    {
        var unwrapped = UnwrapJson(value);

        // Cultura invariable: los PDFs deben ser deterministas entre máquinas.
        if (unwrapped is IFormattable formattable && !string.IsNullOrEmpty(format))
            return formattable.ToString(format, CultureInfo.InvariantCulture);

        return unwrapped switch
        {
            DateTime dt => dt.ToString(format ?? "dd/MM/yyyy", CultureInfo.InvariantCulture),
            DateOnly d => d.ToString(format ?? "dd/MM/yyyy", CultureInfo.InvariantCulture),
            decimal m when format is null => m.ToString("N2", CultureInfo.InvariantCulture),
            double d when format is null => d.ToString("N2", CultureInfo.InvariantCulture),
            float f when format is null => f.ToString("N2", CultureInfo.InvariantCulture),
            bool b => b ? "Si" : "No",
            _ => unwrapped?.ToString() ?? string.Empty
        };
    }

    public static object? UnwrapJson(object? value) => value switch
    {
        JsonElement { ValueKind: JsonValueKind.String } s => s.GetString(),
        JsonElement { ValueKind: JsonValueKind.Number } n => n.GetDouble(),
        JsonElement { ValueKind: JsonValueKind.True } => true,
        JsonElement { ValueKind: JsonValueKind.False } => false,
        JsonValue v => UnwrapJson(v.GetValue<object?>()),
        _ => value
    };

    public static bool IsUndefined(object? value) =>
        value is null || value is JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined };
}
