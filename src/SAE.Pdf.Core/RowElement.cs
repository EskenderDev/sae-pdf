namespace SAE.Pdf.Core;

public enum RowItemSizing
{
    Auto,
    Constant,
    Relative
}

public sealed class RowChild(Element element, RowItemSizing sizing, double value)
{
    public Element Element { get; } = element;
    public RowItemSizing Sizing { get; } = sizing;
    public double Value { get; } = value;
    public double ResolvedWidth { get; internal set; }
}

public sealed class RowElement(IReadOnlyList<RowChild> children, double spacing = 0) : Element
{
    public IReadOnlyList<RowChild> Children { get; } = children;
    public double Spacing { get; } = spacing;

    private readonly List<double> _widths = new();

    public override void Draw(DrawContext context, Rect bounds)
    {
        double x = bounds.X;
        double height = bounds.Height;

        for (int i = 0; i < Children.Count; i++)
        {
            var child = Children[i];
            child.Element.Draw(context, new Rect(x, bounds.Y, _widths[i], height));
            x += _widths[i] + Spacing;
        }
    }

    protected override Size MeasureCore(Constraints constraints)
    {
        _widths.Clear();

        double constantTotal = 0;
        int autoCount = 0;
        double relativeWeight = 0;

        foreach (var child in Children)
        {
            switch (child.Sizing)
            {
                case RowItemSizing.Constant:
                    constantTotal += child.Value;
                    break;
                case RowItemSizing.Relative:
                    relativeWeight += child.Value == 0 ? 1 : child.Value;
                    break;
                case RowItemSizing.Auto:
                    autoCount++;
                    break;
            }
        }

        double spacingTotal = Children.Count > 1 ? Spacing * (Children.Count - 1) : 0;
        double availableForRest = Math.Max(0, constraints.MaxWidth - constantTotal - spacingTotal);

        double totalHeight = 0;
        double usedByAutoAndRelative = 0;
        var autoSizes = new List<(RowChild Child, Size Size)>();

        foreach (var child in Children)
        {
            switch (child.Sizing)
            {
                case RowItemSizing.Constant:
                {
                    var size = child.Element.Measure(new Constraints(child.Value, child.Value, 0, constraints.MaxHeight));
                    child.ResolvedWidth = child.Value;
                    totalHeight = Math.Max(totalHeight, size.Height);
                    break;
                }
                case RowItemSizing.Auto:
                {
                    var size = child.Element.Measure(new Constraints(0, availableForRest, 0, constraints.MaxHeight));
                    autoSizes.Add((child, size));
                    totalHeight = Math.Max(totalHeight, size.Height);
                    break;
                }
            }
        }

        double autoTotal = autoSizes.Sum(a => a.Size.Width);
        double relativeAvailable = Math.Max(0, availableForRest - autoTotal);

        foreach (var (child, size) in autoSizes)
        {
            child.ResolvedWidth = size.Width;
            usedByAutoAndRelative += size.Width;
        }

        if (relativeWeight > 0 && relativeAvailable > 0)
        {
            foreach (var child in Children)
            {
                if (child.Sizing != RowItemSizing.Relative) continue;
                double weight = child.Value == 0 ? 1 : child.Value;
                double width = relativeAvailable * weight / relativeWeight;
                var size = child.Element.Measure(new Constraints(width, width, 0, constraints.MaxHeight));
                child.ResolvedWidth = width;
                totalHeight = Math.Max(totalHeight, size.Height);
                usedByAutoAndRelative += width;
            }
        }

        foreach (var child in Children)
            _widths.Add(child.ResolvedWidth);

        double totalWidth = constantTotal + spacingTotal + usedByAutoAndRelative;
        if (!double.IsInfinity(constraints.MaxWidth) && Children.Any(c => c.Sizing == RowItemSizing.Relative))
            totalWidth = constraints.MaxWidth;

        return new Size(Math.Min(totalWidth, constraints.MaxWidth), totalHeight);
    }
}

public sealed class StackElement(IReadOnlyList<Element> layers) : Element
{
    public IReadOnlyList<Element> Layers { get; } = layers;

    public override void Draw(DrawContext context, Rect bounds)
    {
        foreach (var layer in Layers)
            layer.Draw(context, bounds);
    }

    protected override Size MeasureCore(Constraints constraints)
    {
        double w = 0, h = 0;
        foreach (var layer in Layers)
        {
            var size = layer.Measure(constraints);
            w = Math.Max(w, size.Width);
            h = Math.Max(h, size.Height);
        }
        return new Size(w, h);
    }
}

public sealed class SpacerElement(double height) : Element
{
    public double Height { get; } = height;

    public override void Draw(DrawContext context, Rect bounds) { }

    protected override Size MeasureCore(Constraints constraints) => new(0, Height);
}
