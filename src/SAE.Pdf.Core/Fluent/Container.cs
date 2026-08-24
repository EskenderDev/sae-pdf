namespace SAE.Pdf.Core;

/// <summary>
/// Contenedor fluido. Las decoraciones se acumulan como fábricas y el elemento
/// final se construye al invocar una operación terminal (Text, Column, Row...).
/// </summary>
public sealed class Container
{
    private readonly List<Func<Element, Element>> _wrappers = [];
    private Element? _leaf;
    private readonly Action<Element>? _sink;
    private readonly RowItemSizing _sizing;
    private readonly double _sizingValue;
    private bool _completed;

    internal Container(Action<Element>? sink,
        RowItemSizing sizing = RowItemSizing.Auto,
        double sizingValue = 0)
    {
        _sink = sink;
        _sizing = sizing;
        _sizingValue = sizingValue;
    }

    internal RowItemSizing Sizing => _sizing;
    internal double SizingValue => _sizingValue;

    private Container Decorate(Func<Element, Element> factory)
    {
        if (_completed)
            throw new InvalidOperationException("Este contenedor ya fue completado. Use un nuevo Item().");
        _wrappers.Add(factory);
        return this;
    }

    // ---------- decoraciones ----------

    public Container Padding(double all) => Decorate(e => new PaddingElement(e, Thickness.Uniform(all)));
    public Container PaddingVertical(double value) => Decorate(e => new PaddingElement(e, Thickness.Vertical(value)));
    public Container PaddingHorizontal(double value) => Decorate(e => new PaddingElement(e, Thickness.Horizontal(value)));
    public Container PaddingLeft(double value) => Decorate(e => new PaddingElement(e, new Thickness(value, 0, 0, 0)));
    public Container PaddingRight(double value) => Decorate(e => new PaddingElement(e, new Thickness(0, 0, value, 0)));
    public Container PaddingTop(double value) => Decorate(e => new PaddingElement(e, new Thickness(0, value, 0, 0)));
    public Container PaddingBottom(double value) => Decorate(e => new PaddingElement(e, new Thickness(0, 0, 0, value)));

    public Container Padding(double horizontal, double vertical) =>
        Decorate(e => new PaddingElement(e, new Thickness(horizontal, vertical, horizontal, vertical)));

    public Container Background(Color color) => Decorate(e => new BackgroundElement(e, color));
    public Container Background(string hexColor) => Background(Color.FromHex(hexColor));

    public Container Border(double width, Color color) => Decorate(e => new BorderElement(e, width, color));
    public Container Border(double width, string hexColor) => Border(width, Color.FromHex(hexColor));
    public Container Border(double width) => Border(width, Color.LightGray);

    public Container AlignLeft() => Decorate(e => new AlignElement(e, HorizontalAlignment.Left));
    public Container AlignCenter() => Decorate(e => new AlignElement(e, HorizontalAlignment.Center));
    public Container AlignRight() => Decorate(e => new AlignElement(e, HorizontalAlignment.Right));
    public Container AlignMiddle() => Decorate(e => new AlignElement(e, HorizontalAlignment.Left, VerticalAlignment.Middle));
    public Container AlignBottom() => Decorate(e => new AlignElement(e, HorizontalAlignment.Left, VerticalAlignment.Bottom));

    public Container Width(double width) => Decorate(e => new WidthElement(e, width));
    public Container MinHeight(double height) => Decorate(e => new MinHeightElement(e, height));
    public Container Opacity(double opacity) => Decorate(e => new OpacityElement(e, opacity));

    public Container ShowIf(Func<bool> condition) => Decorate(e => condition() ? e : EmptyElement.Instance);
    public Container HideIf(Func<bool> condition) => ShowIf(() => !condition());

    // ---------- terminales ----------

    public Container Text(string text) => Complete(TextElementFor(text, TextStyle.Default));

    public Container Text(string text, TextStyle style) => Complete(TextElementFor(text, style));

    public Container Text(Action<TextDescriptor> configure)
    {
        var descriptor = new TextDescriptor();
        configure(descriptor);
        var element = new TextElement(descriptor.Runs) { Alignment = descriptor.Alignment };
        return Complete(element);
    }

    public Container Image(byte[] imageBytes) => Complete(new ImageElement(ImageSniffer.Load(imageBytes)));
    public Container Image(string filePath) => Complete(new ImageElement(ImageSniffer.Load(filePath)));
    public Container Image(ImageData imageData) => Complete(new ImageElement(imageData));

    public Container Line(Color color, double thickness = 1, IReadOnlyList<double>? dashPattern = null) =>
        Complete(new LineElement(color, thickness, dashPattern));

    public Container Line(double thickness = 1) => Line(Color.Gray, thickness);

    public Container Spacer(double height) => Complete(new SpacerElement(height));

    public Container PageBreak() => Complete(new PageBreakElement());

    public Container Column(Action<ColumnDescriptor> configure)
    {
        var descriptor = new ColumnDescriptor();
        configure(descriptor);
        return Complete(new ColumnElement(descriptor.Items, descriptor.SpacingValue));
    }

    public Container Row(Action<RowDescriptor> configure)
    {
        var descriptor = new RowDescriptor();
        configure(descriptor);
        return Complete(new RowElement(descriptor.Children, descriptor.SpacingValue));
    }

    public Container Stack(Action<StackDescriptor> configure)
    {
        var descriptor = new StackDescriptor();
        configure(descriptor);
        return Complete(new StackElement(descriptor.Layers));
    }

    public Container Table(Action<TableDescriptor> configure)
    {
        var descriptor = new TableDescriptor();
        configure(descriptor);
        return Complete(descriptor.Build());
    }

    internal Element Build()
    {
        var leaf = _leaf ?? EmptyElement.Instance;
        foreach (var wrapper in ((IEnumerable<Func<Element, Element>>)_wrappers).Reverse())
            leaf = wrapper(leaf);
        return leaf;
    }

    private Container Complete(Element element)
    {
        if (_completed)
            throw new InvalidOperationException("Este contenedor ya fue completado.");
        _leaf = element;
        _completed = true;

        var built = Build();
        _sink?.Invoke(built);
        return this;
    }

    private static TextElement TextElementFor(string text, TextStyle style) =>
        new([new TextRunSpec(text, style)]);
}
