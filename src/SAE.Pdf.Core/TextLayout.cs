namespace SAE.Pdf.Core;

public sealed record TextRunSpec
{
    public string Text { get; init; } = string.Empty;
    public TextStyle Style { get; init; } = TextStyle.Default;

    public TextRunSpec() { }

    public TextRunSpec(string text, TextStyle style)
    {
        Text = text;
        Style = style;
    }
}

public sealed record WordBox(string Text, TextStyle Style, double Width);

public sealed class TextLine
{
    public List<WordBox> Words { get; } = [];

    public double MaxFontSize { get; private set; }

    public double Width { get; private set; }

    public void Add(WordBox word, double spaceWidth)
    {
        if (Words.Count > 0)
            Width += spaceWidth;
        Words.Add(word);
        Width += word.Width;
        MaxFontSize = Math.Max(MaxFontSize, word.Style.Size);
    }

    public double Leading(double multiplier) => Math.Max(1, MaxFontSize) * multiplier;
}

public static class TextLayouter
{
    public static List<TextLine> Wrap(IReadOnlyList<TextRunSpec> runs, double maxWidth)
    {
        var lines = new List<TextLine>();
        var current = new TextLine();

        foreach (var run in runs)
        {
            var style = run.Style;
            var segments = run.Text.Split('\n');

            for (int s = 0; s < segments.Length; s++)
            {
                if (s > 0)
                {
                    lines.Add(current);
                    current = new TextLine();
                }

                foreach (var word in Tokenize(segments[s]))
                {
                    double spaceWidth = StandardFontMetrics.GetSpaceWidth(style.Family, style.Style, style.Size);
                    string pending = word;

                    while (pending.Length > 0)
                    {
                        bool needsSpace = current.Words.Count > 0;
                        double width = MeasureWord(pending, style);
                        double avail = double.IsInfinity(maxWidth)
                            ? double.PositiveInfinity
                            : maxWidth - current.Width - (needsSpace ? spaceWidth : 0);

                        if (width <= avail)
                        {
                            current.Add(new WordBox(pending, style, width), needsSpace ? spaceWidth : 0);
                            break;
                        }

                        // La palabra excede el espacio restante: partir por caracteres.
                        if (current.Words.Count > 0)
                        {
                            lines.Add(current);
                            current = new TextLine();
                            continue;
                        }

                        int take = avail > 0 ? FitCharacters(pending, style, avail) : 0;
                        if (take <= 0 || take >= pending.Length)
                        {
                            // Ni un carácter cabe (o es la última parte): colocar completa.
                            current.Add(new WordBox(pending, style, width), needsSpace ? spaceWidth : 0);
                            break;
                        }

                        string head = pending[..take];
                        double headWidth = StandardFontMetrics.GetTextWidth(head, style.Family, style.Style, style.Size);
                        current.Add(new WordBox(head, style, headWidth), needsSpace ? spaceWidth : 0);
                        pending = pending[take..];
                        lines.Add(current);
                        current = new TextLine();
                    }
                }
            }
        }

        lines.Add(current);

        while (lines.Count > 1 && lines[^1].Words.Count == 0)
            lines.RemoveAt(lines.Count - 1);

        return lines;
    }

    /// <summary>
    /// Mide una palabra reservando un ancho fijo de 2 dígitos para los tokens
    /// {{page}} y {{pages}}, que el renderizador resuelve al final (su ancho
    /// literal de 7-8 caracteres distorsionaría el ajuste de línea).
    /// </summary>
    private static double MeasureWord(string word, TextStyle style)
    {
        string measurable = word;
        if (word.Contains("{{page}}") || word.Contains("{{pages}}"))
            measurable = word.Replace("{{page}}", "88").Replace("{{pages}}", "88");

        return StandardFontMetrics.GetTextWidth(measurable, style.Family, style.Style, style.Size);
    }

    private static int FitCharacters(string text, TextStyle style, double available)
    {
        double total = 0;
        for (int i = 0; i < text.Length; i++)
        {
            total += StandardFontMetrics.GetAdvance(text[i], style.Family, style.Style, style.Size);
            if (total > available)
                return i;
        }
        return text.Length;
    }

    private static IEnumerable<string> Tokenize(string segment)
    {
        foreach (var raw in segment.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (raw.Length <= 40)
            {
                yield return raw;
                continue;
            }

            for (int i = 0; i < raw.Length; i += 40)
                yield return raw.Substring(i, Math.Min(40, raw.Length - i));
        }
    }
}
