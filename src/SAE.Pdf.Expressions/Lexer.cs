namespace SAE.Pdf.Expressions;

internal enum TokenKind
{
    Identifier,
    Number,
    String,
    And, Or, Not,
    Equal, NotEqual,
    Greater, GreaterOrEqual,
    Less, LessOrEqual,
    Plus, Minus, Star, Slash, Percent,
    LeftParen, RightParen,
    Comma,
    End
}

internal readonly record struct Token(TokenKind Kind, string Text, double Number, int Position);

internal static class Lexer
{
    public static List<Token> Tokenize(string input)
    {
        var tokens = new List<Token>();
        int i = 0;

        while (i < input.Length)
        {
            char c = input[i];

            if (char.IsWhiteSpace(c)) { i++; continue; }

            if (char.IsLetter(c) || c == '_' || c == '$' || c == '@')
            {
                int start = i;
                while (i < input.Length && (char.IsLetterOrDigit(input[i]) || input[i] is '_' or '.' or '[' or ']'))
                    i++;
                tokens.Add(new Token(TokenKind.Identifier, input[start..i], 0, start));
                continue;
            }

            if (char.IsDigit(c) || (c == '.' && i + 1 < input.Length && char.IsDigit(input[i + 1])))
            {
                int start = i;
                bool hasDecimal = false;
                while (i < input.Length && (char.IsDigit(input[i]) || (input[i] == '.' && !hasDecimal)))
                {
                    if (input[i] == '.') hasDecimal = true;
                    i++;
                }
                tokens.Add(new Token(TokenKind.Number, input[start..i],
                    double.Parse(input[start..i], System.Globalization.CultureInfo.InvariantCulture), start));
                continue;
            }

            if (c == '"' || c == '\'')
            {
                char quote = c;
                int start = ++i;
                var sb = new System.Text.StringBuilder();
                while (i < input.Length && input[i] != quote)
                {
                    if (input[i] == '\\' && i + 1 < input.Length)
                    {
                        i++;
                        sb.Append(input[i] switch { 'n' => '\n', 't' => '\t', _ => input[i] });
                    }
                    else
                    {
                        sb.Append(input[i]);
                    }
                    i++;
                }
                if (i >= input.Length)
                    throw new ExpressionException($"Cadena sin cerrar en posición {start}.");
                i++;
                tokens.Add(new Token(TokenKind.String, sb.ToString(), 0, start));
                continue;
            }

            (TokenKind twoKind, int advance)? twoChar = (c, Next(input, i + 1)) switch
            {
                ('&', '&') => (TokenKind.And, 2),
                ('|', '|') => (TokenKind.Or, 2),
                ('=', '=') => (TokenKind.Equal, 2),
                ('!', '=') => (TokenKind.NotEqual, 2),
                ('>', '=') => (TokenKind.GreaterOrEqual, 2),
                ('<', '=') => (TokenKind.LessOrEqual, 2),
                _ => null
            };

            if (twoChar.HasValue)
            {
                tokens.Add(new Token(twoChar.Value.twoKind, input.Substring(i, twoChar.Value.advance), 0, i));
                i += twoChar.Value.advance;
                continue;
            }

            TokenKind kind = c switch
            {
                '>' => TokenKind.Greater,
                '<' => TokenKind.Less,
                '!' => TokenKind.Not,
                '+' => TokenKind.Plus,
                '-' => TokenKind.Minus,
                '*' => TokenKind.Star,
                '/' => TokenKind.Slash,
                '%' => TokenKind.Percent,
                '(' => TokenKind.LeftParen,
                ')' => TokenKind.RightParen,
                ',' => TokenKind.Comma,
                _ => throw new ExpressionException($"Carácter inesperado '{c}' en posición {i}.")
            };
            tokens.Add(new Token(kind, c.ToString(), 0, i));
            i++;
        }

        tokens.Add(new Token(TokenKind.End, string.Empty, 0, input.Length));
        return tokens;
    }

    private static char Next(string s, int index) => index < s.Length ? s[index] : '\0';
}
