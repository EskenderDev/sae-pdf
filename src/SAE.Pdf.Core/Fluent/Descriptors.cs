namespace SAE.Pdf.Core;

public sealed class TextDescriptor
{
    internal List<TextRunSpec> Runs { get; } = [];
    internal HorizontalAlignment Alignment { get; private set; } = HorizontalAlignment.Left;

    private TextStyle _current = TextStyle.Default;

    /// <summary>Agrega un span; los modificadores encadenados aplican a este span.</summary>
    public TextSpanDescriptor Span(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            Runs.Add(new TextRunSpec(text, _current));
            return new TextSpanDescriptor(this, Runs.Count - 1);
        }
        return new TextSpanDescriptor(this, -1);
    }

    public TextSpanDescriptor Text(string text) => Span(text);

    // Estilo por defecto para los spans siguientes (llamar ANTES de Span):
    public TextDescriptor Bold() { _current = _current.Bold(); return this; }
    public TextDescriptor Italic() { _current = _current.Italic(); return this; }
    public TextDescriptor Normal() { _current = _current.NotBold(); return this; }

    public TextDescriptor FontSize(double size)
    {
        _current = _current.WithSize(size);
        return this;
    }

    public TextDescriptor Font(FontFamily family) { _current = _current.Typeface(family); return this; }
    public TextDescriptor Monospace() => Font(FontFamily.Courier);
    public TextDescriptor Serif() => Font(FontFamily.Times);

    public TextDescriptor Color(string hexColor) { _current = _current.Colored(SAE.Pdf.Core.Color.FromHex(hexColor)); return this; }
    public TextDescriptor Color(Color color) { _current = _current.Colored(color); return this; }

    /// <summary>Multiplicador de interlineado (1.32 por defecto).</summary>
    public TextDescriptor LineHeight(double multiplier)
    {
        _current = _current with { LineHeightMultiplier = multiplier };
        return this;
    }

    public TextDescriptor AlignLeft() { Alignment = HorizontalAlignment.Left; return this; }
    public TextDescriptor AlignCenter() { Alignment = HorizontalAlignment.Center; return this; }
    public TextDescriptor AlignRight() { Alignment = HorizontalAlignment.Right; return this; }

    /// <summary>Número de página actual (token resuelto al renderizar).</summary>
    public TextSpanDescriptor CurrentPageNumber() => Span("{{page}}");

    /// <summary>Total de páginas del documento (token resuelto al serializar).</summary>
    public TextSpanDescriptor TotalPages() => Span("{{pages}}");

    internal TextStyle CurrentStyle => _current;

    internal void UpdateRun(int index, TextStyle style)
    {
        if (index >= 0 && index < Runs.Count)
            Runs[index] = Runs[index] with { Style = style };
        _current = style;
    }
}

/// <summary>
/// Un tramo de texto con estilo propio. Los modificadores (Bold, FontSize, Color...)
/// afectan al span creado y persisten como estilo por defecto para los siguientes.
/// </summary>
public sealed class TextSpanDescriptor
{
    private readonly TextDescriptor _owner;
    private readonly int _index;

    internal TextSpanDescriptor(TextDescriptor owner, int index)
    {
        _owner = owner;
        _index = index;
    }

    private TextSpanDescriptor Mutate(Func<TextStyle, TextStyle> transform)
    {
        _owner.UpdateRun(_index, transform(_owner.CurrentStyle));
        return this;
    }

    public TextSpanDescriptor Bold() => Mutate(s => s.Bold());
    public TextSpanDescriptor Italic() => Mutate(s => s.Italic());
    public TextSpanDescriptor Normal() => Mutate(s => s.NotBold());
    public TextSpanDescriptor FontSize(double size) => Mutate(s => s.WithSize(size));
    public TextSpanDescriptor Font(FontFamily family) => Mutate(s => s.Typeface(family));
    public TextSpanDescriptor Monospace() => Font(FontFamily.Courier);
    public TextSpanDescriptor Serif() => Font(FontFamily.Times);
    public TextSpanDescriptor Color(string hexColor) => Mutate(s => s.Colored(SAE.Pdf.Core.Color.FromHex(hexColor)));
    public TextSpanDescriptor Color(Color color) => Mutate(s => s.Colored(color));
    public TextSpanDescriptor LineHeight(double multiplier) => Mutate(s => s with { LineHeightMultiplier = multiplier });

    public TextSpanDescriptor Span(string text) => _owner.Span(text);
    public TextSpanDescriptor Text(string text) => _owner.Span(text);

    public TextDescriptor AlignLeft() => _owner.AlignLeft();
    public TextDescriptor AlignCenter() => _owner.AlignCenter();
    public TextDescriptor AlignRight() => _owner.AlignRight();
}

public sealed class ColumnDescriptor
{
    private readonly List<Element> _items = [];

    internal IReadOnlyList<Element> Items => _items;

    internal double SpacingValue { get; private set; }

    public ColumnDescriptor Spacing(double points)
    {
        SpacingValue = points;
        return this;
    }

    public Container Item()
    {
        var container = new Container(item => _items.Add(item));
        return container;
    }
}

public sealed class RowDescriptor
{
    private readonly List<RowChild> _children = [];

    internal IReadOnlyList<RowChild> Children => _children;

    internal double SpacingValue { get; private set; }

    public RowDescriptor Spacing(double points)
    {
        SpacingValue = points;
        return this;
    }

    public Container Item() => NewContainer(RowItemSizing.Auto, 0);

    public Container ConstantItem(double width) => NewContainer(RowItemSizing.Constant, width);

    public Container RelativeItem(double weight = 1) => NewContainer(RowItemSizing.Relative, weight);

    private Container NewContainer(RowItemSizing sizing, double value) =>
        new(element => _children.Add(new RowChild(element, sizing, value)), sizing, value);
}

public sealed class StackDescriptor
{
    private readonly List<Element> _layers = [];

    internal IReadOnlyList<Element> Layers => _layers;

    public StackDescriptor Layer(Action<Container> configure)
    {
        var container = new Container(_layers.Add);
        configure(container);
        return this;
    }
}
