namespace SAE.Pdf.Expressions;

/// <summary>
/// Evaluador de expresiones: precedencia estándar, literales (números, cadenas,
/// true/false/null), rutas de variables, comparaciones, lógicos y aritmética básica.
/// Soporta funciones: count(path), sum(path.campo), empty(path).
/// </summary>
public sealed class ExpressionEvaluator
{
    private readonly IVariableResolver _resolver;

    public ExpressionEvaluator(IVariableResolver resolver)
    {
        _resolver = resolver;
    }

    public object? Evaluate(string expression)
    {
        var tokens = Lexer.Tokenize(expression);
        var parser = new Parser(tokens, _resolver);
        return parser.ParseExpression();
    }

    public bool EvaluateCondition(string expression)
    {
        var result = Evaluate(expression);
        return Truthy(result);
    }

    internal static bool Truthy(object? value) => value switch
    {
        null => false,
        bool b => b,
        string s => s.Length > 0,
        decimal d => d != 0,
        double db => db != 0,
        float f => f != 0,
        int i => i != 0,
        long l => l != 0,
        short sh => sh != 0,
        byte by => by != 0,
        System.Text.Json.JsonElement { ValueKind: var kind } je => kind switch
        {
            System.Text.Json.JsonValueKind.True => true,
            System.Text.Json.JsonValueKind.False => false,
            System.Text.Json.JsonValueKind.String => je.GetString()?.Length > 0,
            System.Text.Json.JsonValueKind.Number => je.GetDouble() != 0,
            System.Text.Json.JsonValueKind.Array => je.GetArrayLength() > 0,
            System.Text.Json.JsonValueKind.Object => true,
            _ => false
        },
        System.Collections.ICollection col => col.Count > 0,
        IEnumerable<object> en => en.Any(),
        System.Collections.IEnumerable en => en.GetEnumerator().MoveNext(),
        _ => true
    };
}

internal sealed class Parser(List<Token> tokens, IVariableResolver resolver)
{
    private int _position;

    private Token Current => tokens[Math.Min(_position, tokens.Count - 1)];

    private Token Advance()
    {
        var t = Current;
        if (_position < tokens.Count - 1) _position++;
        return t;
    }

    private bool Match(TokenKind kind)
    {
        if (Current.Kind == kind) { Advance(); return true; }
        return false;
    }

    private Token Expect(TokenKind kind)
    {
        if (Current.Kind != kind)
            throw new ExpressionException($"Se esperaba {kind} pero se encontró '{Current.Text}' en posición {Current.Position}.");
        return Advance();
    }

    public object? ParseExpression() => ParseOr();

    private object? ParseOr()
    {
        var left = ParseAnd();
        while (Match(TokenKind.Or))
        {
            bool l = ExpressionEvaluator.Truthy(left);
            var right = ParseAnd();
            left = l || ExpressionEvaluator.Truthy(right);
        }
        return left;
    }

    private object? ParseAnd()
    {
        var left = ParseEquality();
        while (Match(TokenKind.And))
        {
            bool l = ExpressionEvaluator.Truthy(left);
            var right = ParseEquality();
            left = l && ExpressionEvaluator.Truthy(right);
        }
        return left;
    }

    private object? ParseEquality()
    {
        var left = ParseComparison();
        while (Current.Kind is TokenKind.Equal or TokenKind.NotEqual)
        {
            bool negate = Advance().Kind == TokenKind.NotEqual;
            var right = ParseComparison();
            bool equal = ValuesEqual(left, right);
            left = negate ? !equal : equal;
        }
        return left;
    }

    private static bool ValuesEqual(object? a, object? b)
    {
        if (a is null || b is null) return a is null && b is null;

        var (na, nb) = (TryNumber(a), TryNumber(b));
        if (na.HasValue && nb.HasValue)
            return Math.Abs(na.Value - nb.Value) < 1e-9;

        return string.Equals(AsString(a), AsString(b), StringComparison.Ordinal);
    }

    private object? ParseComparison()
    {
        var left = ParseAdditive();
        while (Current.Kind is TokenKind.Greater or TokenKind.GreaterOrEqual or TokenKind.Less or TokenKind.LessOrEqual)
        {
            var op = Advance().Kind;
            var right = ParseAdditive();

            // Valores ausentes/vacíos se tratan como 0 en comparaciones numéricas
            // (p.ej. "totals.discount > 0" con discount inexistente → false).
            var (ln, rn) = (TryNumber(left) ?? ZeroIfAbsent(left), TryNumber(right) ?? ZeroIfAbsent(right));
            if (!ln.HasValue || !rn.HasValue)
                throw new ExpressionException($"Los operadores de comparación requieren números; se recibió '{left}' vs '{right}'.");

            left = op switch
            {
                TokenKind.Greater => ln.Value > rn.Value,
                TokenKind.GreaterOrEqual => ln.Value >= rn.Value,
                TokenKind.Less => ln.Value < rn.Value,
                TokenKind.LessOrEqual => ln.Value <= rn.Value,
                _ => throw new InvalidOperationException()
            };
        }
        return left;
    }

    private object? ParseAdditive()
    {
        var left = ParseMultiplicative();
        while (Current.Kind is TokenKind.Plus or TokenKind.Minus)
        {
            var op = Advance().Kind;
            var right = ParseMultiplicative();

            if (op == TokenKind.Plus && (left is string || right is string))
            {
                left = AsString(left) + AsString(right);
                continue;
            }

            var (ln, rn) = (RequireNumber(left, "+/-"), RequireNumber(right, "+/-"));
            left = op == TokenKind.Plus ? ln + rn : ln - rn;
        }
        return left;
    }

    private object? ParseMultiplicative()
    {
        var left = ParseUnary();
        while (Current.Kind is TokenKind.Star or TokenKind.Slash or TokenKind.Percent)
        {
            var op = Advance().Kind;
            var right = ParseUnary();
            var (ln, rn) = (RequireNumber(left, "*//%"), RequireNumber(right, "*//%"));

            left = op switch
            {
                TokenKind.Star => ln * rn,
                TokenKind.Slash => rn == 0 ? 0 : ln / rn,
                TokenKind.Percent => rn == 0 ? 0 : ln % rn,
                _ => throw new InvalidOperationException()
            };
        }
        return left;
    }

    private object? ParseUnary()
    {
        if (Match(TokenKind.Not))
            return !ExpressionEvaluator.Truthy(ParseUnary());
        if (Match(TokenKind.Minus))
            return -RequireNumber(ParseUnary(), "menos unario");
        return ParsePrimary();
    }

    private object? ParsePrimary()
    {
        var token = Current;

        switch (token.Kind)
        {
            case TokenKind.Number:
                Advance();
                return token.Number;

            case TokenKind.String:
                Advance();
                return token.Text;

            case TokenKind.Identifier:
                return ParseIdentifierExpression();

            case TokenKind.LeftParen:
                Advance();
                var inner = ParseOr();
                Expect(TokenKind.RightParen);
                return inner;

            default:
                throw new ExpressionException($"Token inesperado '{token.Text}' en posición {token.Position}.");
        }
    }

    private object? ParseIdentifierExpression()
    {
        var id = Advance();

        switch (id.Text.ToLowerInvariant())
        {
            case "true": return true;
            case "false": return false;
            case "null": return null;
            case "count":
                Expect(TokenKind.LeftParen);
                var countPath = Expect(TokenKind.Identifier).Text;
                Expect(TokenKind.RightParen);
                return CountOf(resolver.Resolve(countPath));

            case "sum":
            {
                Expect(TokenKind.LeftParen);
                var sumPath = Expect(TokenKind.Identifier).Text;
                Expect(TokenKind.RightParen);

                int lastDot = sumPath.LastIndexOf('.');
                if (lastDot > 0)
                {
                    var collection = resolver.Resolve(sumPath[..lastDot]);
                    return SumOf(collection, sumPath[(lastDot + 1)..]);
                }
                return SumOf(resolver.Resolve(sumPath), null);
            }

            case "empty":
                Expect(TokenKind.LeftParen);
                var emptyPath = Expect(TokenKind.Identifier).Text;
                Expect(TokenKind.RightParen);
                return CountOf(resolver.Resolve(emptyPath)) == 0;

            case "not":
                return !ExpressionEvaluator.Truthy(ParseUnary());

            default:
                return resolver.Resolve(id.Text);
            }
        }

    internal static int CountOf(object? value) => value switch
    {
        null => 0,
        System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Array } arr => arr.GetArrayLength(),
        System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Object } => 1,
        System.Collections.ICollection col => col.Count,
        System.Collections.IEnumerable en => en.Cast<object?>().Count(),
        _ => 1
    };

    internal static double SumOf(object? value, string? fieldName)
    {
        if (value is null) return 0;

        double total = 0;
        foreach (var item in Iterate(value))
        {
            var itemValue = fieldName is null ? item : PathResolver.ResolvePath(item, fieldName);
            total += RequireNumber(itemValue, "sum");
        }
        return total;
    }

    internal static IEnumerable<object?> Iterate(object? value)
    {
        if (value is System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Array } arr)
        {
            foreach (var el in arr.EnumerateArray())
                yield return el;
            yield break;
        }
        if (value is System.Collections.IEnumerable en and not string)
        {
            foreach (var item in en)
                yield return item;
        }
    }

    private static double? TryNumber(object? value) => value switch
    {
        null => null,
        bool => null,
        byte b => b, short s => s, int i => i, long l => l,
        float f => f, double d => d, decimal m => (double)m,
        string st when double.TryParse(st, System.Globalization.CultureInfo.InvariantCulture, out var parsed) => parsed,
        System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Number } je => je.GetDouble(),
        System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.String } jes =>
            double.TryParse(jes.GetString(), System.Globalization.CultureInfo.InvariantCulture, out var p2) ? p2 : null,
        _ => null
    };

    private static double? ZeroIfAbsent(object? value) =>
        value is null || (value is string s && s.Length == 0) ? 0 : null;

    private static double RequireNumber(object? value, string context) =>
        TryNumber(value) ?? throw new ExpressionException($"'{context}' requiere un valor numérico; se recibió '{value}'.");

    internal static string AsString(object? value) => value switch
    {
        null => string.Empty,
        string s => s,
        System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.String } je => je.GetString() ?? string.Empty,
        System.Text.Json.JsonElement other => other.GetRawText(),
        bool b => b ? "true" : "false",
        DateTime dt => dt.ToString("yyyy-MM-dd"),
        DateOnly d => d.ToString("yyyy-MM-dd"),
        decimal m => m.ToString(System.Globalization.CultureInfo.InvariantCulture),
        double d => d.ToString(System.Globalization.CultureInfo.InvariantCulture),
        float f => f.ToString(System.Globalization.CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };
}
