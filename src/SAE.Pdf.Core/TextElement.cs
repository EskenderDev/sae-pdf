namespace SAE.Pdf.Core;

public sealed class TextElement : Element
{
    private readonly List<TextRunSpec> _runs;
    private List<TextLine>? _lines;
    private double _lastWrapWidth = double.NaN;

    public TextElement(IEnumerable<TextRunSpec> runs)
    {
        _runs = runs.ToList();
        if (_runs.Count == 0)
            _runs.Add(new TextRunSpec(string.Empty, TextStyle.Default));
    }

    public TextElement(string text, TextStyle style)
        : this([new TextRunSpec(text, style)]) { }

    public IReadOnlyList<TextRunSpec> Runs => _runs;

    /// <summary>Alineación horizontal de las líneas dentro del ancho disponible.</summary>
    public HorizontalAlignment Alignment { get; set; } = HorizontalAlignment.Left;

    private double LineHeightMultiplier => _runs[0].Style.LineHeightMultiplier;

    public override void Draw(DrawContext context, Rect bounds)
    {
        var lines = GetLines(bounds.Width);
        double y = bounds.Y;

        foreach (var line in lines)
        {
            double fontSize = line.MaxFontSize > 0 ? line.MaxFontSize : 11;
            double ascent = StandardFontMetrics.Ascent(fontSize);

            double offsetX = Alignment switch
            {
                HorizontalAlignment.Center => Math.Max(0, (bounds.Width - line.Width) / 2),
                HorizontalAlignment.Right => Math.Max(0, bounds.Width - line.Width),
                _ => 0
            };

            double x = bounds.X + offsetX;

            for (int i = 0; i < line.Words.Count; i++)
            {
                var word = line.Words[i];
                context.Text(word.Text, word.Style, x, y + ascent);
                double spaceAfter = i < line.Words.Count - 1
                    ? StandardFontMetrics.GetSpaceWidth(word.Style.Family, word.Style.Style, word.Style.Size)
                    : 0;
                x += word.Width + spaceAfter;
            }

            y += line.Leading(LineHeightMultiplier);
        }
    }

    public override (Element? Head, Element? Tail) TrySplit(double availableHeight)
    {
        var lines = GetLines(double.IsNaN(_lastWrapWidth) || double.IsInfinity(_lastWrapWidth) ? 400 : _lastWrapWidth);
        if (lines.Count < 2)
            return (null, null);

        double consumed = 0;
        int take = 0;

        foreach (var line in lines)
        {
            double leading = line.Leading(LineHeightMultiplier);
            if (consumed + leading > availableHeight && take > 0)
                break;
            consumed += leading;
            take++;
        }

        if (take <= 0 || take >= lines.Count)
            return (null, null);

        var headRuns = FlattenWords(lines.Take(take)).ToList();
        var tailRuns = FlattenWords(lines.Skip(take)).ToList();

        return (
            new TextElement(headRuns) { Alignment = Alignment },
            new TextElement(tailRuns) { Alignment = Alignment });
    }

    protected override Size MeasureCore(Constraints constraints)
    {
        var maxWidth = constraints.MaxWidth;
        var lines = GetLines(maxWidth);
        double height = lines.Sum(l => l.Leading(LineHeightMultiplier));
        double naturalWidth = lines.Count == 0 ? 0 : lines.Max(l => l.Width);

        return new Size(
            double.IsInfinity(maxWidth) ? naturalWidth : maxWidth,
            height);
    }

    internal static IEnumerable<TextRunSpec> FlattenWords(IEnumerable<TextLine> lines)
    {
        bool first = true;
        foreach (var line in lines)
        foreach (var word in line.Words)
        {
            yield return new TextRunSpec(word.Text, word.Style);
            first = false;
        }
        if (!first)
            yield return new TextRunSpec(" ", TextStyle.Default);
    }

    private List<TextLine> GetLines(double maxWidth)
    {
        if (_lines is not null && !double.IsNaN(_lastWrapWidth) &&
            Math.Abs(_lastWrapWidth - maxWidth) < 0.001)
            return _lines;

        _lines = TextLayouter.Wrap(_runs, maxWidth);
        _lastWrapWidth = maxWidth;
        return _lines;
    }
}
