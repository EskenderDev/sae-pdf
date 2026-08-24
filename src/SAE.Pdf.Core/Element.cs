namespace SAE.Pdf.Core;

public abstract class Element
{
    private (Constraints Constraints, Size Size)? _measureCache;

    public Element? Parent { get; internal set; }

    public Size Measure(Constraints constraints)
    {
        if (_measureCache.HasValue && Same(_measureCache.Value.Constraints, constraints))
            return _measureCache.Value.Size;

        var size = MeasureCore(constraints);
        _measureCache = (constraints, size);
        return size;
    }

    public abstract void Draw(DrawContext context, Rect bounds);

    /// <summary>
    /// Intenta partir el elemento para paginación. Devuelve (cabeza, cola):
    /// cabeza cabe en el alto dado, cola continúa en la siguiente página.
    /// (null, null) significa que no se puede partir con ese alto.
    /// </summary>
    public virtual (Element? Head, Element? Tail) TrySplit(double availableHeight) => (null, null);

    /// <summary>
    /// Indica si el elemento contiene saltos de página explícitos pendientes,
    /// aunque su altura quepa en la página actual.
    /// </summary>
    public virtual bool HasPendingPageBreak => false;

    protected abstract Size MeasureCore(Constraints constraints);

    protected virtual void Attach(Element child)
    {
        child.Parent = this;
    }

    private static bool Same(Constraints a, Constraints b) =>
        a.MinWidth.Equals(b.MinWidth) && a.MaxWidth.Equals(b.MaxWidth) &&
        a.MinHeight.Equals(b.MinHeight) && a.MaxHeight.Equals(b.MaxHeight);
}

public sealed class EmptyElement : Element
{
    public static readonly EmptyElement Instance = new();

    public override void Draw(DrawContext context, Rect bounds) { }

    protected override Size MeasureCore(Constraints constraints) => Size.Zero;
}

/// <summary>Fuerza un salto de página durante el flujo.</summary>
public sealed class PageBreakElement : Element
{
    public override void Draw(DrawContext context, Rect bounds) { }

    protected override Size MeasureCore(Constraints constraints) => Size.Zero;
}

/// <summary>Contenedor transparente; útil como raíz y para templates.</summary>
public sealed class GroupElement(Element inner) : Element
{
    public Element Inner { get; } = inner ?? EmptyElement.Instance;

    public override void Draw(DrawContext context, Rect bounds) => Inner.Draw(context, bounds);

    public override (Element? Head, Element? Tail) TrySplit(double availableHeight)
    {
        var (head, tail) = Inner.TrySplit(availableHeight);
        return head is null ? (null, null) : (new GroupElement(head), tail is null ? null : new GroupElement(tail));
    }

    public override bool HasPendingPageBreak => Inner.HasPendingPageBreak;

    protected override Size MeasureCore(Constraints constraints) => Inner.Measure(constraints);
}
