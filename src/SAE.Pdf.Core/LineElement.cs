namespace SAE.Pdf.Core;

public sealed class LineElement : Element
{
    public LineElement(Color color, double thickness, IReadOnlyList<double>? dashPattern = null)
    {
        Color = color;
        Thickness = thickness;
        DashPattern = dashPattern;
    }

    public Color Color { get; }
    public double Thickness { get; }
    public IReadOnlyList<double>? DashPattern { get; }

    public override void Draw(DrawContext context, Rect bounds) =>
        context.Line(
            new Point(bounds.X, bounds.Y + Thickness / 2),
            new Point(bounds.Right, bounds.Y + Thickness / 2),
            Color, Thickness, DashPattern);

    protected override Size MeasureCore(Constraints constraints) =>
        new(double.IsInfinity(constraints.MaxWidth) ? 0 : constraints.MaxWidth, Math.Max(Thickness, 0.5));
}
