namespace SAE.Pdf.Expressions;

/// <summary>Resuelve rutas tipo "customer.name" o "document.items.count" a valores.</summary>
public interface IVariableResolver
{
    object? Resolve(string path);
}

public sealed class ExpressionException(string message) : Exception(message);
