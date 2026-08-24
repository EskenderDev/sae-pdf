namespace SAE.Pdf.Core;

public sealed class ColumnElement(IReadOnlyList<Element> items, double spacing = 0) : Element
{
    private readonly List<double> _heights = new();

    public override void Draw(DrawContext context, Rect bounds)
    {
        double y = bounds.Y;

        for (int i = 0; i < Items.Count; i++)
        {
            var item = Items[i];
            var height = _heights[i];
            if (height <= 0) continue;
            item.Draw(context, new Rect(bounds.X, y, bounds.Width, height));
            y += height + Spacing;
        }
    }

    public override bool HasPendingPageBreak =>
        Items.Any(c => c is PageBreakElement || c.HasPendingPageBreak);

    public override (Element? Head, Element? Tail) TrySplit(double availableHeight)
    {
        if (_heights.Count != Items.Count)
            return (null, null);

        int splitIndex = -1;
        bool splitInsideChild = false;
        Element? headChild = null;
        double consumed = 0;

        for (int i = 0; i < Items.Count; i++)
        {
            // Un salto de página explícito delimita un punto de corte natural:
            // la cabeza termina aquí y la cola continúa en la página siguiente.
            if (Items[i] is PageBreakElement && consumed > 0)
            {
                splitIndex = i;
                break;
            }

            // Un hijo con saltos internos se parte en su propio punto de quiebre
            // aunque quepa completo (para honrar el salto anidado).
            if (consumed > 0 && Items[i] is not PageBreakElement && Items[i].HasPendingPageBreak)
            {
                double childRoom = availableHeight - consumed - (i > 0 ? Spacing : 0);
                var (childHead, _) = Items[i].TrySplit(childRoom);
                if (childHead is not null)
                {
                    splitIndex = i;
                    splitInsideChild = true;
                    headChild = childHead;
                    break;
                }
            }

            double needed = _heights[i] + (i > 0 ? Spacing : 0);
            if (consumed + needed <= availableHeight + Epsilon)
            {
                consumed += needed;
                continue;
            }

            double remainingForChild = availableHeight - consumed - (i > 0 ? Spacing : 0);
            if (remainingForChild > MinSplitHeight)
            {
                var (head, _) = Items[i].TrySplit(remainingForChild);
                if (head is not null)
                {
                    splitIndex = i;
                    splitInsideChild = true;
                    headChild = head;
                    break;
                }
            }

            splitIndex = i;
            break;
        }

        if (splitIndex < 0)
            return (null, null);

        if (splitIndex == 0 && !splitInsideChild)
            return (null, null);

        var headItems = new List<Element>();
        for (int i = 0; i < splitIndex; i++)
            headItems.Add(Items[i]);
        if (splitInsideChild && headChild is not null)
            headItems.Add(headChild);

        var tailItems = new List<Element>();
        if (!splitInsideChild)
            tailItems.Add(Items[splitIndex]);
        for (int i = splitIndex + 1; i < Items.Count; i++)
            tailItems.Add(Items[i]);

        if (tailItems.Count == 0)
            return (null, null);

        return (new ColumnElement(headItems, Spacing), new ColumnElement(tailItems, Spacing));
    }

    private const double Epsilon = 0.01;
    public const double MinSplitHeight = 2.0;

    protected override Size MeasureCore(Constraints constraints)
    {
        _heights.Clear();
        double total = 0;
        double maxWidth = 0;

        foreach (var item in Items)
        {
            var size = item.Measure(new Constraints(0, constraints.MaxWidth, 0, constraints.MaxHeight));
            _heights.Add(size.Height);
            maxWidth = Math.Max(maxWidth, size.Width);

            if (total > 0)
                total += Spacing;
            total += size.Height;
        }

        return new Size(
            double.IsInfinity(constraints.MaxWidth) ? maxWidth : constraints.MaxWidth,
            total);
    }

    protected override void Attach(Element child) { base.Attach(child); }

    public IReadOnlyList<Element> Items { get; } = items;
    public double Spacing { get; } = spacing;
}
