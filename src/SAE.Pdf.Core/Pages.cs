namespace SAE.Pdf.Core;

public enum PageOrientation
{
    Portrait,
    Landscape
}

public readonly record struct PageSize(double Width, double Height)
{
    public PageSize Oriented(PageOrientation orientation) =>
        orientation == PageOrientation.Landscape ? new PageSize(Height, Width) : this;

    public static PageSize Custom(double widthPt, double heightPt) => new(widthPt, heightPt);
}

public static class PageSizes
{
    /// <summary>A4: 210mm × 297mm en puntos (595.28 × 841.89).</summary>
    public static readonly PageSize A4 = new(595.28, 841.89);
    public static readonly PageSize A5 = new(419.53, 595.28);
    public static readonly PageSize Letter = new(612, 792);
    public static readonly PageSize Legal = new(612, 1008);
    public static readonly PageSize Tabloid = new(792, 1224);

    /// <summary>Rollo térmico de 80mm (226.77pt de ancho).</summary>
    public static readonly PageSize Thermal80 = new(226.77, 10000);

    /// <summary>Rollo térmico de 58mm (164.41pt de ancho).</summary>
    public static readonly PageSize Thermal58 = new(164.41, 10000);
}

public sealed record PageSettings
{
    public PageSize Size { get; init; } = PageSizes.A4;
    public PageOrientation Orientation { get; init; } = PageOrientation.Portrait;
    public Thickness Margin { get; init; } = Thickness.Uniform(40);
}
