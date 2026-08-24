using System.Text.Json;

namespace SAE.Pdf;

internal static class JsonElementExtensions
{
    public static bool TryGetDouble(this JsonElement node, string property, out double value)
    {
        value = 0;
        if (node.ValueKind == JsonValueKind.Object &&
            node.TryGetProperty(property, out var v) &&
            v.ValueKind == JsonValueKind.Number &&
            v.TryGetDouble(out var parsed))
        {
            value = parsed;
            return true;
        }
        return false;
    }

    public static bool TryGetInt(this JsonElement node, string property, out int value)
    {
        value = 0;
        if (TryGetDouble(node, property, out var d))
        {
            value = (int)d;
            return true;
        }
        return false;
    }
}
