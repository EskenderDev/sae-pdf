namespace SAE.Pdf.Core;

public sealed class TableDescriptor
{
    private readonly List<TableColumnDef> _columns = [];
    private readonly List<TableCell> _headerCells = [];
    private readonly List<IReadOnlyList<TableCell>> _bodyRows = [];

    internal TableStyle Style { get; private set; } = new();

    public TableDescriptor Columns(Action<ColumnsDescriptor> configure)
    {
        var d = new ColumnsDescriptor();
        configure(d);
        _columns.AddRange(d.Columns);
        return this;
    }

    public TableDescriptor Header(Action<TableHeaderDescriptor> configure)
    {
        var d = new TableHeaderDescriptor();
        configure(d);
        _headerCells.AddRange(d.Cells);
        return this;
    }

    /// <summary>Agrega una fila al cuerpo. Llamar una vez por registro.</summary>
    public TableDescriptor Item(Action<TableRowDescriptor> configure)
    {
        var d = new TableRowDescriptor();
        configure(d);
        _bodyRows.Add(d.Cells);
        return this;
    }

    public TableDescriptor Grid(bool drawGrid = true) { Style = Style with { DrawGrid = drawGrid }; return this; }
    public TableDescriptor GridColor(string hexColor) { Style = Style with { GridColor = Color.FromHex(hexColor) }; return this; }
    public TableDescriptor GridWidth(double width) { Style = Style with { GridWidth = width }; return this; }

    public TableDescriptor CellPadding(double all) { Style = Style with { CellPadding = Thickness.Uniform(all) }; return this; }
    public TableDescriptor CellPadding(double horizontal, double vertical)
    {
        Style = Style with { CellPadding = new Thickness(horizontal, vertical, horizontal, vertical) };
        return this;
    }
    public TableDescriptor HeaderBackground(string hexColor) { Style = Style with { HeaderBackground = Color.FromHex(hexColor) }; return this; }
    public TableDescriptor HeaderBackground(Color color) { Style = Style with { HeaderBackground = color }; return this; }

    internal TableElement Build() =>
        new(_columns, _headerCells, _bodyRows, Style);
}

public sealed class ColumnsDescriptor
{
    internal List<TableColumnDef> Columns { get; } = [];

    public void ConstantColumn(double width) => Columns.Add(TableColumnDef.Constant(width));

    public void RelativeColumn(double weight = 1) => Columns.Add(TableColumnDef.Relative(weight));
}

public sealed class TableHeaderDescriptor
{
    internal List<TableCell> Cells { get; } = [];

    public Container Cell(int colSpan = 1)
    {
        var container = new Container(element => Cells.Add(new TableCell(element, colSpan)));
        return container;
    }

    /// <summary>Celda de encabezado con texto en negrita por defecto.</summary>
    public Container HeaderCell(string text, int colSpan = 1)
    {
        var cell = Cell(colSpan);
        cell.Text(text, new TextStyle { Style = FontStyle.Bold });
        return cell;
    }
}

public sealed class TableRowDescriptor
{
    internal List<TableCell> Cells { get; } = [];

    public Container Cell(int colSpan = 1) =>
        new(element => Cells.Add(new TableCell(element, colSpan)));

    public Container CellText(string text, int colSpan = 1)
    {
        var cell = Cell(colSpan);
        cell.Text(text);
        return cell;
    }
}
