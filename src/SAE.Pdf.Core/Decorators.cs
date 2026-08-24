namespace SAE.Pdf.Core;

public abstract class WrapperElement(Element inner) : Element
{
    protected Element Inner { get; } = inner ?? EmptyElement.Instance;

    public override (Element? Head, Element? Tail) TrySplit(double availableHeight)
    {
        var innerAvail = ReduceAvailable(availableHeight);
        if (innerAvail <= 0)
            return (null, null);

        var (head, tail) = Inner.TrySplit(innerAvail);
        if (head is null)
            return (null, null);

        return (WrapHead(head), tail is null ? null : WrapTail(tail));
    }

    protected virtual double ReduceAvailable(double availableHeight) => availableHeight;

    protected abstract Element WrapHead(Element head);

    protected abstract Element WrapTail(Element tail);
}

public sealed class PaddingElement(Element inner, Thickness padding) : WrapperElement(inner)
{
    public Thickness Padding { get; } = padding;

    public override void Draw(DrawContext context, Rect bounds)
    {
        var content = bounds.Shrink(Padding);
        using var _ = context.Clip(content);
        Inner.Draw(context, content);
    }

    protected override Size MeasureCore(Constraints constraints)
    {
        var innerConstraints = new Constraints(
            Math.Max(0, constraints.MinWidth - Padding.LeftRight),
            Math.Max(0, constraints.MaxWidth - Padding.LeftRight),
            Math.Max(0, constraints.MinHeight - Padding.TopBottom),
            constraints.MaxHeight);

        var innerSize = Inner.Measure(innerConstraints);
        return new Size(innerSize.Width + Padding.LeftRight, innerSize.Height + Padding.TopBottom);
    }

    protected override double ReduceAvailable(double availableHeight) => availableHeight - Padding.TopBottom;

    protected override Element WrapHead(Element head) => new PaddingElement(head, Padding);

    protected override Element WrapTail(Element tail) => new PaddingElement(tail, Padding);
}

public sealed class BackgroundElement(Element inner, Color color) : WrapperElement(inner)
{
    public Color Color { get; } = color;

    public override void Draw(DrawContext context, Rect bounds)
    {
        context.Rectangle(bounds, Color);
        Inner.Draw(context, bounds);
    }

    protected override Size MeasureCore(Constraints constraints) => Inner.Measure(constraints);

    protected override Element WrapHead(Element head) => new BackgroundElement(head, Color);

    protected override Element WrapTail(Element tail) => new BackgroundElement(tail, Color);
}

public sealed class BorderElement(Element inner, double width, Color color) : WrapperElement(inner)
{
    public double Width { get; } = width;
    public Color Color { get; } = color;

    public override void Draw(DrawContext context, Rect bounds)
    {
        var content = bounds.Shrink(Thickness.Uniform(Width));
        using var clip = context.Clip(content);
        Inner.Draw(context, content);
        context.Rectangle(bounds, null, Color, Width);
    }

    protected override Size MeasureCore(Constraints constraints)
    {
        var innerSize = Inner.Measure(new Constraints(
            Math.Max(0, constraints.MinWidth - Width * 2),
            Math.Max(0, constraints.MaxWidth - Width * 2),
            constraints.MinHeight,
            constraints.MaxHeight));

        return new Size(
            Math.Min(constraints.MaxWidth, innerSize.Width + Width * 2),
            innerSize.Height + Width * 2);
    }

    protected override double ReduceAvailable(double availableHeight) => availableHeight - Width * 2;

    protected override Element WrapHead(Element head) => new BorderElement(head, Width, Color);

    protected override Element WrapTail(Element tail) => new BorderElement(tail, Width, Color);
}

[Flags]
public enum HorizontalAlignment { Left = 1, Center = 2, Right = 4 }

[Flags]
public enum VerticalAlignment { Top = 1, Middle = 2, Bottom = 4 }

public sealed class AlignElement(Element inner,
    HorizontalAlignment horizontal = HorizontalAlignment.Left,
    VerticalAlignment vertical = VerticalAlignment.Top) : WrapperElement(inner)
{
    public HorizontalAlignment Horizontal { get; } = horizontal;
    public VerticalAlignment Vertical { get; } = vertical;

    public override void Draw(DrawContext context, Rect bounds)
    {
        var size = Inner.Measure(Constraints.Width(bounds.Width));

        double x = Horizontal switch
        {
            HorizontalAlignment.Center => bounds.X + (bounds.Width - size.Width) / 2,
            HorizontalAlignment.Right => bounds.Right - size.Width,
            _ => bounds.X
        };

        double y = Vertical switch
        {
            VerticalAlignment.Middle => bounds.Y + (bounds.Height - size.Height) / 2,
            VerticalAlignment.Bottom => bounds.Bottom - size.Height,
            _ => bounds.Y
        };

        Inner.Draw(context, new Rect(x, y, size.Width, size.Height));
    }

    protected override Size MeasureCore(Constraints constraints) => Inner.Measure(constraints);

    protected override Element WrapHead(Element head) => new AlignElement(head, Horizontal, Vertical);

    protected override Element WrapTail(Element tail) => new AlignElement(tail, Horizontal, Vertical);
}

public sealed class WidthElement(Element inner, double width) : WrapperElement(inner)
{
    public double Width { get; } = width;

    public override void Draw(DrawContext context, Rect bounds) =>
        Inner.Draw(context, new Rect(bounds.X, bounds.Y, Width, bounds.Height));

    protected override Size MeasureCore(Constraints constraints)
    {
        var size = Inner.Measure(new Constraints(Width, Width, 0, constraints.MaxHeight));
        return new Size(Width, size.Height);
    }

    protected override Element WrapHead(Element head) => new WidthElement(head, Width);

    protected override Element WrapTail(Element tail) => new WidthElement(tail, Width);
}

public sealed class MinHeightElement(Element inner, double minHeight) : WrapperElement(inner)
{
    public double MinHeight { get; } = minHeight;

    public override void Draw(DrawContext context, Rect bounds) => Inner.Draw(context, bounds);

    protected override Size MeasureCore(Constraints constraints)
    {
        var size = Inner.Measure(constraints);
        return new Size(size.Width, Math.Max(size.Height, MinHeight));
    }

    protected override Element WrapHead(Element head) => new MinHeightElement(head, MinHeight);

    protected override Element WrapTail(Element tail) => new MinHeightElement(tail, MinHeight);
}

/// <summary>Dibuja su contenido con una opacidad dada (0..1). Base de marcas de agua.</summary>
public sealed class OpacityElement(Element inner, double opacity) : WrapperElement(inner)
{
    public double Opacity { get; } = Math.Clamp(opacity, 0.0, 1.0);

    public override void Draw(DrawContext context, Rect bounds)
    {
        using var _ = context.Opacity(Opacity);
        Inner.Draw(context, bounds);
    }

    protected override Size MeasureCore(Constraints constraints) => Inner.Measure(constraints);

    protected override Element WrapHead(Element head) => new OpacityElement(head, Opacity);

    protected override Element WrapTail(Element tail) => new OpacityElement(tail, Opacity);
}

