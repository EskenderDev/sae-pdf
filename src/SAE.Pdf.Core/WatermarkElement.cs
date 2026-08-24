namespace SAE.Pdf.Core;

/// <summary>
/// Marca de agua de página: texto inclinado (p.ej. "BORRADOR", "COPIA", "ANULADO")
/// o imagen/logotipo centrado, con opacidad. Se dibuja sobre toda la página.
/// </summary>
public sealed class WatermarkElement : Element
{
    private WatermarkElement() { }

    /// <summary>Marca de agua de texto (diagonal por defecto).</summary>
    public static WatermarkElement Text(string text, TextStyle style, double rotationDegrees = 45, double opacity = 0.30) =>
        new()
        {
            WatermarkText = text,
            Style = style,
            RotationDegrees = rotationDegrees,
            Opacity = opacity
        };

    /// <summary>Marca de agua con imagen/logotipo centrado.</summary>
    public static WatermarkElement Image(ImageData image, double opacity = 0.25, double maxSizeFraction = 0.5) =>
        new()
        {
            WatermarkImage = image,
            Opacity = opacity,
            MaxSizeFraction = Math.Clamp(maxSizeFraction, 0.05, 1.0)
        };

    public string? WatermarkText { get; private init; }
    public ImageData? WatermarkImage { get; private init; }
    public TextStyle Style { get; private init; } = TextStyle.Default;
    public double RotationDegrees { get; private init; } = 45;
    public double Opacity { get; private init; } = 0.30;
    public double MaxSizeFraction { get; private init; } = 0.5;

    public override void Draw(DrawContext context, Rect bounds)
    {
        using var _ = context.Opacity(Opacity);

        if (WatermarkText is not null)
            DrawText(context, bounds);
        else if (WatermarkImage is not null)
            DrawImage(context, bounds);
    }

    private void DrawText(DrawContext context, Rect bounds)
    {
        double width = StandardFontMetrics.GetTextWidth(WatermarkText!, Style.Family, Style.Style, Style.Size);
        double halfW = width / 2;

        double cx = bounds.X + bounds.Width / 2;
        double cy = bounds.Y + bounds.Height / 2;

        double theta = RotationDegrees * Math.PI / 180;
        double cos = Math.Cos(theta);
        double sin = Math.Sin(theta);

        // Ancla del inicio de la línea base, centrada tras la rotación.
        double anchorX = cx - cos * halfW;
        double anchorY = cy + sin * halfW;

        context.Text(WatermarkText!, Style, anchorX, anchorY, RotationDegrees);
    }

    private void DrawImage(DrawContext context, Rect bounds)
    {
        var img = WatermarkImage!;
        double maxSize = Math.Min(bounds.Width, bounds.Height) * MaxSizeFraction;
        double natW = Math.Max(1, img.PixelWidth);
        double natH = Math.Max(1, img.PixelHeight);
        double scale = Math.Min(maxSize / natW, maxSize / natH);
        double w = natW * scale;
        double h = natH * scale;

        var rect = new Rect(bounds.X + (bounds.Width - w) / 2, bounds.Y + (bounds.Height - h) / 2, w, h);
        context.Image(img, rect);
    }

    protected override Size MeasureCore(Constraints constraints) => Size.Zero;
}
