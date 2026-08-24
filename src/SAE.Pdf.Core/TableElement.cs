namespace SAE.Pdf.Core;

public sealed record TableColumnDef(double? ConstantWidth, double Weight)
{
    public static TableColumnDef Constant(double width) => new(width, 0);
    public static TableColumnDef Relative(double weight = 1) => new(null, weight <= 0 ? 1 : weight);
}

public sealed record TableCell(Element Content, int ColSpan = 1)
{
    public int Span => Math.Max(1, ColSpan);
}

public sealed record TableStyle
{
    public bool DrawGrid { get; init; }
    public Color GridColor { get; init; } = new(203, 203, 203);
    public double GridWidth { get; init; } = 0.75;
    public Thickness CellPadding { get; init; } = Thickness.Uniform(4);
    public Color? HeaderBackground { get; init; }
}

public sealed class TableElement(
    IReadOnlyList<TableColumnDef> columns,
    IReadOnlyList<TableCell> headerCells,
    IReadOnlyList<IReadOnlyList<TableCell>> bodyRows,
    TableStyle style) : Element
{
    private readonly List<double> _widths = new();
    private readonly List<double> _rowHeights = new();
    private double _headerHeight;

    public IReadOnlyList<TableColumnDef> Columns { get; } = columns;
    public IReadOnlyList<TableCell> HeaderCells { get; } = headerCells;
    public IReadOnlyList<IReadOnlyList<TableCell>> BodyRows { get; } = bodyRows;
    public TableStyle Style { get; } = style;

    private double[] ComputeWidths(double totalWidth)
    {
        var widths = new double[Columns.Count];
        double used = 0;
        double weightTotal = 0;

        for (int i = 0; i < Columns.Count; i++)
        {
            if (Columns[i].ConstantWidth is { } cw)
            {
                widths[i] = cw;
                used += cw;
            }
            else
            {
                weightTotal += Columns[i].Weight;
            }
        }

        double remaining = Math.Max(0, totalWidth - used);
        for (int i = 0; i < Columns.Count; i++)
        {
            if (Columns[i].ConstantWidth is null && weightTotal > 0)
                widths[i] = remaining * Columns[i].Weight / weightTotal;
        }

        return widths;
    }

    private double MeasureRow(IReadOnlyList<TableCell> cells, double[] widths, Constraints constraints)
    {
        double maxHeight = 0;
        int index = 0;

        foreach (var cell in cells)
        {
            if (index >= widths.Length) break;
            int span = Math.Min(cell.Span, widths.Length - index);
            double width = SumSpan(widths, index, span);
            var size = cell.Content.Measure(new Constraints(width - Style.CellPadding.LeftRight, width - Style.CellPadding.LeftRight, 0, constraints.MaxHeight));
            maxHeight = Math.Max(maxHeight, size.Height + Style.CellPadding.TopBottom);
            index += span;
        }

        return maxHeight;
    }

    private static double SumSpan(double[] widths, int start, int span)
    {
        double sum = 0;
        for (int i = start; i < start + span && i < widths.Length; i++)
            sum += widths[i];
        return sum;
    }

    protected override Size MeasureCore(Constraints constraints)
    {
        var maxWidth = constraints.MaxWidth;
        if (double.IsInfinity(maxWidth))
            throw new InvalidOperationException("La tabla requiere un ancho disponible finito.");

        var widths = ComputeWidths(maxWidth);
        _widths.Clear();
        _widths.AddRange(widths);
        _rowHeights.Clear();

        _headerHeight = HeaderCells.Count > 0
            ? MeasureRow(HeaderCells, widths, constraints)
            : 0;

        double total = _headerHeight;

        foreach (var row in BodyRows)
        {
            double h = MeasureRow(row, widths, constraints);
            _rowHeights.Add(h);
            total += h;
        }

        return new Size(maxWidth, total);
    }

    public override void Draw(DrawContext context, Rect bounds)
    {
        if (_widths.Count == 0)
            MeasureCore(Constraints.Width(bounds.Width));

        double y = bounds.Y;
        int rowIndex = 0;

        if (_headerHeight > 0)
        {
            DrawRow(context, HeaderCells, bounds.X, y, _widths.ToArray(), true, _headerHeight);
            y += _headerHeight;
        }

        foreach (var row in BodyRows)
        {
            if (rowIndex >= _rowHeights.Count) break;
            DrawRow(context, row, bounds.X, y, _widths.ToArray(), false, _rowHeights[rowIndex]);
            y += _rowHeights[rowIndex];
            rowIndex++;
        }

        if (!Style.DrawGrid || _widths.Count == 0) return;

        double bottom = Math.Min(bounds.Bottom, y);
        context.Rectangle(new Rect(bounds.X, bounds.Y, bounds.Width, bottom - bounds.Y), null,
            Style.GridColor, Style.GridWidth);

        double xLine = bounds.X;
        for (int i = 0; i <= _widths.Count; i++)
        {
            context.Line(new Point(xLine, bounds.Y), new Point(xLine, bottom), Style.GridColor, Style.GridWidth);
            if (i < _widths.Count) xLine += _widths[i];
        }
    }

    private void DrawRow(DrawContext context, IReadOnlyList<TableCell> cells, double xStart,
        double y, double[] widths, bool isHeader, double rowHeight)
    {
        double x = xStart;
        int index = 0;

        foreach (var cell in cells)
        {
            if (index >= widths.Length) break;
            int span = Math.Min(cell.Span, widths.Length - index);
            double width = SumSpan(widths, index, span);
            double height = isHeader ? _headerHeight : rowHeight;

            if (isHeader && Style.HeaderBackground.HasValue)
                context.Rectangle(new Rect(x, y, width, height), Style.HeaderBackground.Value);

            var contentRect = new Rect(
                x + Style.CellPadding.Left,
                y + Style.CellPadding.Top,
                Math.Max(0, width - Style.CellPadding.LeftRight),
                Math.Max(0, height - Style.CellPadding.TopBottom));

            using var clip = context.Clip(contentRect);
            cell.Content.Draw(context, contentRect);

            x += width;
            index += span;
        }
    }

    public override (Element? Head, Element? Tail) TrySplit(double availableHeight)
    {
        if (_rowHeights.Count != BodyRows.Count)
            return (null, null);

        double reserved = _headerHeight;
        if (availableHeight <= reserved + ColumnElement.MinSplitHeight)
            return (null, null);

        double budget = availableHeight - reserved;
        int take = 0;
        double consumed = 0;

        foreach (var h in _rowHeights)
        {
            if (consumed + h > budget && take > 0) break;
            consumed += h;
            take++;
        }

        if (take <= 0 || take >= BodyRows.Count)
            return (null, null);

        var headRows = BodyRows.Take(take).ToList();
        var tailRows = BodyRows.Skip(take).ToList();

        return (
            new TableElement(Columns, HeaderCells, headRows, Style),
            new TableElement(Columns, HeaderCells, tailRows, Style));
    }
}

